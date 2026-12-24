using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Mesada.Api.Contracts;
using Mesada.Application.Abstractions;
using Mesada.Application.Administracao;
using Mesada.Domain.Entities;
using Mesada.Domain.Enums;
using Mesada.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Mesada.IntegrationTests;

/// <summary>
/// Fase 4: telas do Administrador (métricas, famílias, assinaturas, suporte), a aplicação das permissões de
/// grupo em cada área e a suspensão de família — provadas contra a Api e o Postgres reais. O banco é
/// compartilhado com outras famílias de teste, então as asserções usam nomes únicos, nunca totais absolutos.
/// </summary>
public sealed class PainelAdminEndToEndTests : IClassFixture<MesadaWebApplicationFactory>, IAsyncLifetime
{
    private const string SenhaMaster = "Teste@123";

    private readonly MesadaWebApplicationFactory _factory;
    private HttpClient _client = default!;

    private readonly string _sufixo = Guid.NewGuid().ToString("N")[..8];
    private Guid _familiaId;
    private Guid _outraFamiliaId;
    private Guid _ticketId;
    private Guid _ticketOutraFamiliaId;
    private Guid _grupoMetricasId;
    private Guid _grupoVazioId;
    private readonly List<Guid> _adminIds = [];
    private string _nomeFamilia = default!;
    private string _emailMaster = default!;
    private string _tokenOwner = default!;
    private string _tokenSoMetricas = default!;
    private string _tokenSemPermissao = default!;
    private string _tokenInativo = default!;

