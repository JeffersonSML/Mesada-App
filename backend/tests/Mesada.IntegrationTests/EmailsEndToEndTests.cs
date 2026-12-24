using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Mesada.Api.Contracts;
using Mesada.Application.Abstractions;
using Mesada.Domain.Entities;
using Mesada.Domain.Enums;
using Mesada.Infrastructure.Notifications;
using Mesada.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Mesada.IntegrationTests;

/// <summary>
/// E-mails transacionais (boas-vindas, aprovação necessária, mesada fechada), liga/desliga por evento e o
/// princípio de que falha de e-mail nunca derruba o fluxo. O provedor é trocado por um coletor em memória; o
/// adaptador Resend real tem os próprios testes (ResendEmailSenderTests).
/// </summary>
public sealed class EmailsEndToEndTests : IClassFixture<MesadaWebApplicationFactory>, IAsyncLifetime
{
    private readonly MesadaWebApplicationFactory _factory;
    private readonly Coletor _coletor = new();
    private WebApplicationFactory<Program> _app = default!;
    private HttpClient _client = default!;

    private readonly string _sufixo = Guid.NewGuid().ToString("N")[..8];
    private readonly List<Guid> _familias = [];
    private Guid _familiaId, _outraFamiliaId, _filhoId, _aderenciaId, _aderencia2Id;
    private string _emailMaster = default!, _emailExtra = default!, _emailInativo = default!;
    private string _tokenFilho = default!, _tokenMaster = default!, _tokenMasterOutra = default!;

