using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Mesada.Api.Contracts;
using Mesada.Application.Abstractions;
using Mesada.Application.Exceptions;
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
/// Push (FCM): registro de aparelhos, destinatários certos por evento, liga/desliga, limpeza de token morto e
/// isolamento entre famílias. O provedor é um coletor em memória; o adaptador FCM real não foi exercitado contra
/// um projeto Firebase (ver FcmPushNotificationSenderTests e docs/adr/0006-*.md).
/// </summary>
public sealed class PushEndToEndTests : IClassFixture<MesadaWebApplicationFactory>, IAsyncLifetime
{
    private readonly MesadaWebApplicationFactory _factory;
    private readonly Coletor _coletor = new();
    private WebApplicationFactory<Program> _app = default!;
    private HttpClient _client = default!;

    private readonly string _s = Guid.NewGuid().ToString("N")[..8];
    private Guid _familiaId, _outraFamiliaId, _filhoId, _aderenciaId, _aderencia2Id, _masterId, _masterInativoId, _masterOutraId;
    private string _tokenFilho = default!, _tokenMaster = default!, _tokenMasterOutra = default!;

    private string TokMaster => $"tok-master-{_s}-aaaaaaaaaaaa";
    private string TokMasterInativo => $"tok-inativo-{_s}-aaaaaaaaaaaa";
    private string TokFilho => $"tok-filho-{_s}-aaaaaaaaaaaaaa";
    private string TokOutra => $"tok-outra-{_s}-aaaaaaaaaaaaaa";