    public PainelAdminEndToEndTests(MesadaWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient();

        using var scope = _factory.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var tokens = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

        _nomeFamilia = $"[teste-e2e] Painel {_sufixo}";
        var familia = new Familia { Id = Guid.NewGuid(), Nome = _nomeFamilia };
        var outra = new Familia { Id = Guid.NewGuid(), Nome = $"[teste-e2e] Painel Outra {_sufixo}" };
        admin.Familias.AddRange(familia, outra);
        await admin.SaveChangesAsync();

        _emailMaster = $"master-painel-{_sufixo}@teste.local";
        var master = new UsuarioMaster
        {
            Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Master do Painel", Email = _emailMaster,
            SenhaHash = hasher.Hash(SenhaMaster), IsFinanceiro = true,
        };
        var masterOutra = new UsuarioMaster
        {
            Id = Guid.NewGuid(), FamiliaId = outra.Id, Nome = "Master da Outra", Email = $"master-outra-{_sufixo}@teste.local",
            SenhaHash = hasher.Hash(SenhaMaster), IsFinanceiro = true,
        };
        admin.UsuariosMaster.AddRange(master, masterOutra);
        admin.UsuariosComuns.Add(new UsuarioComum { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Filho do Painel", MesadaBase = 50m });

        var plano = await admin.Planos.Where(p => p.PrecoMensal > 0).OrderBy(p => p.PrecoMensal).FirstAsync(); // pago, para o MRR contar
        var assinatura = new Assinatura
        {
            Id = Guid.NewGuid(), FamiliaId = familia.Id, PlanoId = plano.Id, Status = StatusAssinatura.Ativa, DataInicio = DateTimeOffset.UtcNow.AddDays(-10),
        };
        admin.Assinaturas.Add(assinatura);
        await admin.SaveChangesAsync();
        admin.HistoricoCobrancas.Add(new HistoricoCobranca
        {
            Id = Guid.NewGuid(), FamiliaId = familia.Id, AssinaturaId = assinatura.Id, Valor = plano.PrecoMensal,
            Status = StatusCobranca.Pago, DataCobranca = DateTimeOffset.UtcNow.AddDays(-9),
        });

        var ticket = new SuporteTicket
        {
            Id = Guid.NewGuid(), FamiliaId = familia.Id, UsuarioMasterId = master.Id, Assunto = $"Não consigo aprovar {_sufixo}", Prioridade = "alta",
        };
        var ticketOutra = new SuporteTicket
        {
            Id = Guid.NewGuid(), FamiliaId = outra.Id, UsuarioMasterId = masterOutra.Id, Assunto = $"Ticket da outra família {_sufixo}",
        };
        admin.SuporteTickets.AddRange(ticket, ticketOutra);

        var grupoOwner = await admin.GruposAdministrador.SingleAsync(g => g.Nome == "Owner");
        var grupoMetricas = new GrupoAdministrador { Id = Guid.NewGuid(), Nome = $"[teste-e2e] Só métricas {_sufixo}", Permissoes = "{\"metricas\":true,\"familias\":false}" };
        var grupoVazio = new GrupoAdministrador { Id = Guid.NewGuid(), Nome = $"[teste-e2e] Sem nada {_sufixo}", Permissoes = "{}" };
        admin.GruposAdministrador.AddRange(grupoMetricas, grupoVazio);
        await admin.SaveChangesAsync();

        _tokenOwner = CriarAdmin(admin, tokens, hasher, "owner", grupoOwner, "ativo");
        _tokenSoMetricas = CriarAdmin(admin, tokens, hasher, "metricas", grupoMetricas, "ativo");
        _tokenSemPermissao = CriarAdmin(admin, tokens, hasher, "vazio", grupoVazio, "ativo");
        _tokenInativo = CriarAdmin(admin, tokens, hasher, "inativo", grupoOwner, "inativo");
        await admin.SaveChangesAsync();

        _familiaId = familia.Id;
        _outraFamiliaId = outra.Id;
        _ticketId = ticket.Id;
        _ticketOutraFamiliaId = ticketOutra.Id;
        _grupoMetricasId = grupoMetricas.Id;
        _grupoVazioId = grupoVazio.Id;
    }

    private string CriarAdmin(AdminDbContext admin, IJwtTokenService tokens, IPasswordHasher hasher, string rotulo, GrupoAdministrador grupo, string status)
    {
        var a = new Administrador
        {
            Id = Guid.NewGuid(), Nome = $"[teste-e2e] Admin {rotulo}", Email = $"admin-{rotulo}-{_sufixo}@teste.local",
            SenhaHash = hasher.Hash("Teste@1234"), GrupoId = grupo.Id, Status = status,
        };
        admin.Administradores.Add(a);
        _adminIds.Add(a.Id);
        return tokens.GerarTokenAdministrador(new Administrador { Id = a.Id, GrupoId = grupo.Id, Grupo = grupo });
    }

    public async Task DisposeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        await admin.Administradores.Where(a => _adminIds.Contains(a.Id)).ExecuteDeleteAsync();
        await admin.GruposAdministrador.Where(g => g.Id == _grupoMetricasId || g.Id == _grupoVazioId).ExecuteDeleteAsync();
        await admin.Familias.Where(f => f.Id == _familiaId || f.Id == _outraFamiliaId).ExecuteDeleteAsync();
    }

    // ---- Métricas ----

    [Fact]
    public async Task Metricas_Owner_TrazContagensMrrECrescimentoDeSeisMeses()
    {
        Autenticar(_tokenOwner);
        var response = await _client.GetAsync("/api/admin/metricas");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var m = await response.Content.ReadFromJsonAsync<MetricasAdmin>(MesadaJsonOptions.Default);

        Assert.True(m!.FamiliasAtivas >= 2);
        Assert.True(m.TotalMasters >= 2);
        Assert.True(m.TotalFilhos >= 1);
        Assert.True(m.AssinaturasPorStatus[StatusAssinatura.Ativa] >= 1);
        Assert.True(m.Mrr > 0);
        Assert.Equal(6, m.Crescimento.Count);
        Assert.True(m.Crescimento[^1].NovasFamilias >= 2); // as duas famílias deste teste nasceram agora
        Assert.True(m.TicketsAbertos >= 2);
    }

    // ---- Famílias ----

    [Fact]
    public async Task Familias_BuscaPeloNome_TrazContagensEAssinatura()
    {
        Autenticar(_tokenOwner);
        var lista = await Obter<List<FamiliaAdminItem>>($"/api/admin/familias?busca={Uri.EscapeDataString(_nomeFamilia)}");

        var f = Assert.Single(lista);
        Assert.Equal(_familiaId, f.Id);
        Assert.Equal(1, f.Masters);
        Assert.Equal(1, f.Filhos);
        Assert.Equal(StatusAssinatura.Ativa, f.Assinatura!.Status);
    }

    [Fact]
    public async Task Familias_BuscaComCuringaDoLike_NaoCasaTudo()
    {
        Autenticar(_tokenOwner);
        var lista = await Obter<List<FamiliaAdminItem>>("/api/admin/familias?busca=%25");
        Assert.Empty(lista);
    }

    [Fact]
    public async Task Familia_Detalhe_TrazMastersFilhosCobrancasETickets_E404ParaDesconhecida()
    {
        Autenticar(_tokenOwner);
        var d = await Obter<FamiliaAdminDetalhe>($"/api/admin/familias/{_familiaId}");

        Assert.Equal(_emailMaster, Assert.Single(d.Masters).Email);
        Assert.Single(d.Filhos);
        Assert.Single(d.Cobrancas);
        Assert.Contains(d.Tickets, t => t.Id == _ticketId);
        Assert.DoesNotContain(d.Tickets, t => t.Id == _ticketOutraFamiliaId);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/admin/familias/{Guid.NewGuid()}")).StatusCode);
    }

    // ---- Permissões de grupo ----

    [Fact]
    public async Task Permissoes_GrupoSoComMetricas_AcessaMetricasEMaisNada()
    {
        Autenticar(_tokenSoMetricas);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/api/admin/metricas")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/admin/familias")).StatusCode); // false explícito
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/admin/assinaturas")).StatusCode); // chave ausente
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/admin/planos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/admin/suporte/tickets")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.PostAsync($"/api/admin/familias/{_familiaId}/suspender", null)).StatusCode);
    }

    [Fact]
    public async Task Permissoes_GrupoVazio_NaoAcessaNenhumaArea()
    {
        Autenticar(_tokenSemPermissao);
        foreach (var rota in new[] { "metricas", "familias", "assinaturas", "planos", "suporte/tickets" })
            Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/admin/{rota}")).StatusCode);
    }

    [Fact]
    public async Task Permissoes_AdministradorInativoComTokenValido_E_Negado()
    {
        Autenticar(_tokenInativo);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/admin/metricas")).StatusCode);
    }

    [Fact]
    public async Task Permissoes_SemTokenDa401_EMasterDa403()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/admin/metricas")).StatusCode);

        Autenticar(await LoginMasterAsync());
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/admin/metricas")).StatusCode);
    }

    // ---- Suspensão ----

    [Fact]
    public async Task Suspender_BloqueiaLoginETokenJaEmitido_EReativarLibera()
    {
        var tokenMaster = await LoginMasterAsync();
        Autenticar(tokenMaster);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/api/filhos")).StatusCode); // aquece o cache como "ativa"

        Autenticar(_tokenOwner);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsync($"/api/admin/familias/{_familiaId}/suspender", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync($"/api/admin/familias/{_familiaId}/suspender", null)).StatusCode);
        var suspensa = await Obter<List<FamiliaAdminItem>>($"/api/admin/familias?busca={Uri.EscapeDataString(_nomeFamilia)}&status=Suspensa");
        Assert.Single(suspensa);

        // Token que já existia deixa de valer na hora…
        Autenticar(tokenMaster);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/filhos")).StatusCode);
        // …e novo login é recusado com mensagem clara (403), mas só quem acerta a senha vê isso.
        _client.DefaultRequestHeaders.Authorization = null;
        var login = await _client.PostAsJsonAsync("/api/auth/master/login", new { email = _emailMaster, senha = SenhaMaster }, MesadaJsonOptions.Default);
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Contains("suspenso", await login.Content.ReadAsStringAsync());
        var senhaErrada = await _client.PostAsJsonAsync("/api/auth/master/login", new { email = _emailMaster, senha = "errada" }, MesadaJsonOptions.Default);
        Assert.Equal(HttpStatusCode.Unauthorized, senhaErrada.StatusCode);

        Autenticar(_tokenOwner);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsync($"/api/admin/familias/{_familiaId}/reativar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync($"/api/admin/familias/{_familiaId}/reativar", null)).StatusCode);

        Autenticar(tokenMaster);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/api/filhos")).StatusCode);
    }

    [Fact]
    public async Task Suspender_FamiliaInexistente_Da404()
    {
        Autenticar(_tokenOwner);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsync($"/api/admin/familias/{Guid.NewGuid()}/suspender", null)).StatusCode);
    }

    // ---- Assinaturas e planos ----

    [Fact]
    public async Task Assinaturas_ListaEFiltraPorStatus_EPlanosVemDoSeed()
    {
        Autenticar(_tokenOwner);
        var ativas = await Obter<List<AssinaturaAdminItem>>("/api/admin/assinaturas?status=Ativa");
        var minha = Assert.Single(ativas, a => a.FamiliaId == _familiaId);
        Assert.Equal(_nomeFamilia, minha.NomeFamilia);
        Assert.Equal(StatusCobranca.Pago, minha.UltimaCobranca);

        var canceladas = await Obter<List<AssinaturaAdminItem>>("/api/admin/assinaturas?status=Cancelada");
        Assert.DoesNotContain(canceladas, a => a.FamiliaId == _familiaId);

        var planos = await Obter<List<PlanoAdminItem>>("/api/admin/planos");
        Assert.NotEmpty(planos);
    }

    // ---- Suporte ----

    [Fact]
    public async Task Suporte_AdminVeFilaEMudaStatus_ResolvidoMarcaDataEReabrirLimpa()
    {
        Autenticar(_tokenOwner);
        var abertos = await Obter<List<TicketAdminItem>>("/api/admin/suporte/tickets?status=Aberto");
        var t = Assert.Single(abertos, x => x.Id == _ticketId);
        Assert.Equal(_nomeFamilia, t.NomeFamilia);
        Assert.Equal("Master do Painel", t.NomeMaster);

        var resolvido = await _client.PutAsJsonAsync($"/api/admin/suporte/tickets/{_ticketId}/status", new AtualizarStatusTicketRequest(StatusTicket.Resolvido), MesadaJsonOptions.Default);
        Assert.Equal(HttpStatusCode.OK, resolvido.StatusCode);
        var r = await resolvido.Content.ReadFromJsonAsync<TicketAdminItem>(MesadaJsonOptions.Default);
        Assert.Equal(StatusTicket.Resolvido, r!.Status);
        Assert.NotNull(r.ResolvidoEm);

        var reaberto = await _client.PutAsJsonAsync($"/api/admin/suporte/tickets/{_ticketId}/status", new AtualizarStatusTicketRequest(StatusTicket.EmAndamento), MesadaJsonOptions.Default);
        var ra = await reaberto.Content.ReadFromJsonAsync<TicketAdminItem>(MesadaJsonOptions.Default);
        Assert.Null(ra!.ResolvidoEm);

        var inexistente = await _client.PutAsJsonAsync($"/api/admin/suporte/tickets/{Guid.NewGuid()}/status", new AtualizarStatusTicketRequest(StatusTicket.Fechado), MesadaJsonOptions.Default);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
    }

    [Fact]
    public async Task Suporte_MasterAbreTicket_VaiParaAFilaDoAdmin_EVeSoOsDaPropriaFamilia()
    {
        Autenticar(await LoginMasterAsync());
        var criar = await _client.PostAsJsonAsync("/api/suporte/tickets", new AbrirTicketRequest($"Erro ao fechar ciclo {_sufixo}", "Aparece uma tela branca.", "urgente"), MesadaJsonOptions.Default);
        Assert.Equal(HttpStatusCode.Created, criar.StatusCode);
        var novo = await criar.Content.ReadFromJsonAsync<TicketResponse>(MesadaJsonOptions.Default);
        Assert.Equal("urgente", novo!.Prioridade);
        Assert.Equal(StatusTicket.Aberto, novo.Status);

        var meus = await Obter<List<TicketResponse>>("/api/suporte/tickets");
        Assert.Contains(meus, t => t.Id == novo.Id);
        Assert.Contains(meus, t => t.Id == _ticketId);
        Assert.DoesNotContain(meus, t => t.Id == _ticketOutraFamiliaId); // RLS

        Autenticar(_tokenOwner);
        var fila = await Obter<List<TicketAdminItem>>("/api/admin/suporte/tickets?status=Aberto");
        Assert.Contains(fila, t => t.Id == novo.Id && t.NomeFamilia == _nomeFamilia);
    }

    [Theory]
    [InlineData("ab", null)]
    [InlineData("Assunto válido", "gravíssima")]
    public async Task Suporte_MasterComDadosInvalidos_Da400(string assunto, string? prioridade)
    {
        Autenticar(await LoginMasterAsync());
        var resposta = await _client.PostAsJsonAsync("/api/suporte/tickets", new AbrirTicketRequest(assunto, null, prioridade), MesadaJsonOptions.Default);
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Suporte_AdminNaoUsaARotaDoMaster()
    {
        Autenticar(_tokenOwner);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/suporte/tickets")).StatusCode);
    }

    // ---- helpers ----

    private void Autenticar(string token) => _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private async Task<T> Obter<T>(string url)
    {
        var response = await _client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>(MesadaJsonOptions.Default))!;
    }

    private async Task<string> LoginMasterAsync()
    {
        _client.DefaultRequestHeaders.Authorization = null;
        var response = await _client.PostAsJsonAsync("/api/auth/master/login", new { email = _emailMaster, senha = SenhaMaster }, MesadaJsonOptions.Default);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TokenResponse>(MesadaJsonOptions.Default))!.Token;
    }
}