    public EmailsEndToEndTests(MesadaWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        _app = _factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.RemoveAll<IEmailSender>();
            s.AddSingleton<IEmailSender>(_coletor);
        }));
        _client = _app.CreateClient();

        using var scope = _app.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var tokens = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

        var familia = new Familia { Id = Guid.NewGuid(), Nome = $"[teste-e2e] Emails {_sufixo}" };
        var outra = new Familia { Id = Guid.NewGuid(), Nome = $"[teste-e2e] Emails Outra {_sufixo}" };
        admin.Familias.AddRange(familia, outra);
        await admin.SaveChangesAsync();

        _emailMaster = $"m1-{_sufixo}@teste.local";
        _emailInativo = $"m2-{_sufixo}@teste.local";
        _emailExtra = $"extra-{_sufixo}@teste.local";
        var m1 = new UsuarioMaster { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Paula", Email = _emailMaster, SenhaHash = hasher.Hash("x"), IsFinanceiro = true };
        var m2 = new UsuarioMaster { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Antigo", Email = _emailInativo, SenhaHash = hasher.Hash("x"), Status = "inativo" };
        var mo = new UsuarioMaster { Id = Guid.NewGuid(), FamiliaId = outra.Id, Nome = "Outra", Email = $"mo-{_sufixo}@teste.local", SenhaHash = hasher.Hash("x"), IsFinanceiro = true };
        var filho = new UsuarioComum { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Ana <b>Silva</b>", MesadaBase = 100m };
        admin.UsuariosMaster.AddRange(m1, m2, mo);
        admin.UsuariosComuns.Add(filho);
        admin.NotificacaoDestinatarios.AddRange(
            new NotificacaoDestinatario { Id = Guid.NewGuid(), FamiliaId = familia.Id, Tipo = TipoDestinatarioNotificacao.Email, Valor = _emailExtra.ToUpperInvariant() },
            new NotificacaoDestinatario { Id = Guid.NewGuid(), FamiliaId = familia.Id, Tipo = TipoDestinatarioNotificacao.Email, Valor = _emailMaster }, // repetido: sai um só
            new NotificacaoDestinatario { Id = Guid.NewGuid(), FamiliaId = familia.Id, Tipo = TipoDestinatarioNotificacao.Email, Valor = $"desligado-{_sufixo}@teste.local", Ativo = false },
            new NotificacaoDestinatario { Id = Guid.NewGuid(), FamiliaId = familia.Id, Tipo = TipoDestinatarioNotificacao.Telefone, Valor = "+5511999999999" });
        var cat = new Categoria { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Casa" };
        admin.Categorias.Add(cat);
        await admin.SaveChangesAsync();
        Tarefa T(string n) => new() { Id = Guid.NewGuid(), FamiliaId = familia.Id, CategoriaId = cat.Id, Nome = n, ModoCalculo = ModoCalculo.ValorDireto, Valor = 5m, Natureza = NaturezaTarefa.Bonus, RequerAprovacao = true };
        var t1 = T("Lavar <i>prato</i>"); var t2 = T("Arrumar a cama");
        admin.Tarefas.AddRange(t1, t2);
        await admin.SaveChangesAsync();
        var a1 = new TarefaUsuario { Id = Guid.NewGuid(), FamiliaId = familia.Id, TarefaId = t1.Id, UsuarioComumId = filho.Id };
        var a2 = new TarefaUsuario { Id = Guid.NewGuid(), FamiliaId = familia.Id, TarefaId = t2.Id, UsuarioComumId = filho.Id };
        admin.TarefasUsuarios.AddRange(a1, a2);
        await admin.SaveChangesAsync();

        _familiaId = familia.Id; _outraFamiliaId = outra.Id; _filhoId = filho.Id; _aderenciaId = a1.Id; _aderencia2Id = a2.Id;
        _tokenFilho = tokens.GerarTokenComum(filho, "disp");
        _tokenMaster = tokens.GerarTokenMaster(m1);
        _tokenMasterOutra = tokens.GerarTokenMaster(mo);
    }

    public async Task DisposeAsync()
    {
        using var scope = _app.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        var ids = _familias.Append(_familiaId).Append(_outraFamiliaId).ToList();
        await admin.Familias.Where(f => ids.Contains(f.Id)).ExecuteDeleteAsync();
        _app.Dispose();
    }

    [Fact]
    public async Task Cadastro_EnviaBoasVindas_ComNomeEscapado()
    {
        var email = $"novo-{_sufixo}@teste.local";
        var r = await _client.PostAsJsonAsync("/api/familias", new CriarFamiliaRequest($"[teste-e2e] Nova {_sufixo}", "Maria <script>", email, "SenhaForte@123"), MesadaJsonOptions.Default);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        await GuardarFamiliaDoMasterAsync(email);

        var e = Assert.Single(_coletor.Para(email));
        Assert.StartsWith("Bem-vindo ao MesadApp", e.Assunto);
        Assert.Contains("Maria &lt;script&gt;", e.Html);
        Assert.DoesNotContain("<script>", e.Html);
    }

    [Fact]
    public async Task AprovacaoNecessaria_AvisaMastersAtivosEExtras_SemRepetirNemAcordarInativos_EAvisaUmaVezPorFila()
    {
        await Marcar(_aderenciaId);

        var emails = _coletor.Todos.Where(x => x.Assunto.Contains("aprovar")).ToList();
        Assert.Equal(2, emails.Count); // master + extra (o duplicado, em outra caixa de letras, conta uma vez)
        Assert.Contains(emails, x => x.Para == _emailMaster);
        Assert.Contains(emails, x => x.Para.Equals(_emailExtra, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(emails, x => x.Para == _emailInativo || x.Para.StartsWith("desligado-"));
        Assert.Contains("Ana &lt;b&gt;Silva&lt;/b&gt;", emails[0].Html);
        Assert.Contains("Lavar &lt;i&gt;prato&lt;/i&gt;", emails[0].Html);
        Assert.Contains("/aprovacoes", emails[0].Html);

        await Marcar(_aderencia2Id); // já havia uma na fila: sem novo aviso
        Assert.Equal(2, _coletor.Todos.Count(x => x.Assunto.Contains("aprovar")));
    }

    [Fact]
    public async Task AprovacaoNecessaria_ComEventoDesligado_NaoEnvia_ELigarDeNovoVolta()
    {
        Autenticar(_tokenMaster);
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync("/api/notificacoes/email/AprovacaoNecessaria", new AtualizarConfigEmailRequest(false), MesadaJsonOptions.Default)).StatusCode);
        await Marcar(_aderenciaId);
        Assert.Empty(_coletor.Todos.Where(x => x.Assunto.Contains("aprovar")));

        Autenticar(_tokenMaster);
        await _client.PutAsJsonAsync("/api/notificacoes/email/AprovacaoNecessaria", new AtualizarConfigEmailRequest(true), MesadaJsonOptions.Default);
        await Marcar(_aderencia2Id); // agora são duas pendentes → ainda sem aviso (fila já existia)
        Assert.Empty(_coletor.Todos.Where(x => x.Assunto.Contains("aprovar")));
    }

    [Fact]
    public async Task MesadaFechada_EnviaValorEPeriodo()
    {
        Autenticar(_tokenMaster);
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var r = await _client.PostAsJsonAsync("/api/ciclos/fechar", new FecharCicloRequest(_filhoId, hoje, hoje), MesadaJsonOptions.Default);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);

        var e = Assert.Single(_coletor.Todos, x => x.Para == _emailMaster);
        Assert.Contains("fechada", e.Assunto);
        Assert.Contains("R$", e.Assunto);
        Assert.Contains(hoje.ToString("dd/MM/yyyy"), e.Html);
        Assert.Equal(2, _coletor.Todos.Count); // master + extra
    }

    [Fact]
    public async Task FalhaDoProvedor_NaoDerrubaCadastroMarcacaoNemEsqueciSenha()
    {
        _coletor.Falhar = true;

        var email = $"falha-{_sufixo}@teste.local";
        var cad = await _client.PostAsJsonAsync("/api/familias", new CriarFamiliaRequest($"[teste-e2e] Falha {_sufixo}", "Maria", email, "SenhaForte@123"), MesadaJsonOptions.Default);
        Assert.Equal(HttpStatusCode.Created, cad.StatusCode);
        await GuardarFamiliaDoMasterAsync(email);

        Assert.Equal(HttpStatusCode.Created, (await Marcar(_aderenciaId)).StatusCode);

        var esqueci = await _client.PostAsJsonAsync("/api/auth/master/esqueci-senha", new { email = _emailMaster }, MesadaJsonOptions.Default);
        Assert.Equal(HttpStatusCode.NoContent, esqueci.StatusCode);
        Assert.True(_coletor.Tentativas >= 3);
    }

    [Fact]
    public async Task Config_PadraoLigado_PersisteIsolaPorFamiliaERecusaEventoSemEmail()
    {
        Autenticar(_tokenMaster);
        var padrao = await _client.GetFromJsonAsync<List<ConfigEmailEventoResponse>>("/api/notificacoes/email", MesadaJsonOptions.Default);
        Assert.Equal(2, padrao!.Count);
        Assert.All(padrao, c => Assert.True(c.Ativo));

        await _client.PutAsJsonAsync("/api/notificacoes/email/MesadaFechada", new AtualizarConfigEmailRequest(false), MesadaJsonOptions.Default);
        var depois = await _client.GetFromJsonAsync<List<ConfigEmailEventoResponse>>("/api/notificacoes/email", MesadaJsonOptions.Default);
        Assert.False(depois!.Single(c => c.Evento == EventoNotificacao.MesadaFechada).Ativo);
        Assert.True(depois!.Single(c => c.Evento == EventoNotificacao.AprovacaoNecessaria).Ativo);

        Autenticar(_tokenMasterOutra);
        var outra = await _client.GetFromJsonAsync<List<ConfigEmailEventoResponse>>("/api/notificacoes/email", MesadaJsonOptions.Default);
        Assert.All(outra!, c => Assert.True(c.Ativo));

        Autenticar(_tokenMaster);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PutAsJsonAsync("/api/notificacoes/email/TarefaAprovada", new AtualizarConfigEmailRequest(false), MesadaJsonOptions.Default)).StatusCode);

        Autenticar(_tokenFilho);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/notificacoes/email")).StatusCode);
    }

    [Fact]
    public void SemChaveDoResend_OAppSobeComEnvioSoEmLog()
    {
        using var scope = _factory.Services.CreateScope();
        Assert.IsType<LogOnlyEmailSender>(scope.ServiceProvider.GetRequiredService<IEmailSender>());
    }

    // ---- helpers ----

    private async Task GuardarFamiliaDoMasterAsync(string email)
    {
        using var scope = _app.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        _familias.Add(await admin.UsuariosMaster.Where(m => m.Email == email).Select(m => m.FamiliaId).SingleAsync());
    }

    private void Autenticar(string token) => _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private async Task<HttpResponseMessage> Marcar(Guid aderenciaId)
    {
        Autenticar(_tokenFilho);
        return await _client.PostAsJsonAsync("/api/execucoes", new MarcarExecucaoRequest(aderenciaId, StatusExecucao.Feito, 100m), MesadaJsonOptions.Default);
    }

    private sealed record Enviado(string Para, string Assunto, string Html);

    private sealed class Coletor : IEmailSender
    {
        private readonly ConcurrentQueue<Enviado> _fila = new();
        private int _tentativas;
        public bool Falhar { get; set; }
        public int Tentativas => _tentativas;
        public IReadOnlyList<Enviado> Todos => _fila.ToList();
        public IReadOnlyList<Enviado> Para(string email) => _fila.Where(e => e.Para.Equals(email, StringComparison.OrdinalIgnoreCase)).ToList();

        public Task EnviarAsync(string destinatarioEmail, string assunto, string corpoHtml, CancellationToken ct = default)
        {
            Interlocked.Increment(ref _tentativas);
            if (Falhar) throw new Mesada.Application.Exceptions.EmailSenderException("provedor fora do ar");
            _fila.Enqueue(new Enviado(destinatarioEmail, assunto, corpoHtml));
            return Task.CompletedTask;
        }
    }
}