    public PushEndToEndTests(MesadaWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        _app = _factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.RemoveAll<IPushNotificationSender>();
            s.AddSingleton<IPushNotificationSender>(_coletor);
        }));
        _client = _app.CreateClient();

        using var scope = _app.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var tokens = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

        var familia = new Familia { Id = Guid.NewGuid(), Nome = $"[teste-e2e] Push {_s}" };
        var outra = new Familia { Id = Guid.NewGuid(), Nome = $"[teste-e2e] Push Outra {_s}" };
        admin.Familias.AddRange(familia, outra);
        await admin.SaveChangesAsync();

        var m1 = new UsuarioMaster { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Paula", Email = $"m1-{_s}@teste.local", SenhaHash = hasher.Hash("x"), IsFinanceiro = true };
        var m2 = new UsuarioMaster { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Antigo", Email = $"m2-{_s}@teste.local", SenhaHash = hasher.Hash("x"), Status = "inativo" };
        var mo = new UsuarioMaster { Id = Guid.NewGuid(), FamiliaId = outra.Id, Nome = "Outra", Email = $"mo-{_s}@teste.local", SenhaHash = hasher.Hash("x"), IsFinanceiro = true };
        var filho = new UsuarioComum { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Ana", MesadaBase = 100m };
        admin.UsuariosMaster.AddRange(m1, m2, mo);
        admin.UsuariosComuns.Add(filho);
        var cat = new Categoria { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Casa" };
        admin.Categorias.Add(cat);
        await admin.SaveChangesAsync();
        Tarefa T(string n) => new() { Id = Guid.NewGuid(), FamiliaId = familia.Id, CategoriaId = cat.Id, Nome = n, ModoCalculo = ModoCalculo.ValorDireto, Valor = 5m, Natureza = NaturezaTarefa.Bonus, RequerAprovacao = true };
        var t1 = T("Lavar prato"); var t2 = T("Arrumar a cama");
        admin.Tarefas.AddRange(t1, t2);
        await admin.SaveChangesAsync();
        var a1 = new TarefaUsuario { Id = Guid.NewGuid(), FamiliaId = familia.Id, TarefaId = t1.Id, UsuarioComumId = filho.Id };
        var a2 = new TarefaUsuario { Id = Guid.NewGuid(), FamiliaId = familia.Id, TarefaId = t2.Id, UsuarioComumId = filho.Id };
        admin.TarefasUsuarios.AddRange(a1, a2);
        // Aparelhos já cadastrados (inclusive de um Master inativo e de outra família, que nunca podem receber).
        admin.DispositivosPush.AddRange(
            new DispositivoPush { Id = Guid.NewGuid(), FamiliaId = familia.Id, Papel = "master", UsuarioId = m1.Id, Token = TokMaster, Plataforma = "android" },
            new DispositivoPush { Id = Guid.NewGuid(), FamiliaId = familia.Id, Papel = "master", UsuarioId = m2.Id, Token = TokMasterInativo, Plataforma = "ios" },
            new DispositivoPush { Id = Guid.NewGuid(), FamiliaId = familia.Id, Papel = "comum", UsuarioId = filho.Id, Token = TokFilho, Plataforma = "android" },
            new DispositivoPush { Id = Guid.NewGuid(), FamiliaId = outra.Id, Papel = "master", UsuarioId = mo.Id, Token = TokOutra, Plataforma = "android" });
        await admin.SaveChangesAsync();

        _familiaId = familia.Id; _outraFamiliaId = outra.Id; _filhoId = filho.Id; _aderenciaId = a1.Id; _aderencia2Id = a2.Id;
        _masterId = m1.Id; _masterInativoId = m2.Id; _masterOutraId = mo.Id;
        _tokenFilho = tokens.GerarTokenComum(filho, "disp");
        _tokenMaster = tokens.GerarTokenMaster(m1);
        _tokenMasterOutra = tokens.GerarTokenMaster(mo);
    }

    public async Task DisposeAsync()
    {
        using var scope = _app.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        await admin.Familias.Where(f => f.Id == _familiaId || f.Id == _outraFamiliaId).ExecuteDeleteAsync();
        _app.Dispose();
    }

    // ---- eventos ----

    [Fact]
    public async Task AprovacaoNecessaria_AvisaSoOsAparelhosDosMastersAtivos_UmaVezPorFila()
    {
        var r = await Marcar(_aderenciaId);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);

        var p = Assert.Single(_coletor.Todos);
        Assert.Equal(TokMaster, p.Token);
        Assert.Contains("aprovação", p.Titulo);
        Assert.Contains("Ana", p.Corpo);
        Assert.Contains("Lavar prato", p.Corpo);
        Assert.Equal("aprovacao_necessaria", p.Dados!["evento"]);

        await Marcar(_aderencia2Id); // já havia fila: sem novo push
        Assert.Single(_coletor.Todos);
    }

    [Fact]
    public async Task AprovarERejeitar_AvisamSoOFilho_ComIdDaExecucao()
    {
        var id1 = await MarcarEPegarId(_aderenciaId);
        var id2 = await MarcarEPegarId(_aderencia2Id);
        _coletor.Limpar();

        Autenticar(_tokenMaster);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync($"/api/execucoes/{id1}/aprovar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync($"/api/execucoes/{id2}/rejeitar", null)).StatusCode);

        Assert.Equal(2, _coletor.Todos.Count);
        Assert.All(_coletor.Todos, p => Assert.Equal(TokFilho, p.Token));
        var ok = _coletor.Todos.Single(p => p.Dados!["evento"] == "tarefa_aprovada");
        Assert.Contains("Lavar prato", ok.Corpo);
        Assert.Equal(id1.ToString(), ok.Dados!["execucaoId"]);
        var no = _coletor.Todos.Single(p => p.Dados!["evento"] == "tarefa_rejeitada");
        Assert.Contains("Arrumar a cama", no.Corpo);
        Assert.Equal(id2.ToString(), no.Dados!["execucaoId"]);
    }

    [Fact]
    public async Task MesadaFechada_AvisaMasterEFilho_SemValoresNoTexto()
    {
        Autenticar(_tokenMaster);
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync("/api/ciclos/fechar", new FecharCicloRequest(_filhoId, hoje, hoje), MesadaJsonOptions.Default)).StatusCode);

        Assert.Equal(2, _coletor.Todos.Count);
        var m = _coletor.Todos.Single(p => p.Token == TokMaster);
        Assert.Contains("Ana", m.Corpo);
        var f = _coletor.Todos.Single(p => p.Token == TokFilho);
        Assert.Contains("mesada", f.Titulo, StringComparison.OrdinalIgnoreCase);
        Assert.All(_coletor.Todos, p => Assert.DoesNotContain("R$", p.Titulo + p.Corpo));
        Assert.DoesNotContain(_coletor.Todos, p => p.Token == TokOutra || p.Token == TokMasterInativo);
    }

    [Fact]
    public async Task EventoDesligado_NaoEnvia_ELigarDeNovoVolta()
    {
        Autenticar(_tokenMaster);
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync("/api/notificacoes/push/TarefaAprovada", new AtualizarConfigPushRequest(false), MesadaJsonOptions.Default)).StatusCode);
        var id = await MarcarEPegarId(_aderenciaId);
        _coletor.Limpar();

        Autenticar(_tokenMaster);
        await _client.PostAsync($"/api/execucoes/{id}/aprovar", null);
        Assert.Empty(_coletor.Todos);

        var id2 = await MarcarEPegarId(_aderencia2Id);
        Autenticar(_tokenMaster);
        await _client.PutAsJsonAsync("/api/notificacoes/push/TarefaAprovada", new AtualizarConfigPushRequest(true), MesadaJsonOptions.Default);
        _coletor.Limpar();
        await _client.PostAsync($"/api/execucoes/{id2}/aprovar", null);
        Assert.Single(_coletor.Todos);
    }

    [Fact]
    public async Task TokenMorto_ApagadoDoBanco_OutrosContinuamRecebendo()
    {
        _coletor.Mortos.Add(TokMaster);
        await Marcar(_aderenciaId);
        Assert.Empty(await TokensNoBancoAsync(TokMaster));
        Assert.Single(await TokensNoBancoAsync(TokFilho)); // não tocou nos demais
    }

    [Fact]
    public async Task FalhaDoProvedor_NaoDerrubaMarcacaoNemAprovacao_ETokenSegueCadastrado()
    {
        _coletor.Falhar = true;
        var id = await MarcarEPegarId(_aderenciaId);
        Autenticar(_tokenMaster);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync($"/api/execucoes/{id}/aprovar", null)).StatusCode);
        Assert.NotEmpty(await TokensNoBancoAsync(TokMaster));
    }

    // ---- registro de aparelhos ----

    [Fact]
    public async Task Registrar_MasterEFilho_Idempotente_EIdentidadeVemDoToken()
    {
        var novo = $"tok-novo-{_s}-bbbbbbbbbbbbbbb";
        Autenticar(_tokenMaster);
        Assert.Equal(HttpStatusCode.NoContent, (await Registrar(novo, "Android")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Registrar(novo, "android")).StatusCode);
        var linhas = await LinhasAsync(novo);
        var l = Assert.Single(linhas);
        Assert.Equal(("master", _masterId, _familiaId, "android"), (l.Papel, l.UsuarioId, l.FamiliaId, l.Plataforma));

        var novoFilho = $"tok-novo-filho-{_s}-cccccccc";
        Autenticar(_tokenFilho);
        Assert.Equal(HttpStatusCode.NoContent, (await Registrar(novoFilho, "ios")).StatusCode);
        var lf = Assert.Single(await LinhasAsync(novoFilho));
        Assert.Equal(("comum", _filhoId), (lf.Papel, lf.UsuarioId));
    }

    [Fact]
    public async Task Registrar_Validacoes_E_SemLogin()
    {
        Autenticar(_tokenMaster);
        Assert.Equal(HttpStatusCode.BadRequest, (await Registrar("curto", "android")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Registrar("tem espaco no meio do token aaaaaaa", "android")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Registrar($"tok-ok-{_s}-dddddddddddddddd", "windows")).StatusCode);

        _client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await Registrar($"tok-ok-{_s}-dddddddddddddddd", "android")).StatusCode);
    }

    [Fact]
    public async Task Registrar_AparelhoQueMudaDeDono_PassaParaONovo_InclusiveEntreFamilias()
    {
        Autenticar(_tokenMasterOutra);
        Assert.Equal(HttpStatusCode.NoContent, (await Registrar(TokFilho, "android")).StatusCode);
        var l = Assert.Single(await LinhasAsync(TokFilho));
        Assert.Equal((_outraFamiliaId, "master", _masterOutraId), (l.FamiliaId, l.Papel, l.UsuarioId));

        // O filho original deixa de receber; quem recebe agora é o Master da outra família.
        await Marcar(_aderenciaId);
        Assert.DoesNotContain(_coletor.Todos, p => p.Token == TokFilho);
    }

    [Fact]
    public async Task Registrar_MantemSoOsDezMaisRecentesPorUsuario()
    {
        Autenticar(_tokenFilho);
        for (var i = 0; i < 12; i++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await Registrar($"tok-lote-{_s}-{i:00}-eeeeeeeeeeeeeeeee", "android")).StatusCode);
            await Task.Delay(15); // updated_at distinto
        }
        using var scope = _app.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        Assert.Equal(10, await admin.DispositivosPush.CountAsync(d => d.UsuarioId == _filhoId));
    }

    [Fact]
    public async Task Remover_ApagaSoOAparelhoDoProprioUsuario()
    {
        Autenticar(_tokenFilho);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsJsonAsync("/api/dispositivos/remover", new RemoverDispositivoRequest(TokMaster), MesadaJsonOptions.Default)).StatusCode);
        Assert.Single(await TokensNoBancoAsync(TokMaster)); // aparelho de outra pessoa: nada acontece

        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsJsonAsync("/api/dispositivos/remover", new RemoverDispositivoRequest(TokFilho), MesadaJsonOptions.Default)).StatusCode);
        Assert.Empty(await TokensNoBancoAsync(TokFilho));
    }

    // ---- config ----

    [Fact]
    public async Task Config_PadraoLigado_PersisteIsolaPorFamilia_RecusaEventoSemPush_FilhoNaoMexe()
    {
        Autenticar(_tokenMaster);
        var padrao = await _client.GetFromJsonAsync<List<ConfigPushEventoResponse>>("/api/notificacoes/push", MesadaJsonOptions.Default);
        Assert.Equal(4, padrao!.Count);
        Assert.All(padrao, c => Assert.True(c.Ativo));

        await _client.PutAsJsonAsync("/api/notificacoes/push/MesadaFechada", new AtualizarConfigPushRequest(false), MesadaJsonOptions.Default);
        var depois = await _client.GetFromJsonAsync<List<ConfigPushEventoResponse>>("/api/notificacoes/push", MesadaJsonOptions.Default);
        Assert.False(depois!.Single(c => c.Evento == EventoNotificacao.MesadaFechada).Ativo);

        Autenticar(_tokenMasterOutra);
        Assert.All((await _client.GetFromJsonAsync<List<ConfigPushEventoResponse>>("/api/notificacoes/push", MesadaJsonOptions.Default))!, c => Assert.True(c.Ativo));

        Autenticar(_tokenMaster);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PutAsJsonAsync("/api/notificacoes/push/TarefaPendente", new AtualizarConfigPushRequest(false), MesadaJsonOptions.Default)).StatusCode);

        Autenticar(_tokenFilho);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/notificacoes/push")).StatusCode);
    }

    [Fact]
    public void SemServiceAccount_OAppSobeComPushSoEmLog()
    {
        using var scope = _factory.Services.CreateScope();
        Assert.IsType<LogOnlyPushNotificationSender>(scope.ServiceProvider.GetRequiredService<IPushNotificationSender>());
    }

    // ---- helpers ----

    private void Autenticar(string token) => _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private Task<HttpResponseMessage> Registrar(string token, string plataforma) =>
        _client.PostAsJsonAsync("/api/dispositivos", new RegistrarDispositivoRequest(token, plataforma), MesadaJsonOptions.Default);

    private async Task<HttpResponseMessage> Marcar(Guid aderenciaId)
    {
        Autenticar(_tokenFilho);
        return await _client.PostAsJsonAsync("/api/execucoes", new MarcarExecucaoRequest(aderenciaId, StatusExecucao.Feito, 100m), MesadaJsonOptions.Default);
    }

    private async Task<Guid> MarcarEPegarId(Guid aderenciaId)
    {
        var r = await Marcar(aderenciaId);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<ExecucaoResponse>(MesadaJsonOptions.Default))!.Id;
    }

    private async Task<List<DispositivoPush>> LinhasAsync(string token)
    {
        using var scope = _app.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        return await admin.DispositivosPush.AsNoTracking().Where(d => d.Token == token).ToListAsync();
    }

    private async Task<List<string>> TokensNoBancoAsync(string token) => (await LinhasAsync(token)).Select(d => d.Token).ToList();

    private sealed record Enviado(string Token, string Titulo, string Corpo, IDictionary<string, string>? Dados);

    private sealed class Coletor : IPushNotificationSender
    {
        private ConcurrentQueue<Enviado> _fila = new();
        public ConcurrentBag<string> Mortos { get; } = [];
        public bool Falhar { get; set; }
        public IReadOnlyList<Enviado> Todos => _fila.ToList();
        public void Limpar() => _fila = new();

        public Task EnviarAsync(string tokenDispositivo, string titulo, string corpo, IDictionary<string, string>? dados = null, CancellationToken ct = default)
        {
            if (Mortos.Contains(tokenDispositivo)) throw new PushTokenInvalidoException("morto");
            if (Falhar) throw new PushNotificationException("provedor fora do ar");
            _fila.Enqueue(new Enviado(tokenDispositivo, titulo, corpo, dados));
            return Task.CompletedTask;
        }
    }
}
