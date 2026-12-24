using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Mesada.Api.Contracts;
using Mesada.Application.Abstractions;
using Mesada.Domain.Entities;
using Mesada.Domain.Enums;
using Mesada.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Mesada.IntegrationTests;

/// <summary>
/// Fase 3 do plano: health check, listagem de filhos vinculados a uma tarefa
/// e histórico de execuções (feed de atividade / gráficos). Cada rota é
/// provada contra a Api e o Postgres reais, incluindo o isolamento por RLS
/// entre duas famílias e o controle de papel (Master x Comum).
/// </summary>
public sealed class HistoricoAderenciasHealthEndToEndTests : IClassFixture<MesadaWebApplicationFactory>, IAsyncLifetime
{
    private const string SenhaMasterA = "Teste@123";

    private readonly MesadaWebApplicationFactory _factory;
    private HttpClient _client = default!;

    private Guid _familiaAId;
    private Guid _familiaBId;
    private Guid _filhoAnaId;
    private Guid _filhoBrunoId;
    private Guid _tarefaId;
    private Guid _tarefaDeOutraFamiliaId;
    private Guid _categoriaId;
    private string _emailMasterA = default!;
    private string _tokenComum = default!;

    private static readonly DateTimeOffset Base = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);

    public HistoricoAderenciasHealthEndToEndTests(MesadaWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient();

        using var scope = _factory.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var tokens = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

        var familiaA = new Familia { Id = Guid.NewGuid(), Nome = "[teste-e2e] Família A - Histórico" };
        var familiaB = new Familia { Id = Guid.NewGuid(), Nome = "[teste-e2e] Família B - Histórico" };
        admin.Familias.AddRange(familiaA, familiaB);
        await admin.SaveChangesAsync();

        _emailMasterA = $"master-historico-{Guid.NewGuid():N}@teste.local";
        admin.UsuariosMaster.Add(new UsuarioMaster
        {
            Id = Guid.NewGuid(), FamiliaId = familiaA.Id, Nome = "Master A", Email = _emailMasterA,
            SenhaHash = hasher.Hash(SenhaMasterA), IsFinanceiro = true,
        });

        var ana = new UsuarioComum { Id = Guid.NewGuid(), FamiliaId = familiaA.Id, Nome = "Ana Teste", MesadaBase = 100m };
        var bruno = new UsuarioComum { Id = Guid.NewGuid(), FamiliaId = familiaA.Id, Nome = "Bruno Teste", MesadaBase = 100m };
        var carla = new UsuarioComum { Id = Guid.NewGuid(), FamiliaId = familiaA.Id, Nome = "Carla Teste", MesadaBase = 100m };
        var filhoB = new UsuarioComum { Id = Guid.NewGuid(), FamiliaId = familiaB.Id, Nome = "Filho de B", MesadaBase = 100m };
        admin.UsuariosComuns.AddRange(ana, bruno, carla, filhoB);

        var categoria = new Categoria { Id = Guid.NewGuid(), FamiliaId = familiaA.Id, Nome = "Casa" };
        var categoriaB = new Categoria { Id = Guid.NewGuid(), FamiliaId = familiaB.Id, Nome = "Casa de B" };
        admin.Categorias.AddRange(categoria, categoriaB);

        var tarefa = new Tarefa
        {
            Id = Guid.NewGuid(), FamiliaId = familiaA.Id, CategoriaId = categoria.Id, Nome = "Lavar a louça",
            ModoCalculo = ModoCalculo.ValorDireto, Valor = 4m, Natureza = NaturezaTarefa.Bonus, RequerAprovacao = true,
        };
        var tarefaB = new Tarefa
        {
            Id = Guid.NewGuid(), FamiliaId = familiaB.Id, CategoriaId = categoriaB.Id, Nome = "Tarefa de B",
            ModoCalculo = ModoCalculo.ValorDireto, Valor = 9m, Natureza = NaturezaTarefa.Bonus, RequerAprovacao = true,
        };
        admin.Tarefas.AddRange(tarefa, tarefaB);
        await admin.SaveChangesAsync();

        var aderenciaAna = new TarefaUsuario { Id = Guid.NewGuid(), FamiliaId = familiaA.Id, TarefaId = tarefa.Id, UsuarioComumId = ana.Id, ValorOverride = 6m };
        var aderenciaBruno = new TarefaUsuario { Id = Guid.NewGuid(), FamiliaId = familiaA.Id, TarefaId = tarefa.Id, UsuarioComumId = bruno.Id };
        // Aderência removida (Ativo = false) não pode aparecer na listagem.
        var aderenciaInativa = new TarefaUsuario { Id = Guid.NewGuid(), FamiliaId = familiaA.Id, TarefaId = tarefa.Id, UsuarioComumId = carla.Id, Ativo = false };
        var aderenciaDeB = new TarefaUsuario { Id = Guid.NewGuid(), FamiliaId = familiaB.Id, TarefaId = tarefaB.Id, UsuarioComumId = filhoB.Id };
        admin.TarefasUsuarios.AddRange(aderenciaAna, aderenciaBruno, aderenciaInativa, aderenciaDeB);
        await admin.SaveChangesAsync();

        // Três execuções da Ana em situações diferentes, uma do Bruno, uma de outra família.
        admin.Execucoes.AddRange(
            Execucao(familiaA.Id, aderenciaAna.Id, Base.AddDays(-2), StatusExecucao.Feito, StatusAprovacao.Aprovado, 6m),
            Execucao(familiaA.Id, aderenciaAna.Id, Base.AddDays(-1), StatusExecucao.Parcial, StatusAprovacao.Pendente, 3m, 50m),
            Execucao(familiaA.Id, aderenciaAna.Id, Base, StatusExecucao.NaoFeito, StatusAprovacao.Rejeitado, 0m, 0m),
            Execucao(familiaA.Id, aderenciaBruno.Id, Base.AddDays(-1).AddHours(1), StatusExecucao.Feito, StatusAprovacao.Aprovado, 4m),
            Execucao(familiaB.Id, aderenciaDeB.Id, Base, StatusExecucao.Feito, StatusAprovacao.Aprovado, 9m));
        await admin.SaveChangesAsync();

        _familiaAId = familiaA.Id;
        _familiaBId = familiaB.Id;
        _filhoAnaId = ana.Id;
        _filhoBrunoId = bruno.Id;
        _tarefaId = tarefa.Id;
        _tarefaDeOutraFamiliaId = tarefaB.Id;
        _categoriaId = categoria.Id;
        _tokenComum = tokens.GerarTokenComum(ana, "dispositivo-teste-historico");
    }

    private static Execucao Execucao(Guid familiaId, Guid tarefaUsuarioId, DateTimeOffset quando, StatusExecucao status, StatusAprovacao aprovacao, decimal valor, decimal percentual = 100m) => new()
    {
        Id = Guid.NewGuid(), FamiliaId = familiaId, TarefaUsuarioId = tarefaUsuarioId, DataExecucao = quando,
        Status = status, StatusAprovacao = aprovacao, ValorCalculado = valor, PercentualConclusao = percentual,
        // O banco exige aprovado_em quando a execução já foi decidida.
        AprovadoEm = aprovacao is StatusAprovacao.Aprovado or StatusAprovacao.Rejeitado ? quando : null,
    };

    public async Task DisposeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        await admin.Familias.Where(f => f.Id == _familiaAId || f.Id == _familiaBId).ExecuteDeleteAsync();
    }

    // ---- Health ----

    [Fact]
    public async Task Health_EAnonimo_ERespondeOk()
    {
        var response = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task HealthReady_EAnonimo_EConfirmaOBanco()
    {
        var response = await _client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"banco\":\"ok\"", await response.Content.ReadAsStringAsync());
    }

    // ---- Aderências da tarefa ----

    [Fact]
    public async Task ListarAderencias_TrazSoOsFilhosAtivosComOverride()
    {
        await AutenticarMasterAsync();
        var response = await _client.GetAsync($"/api/tarefas/{_tarefaId}/aderencias");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var lista = await response.Content.ReadFromJsonAsync<List<AderenciaResponse>>(MesadaJsonOptions.Default);

        Assert.Equal(2, lista!.Count);
        Assert.Contains(lista, a => a.UsuarioComumId == _filhoAnaId && a.ValorOverride == 6m);
        Assert.Contains(lista, a => a.UsuarioComumId == _filhoBrunoId && a.ValorOverride is null);
    }

    [Fact]
    public async Task ListarAderencias_TarefaDeOutraFamilia_Da404()
    {
        await AutenticarMasterAsync();
        var response = await _client.GetAsync($"/api/tarefas/{_tarefaDeOutraFamiliaId}/aderencias");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ListarAderencias_RemoverUmFilho_ELeFicaForaDaLista()
    {
        await AutenticarMasterAsync();
        var remover = await _client.DeleteAsync($"/api/tarefas/{_tarefaId}/aderencias/{_filhoBrunoId}");
        Assert.Equal(HttpStatusCode.NoContent, remover.StatusCode);

        var lista = await (await _client.GetAsync($"/api/tarefas/{_tarefaId}/aderencias"))
            .Content.ReadFromJsonAsync<List<AderenciaResponse>>(MesadaJsonOptions.Default);
        Assert.Single(lista!);
        Assert.Equal(_filhoAnaId, lista![0].UsuarioComumId);
    }

    // ---- Histórico de execuções ----

    [Fact]
    public async Task Historico_TrazTodasAsSituacoes_DaMaisRecenteParaAMaisAntiga_ComNomes()
    {
        await AutenticarMasterAsync();
        var historico = await ObterHistoricoAsync("");

        Assert.Equal(4, historico.Count); // nada da Família B
        Assert.True(historico.Zip(historico.Skip(1), (a, b) => a.DataExecucao >= b.DataExecucao).All(x => x));
        Assert.Equal(StatusAprovacao.Rejeitado, historico[0].StatusAprovacao);
        Assert.Contains(historico, e => e.StatusAprovacao == StatusAprovacao.Pendente);
        Assert.All(historico, e =>
        {
            Assert.Equal("Lavar a louça", e.NomeTarefa);
            Assert.Equal("Casa", e.NomeCategoria);
            Assert.Equal(_categoriaId, e.CategoriaId);
            Assert.Equal(_tarefaId, e.TarefaId);
        });
        Assert.Contains(historico, e => e.NomeFilho == "Bruno Teste" && e.UsuarioComumId == _filhoBrunoId);
    }

    [Fact]
    public async Task Historico_FiltraPorFilho()
    {
        await AutenticarMasterAsync();
        var historico = await ObterHistoricoAsync($"?usuarioComumId={_filhoAnaId}");
        Assert.Equal(3, historico.Count);
        Assert.All(historico, e => Assert.Equal(_filhoAnaId, e.UsuarioComumId));
    }

    [Fact]
    public async Task Historico_FiltraPorPeriodo_IncluindoOUltimoDia()
    {
        await AutenticarMasterAsync();
        // Base = 10/11 12:00 UTC. Período 09/11..09/11 pega só o dia anterior (Ana parcial + Bruno).
        var historico = await ObterHistoricoAsync("?de=2026-11-09&ate=2026-11-09");
        Assert.Equal(2, historico.Count);
        var soDoDia10 = await ObterHistoricoAsync("?de=2026-11-10&ate=2026-11-10");
        Assert.Single(soDoDia10);
    }

    [Fact]
    public async Task Historico_RespeitaOLimite()
    {
        await AutenticarMasterAsync();
        Assert.Single(await ObterHistoricoAsync("?limite=1"));
        // Valor absurdo ou zero não derruba nem devolve a tabela inteira sem teto.
        Assert.Equal(4, (await ObterHistoricoAsync("?limite=100000")).Count);
        Assert.Single(await ObterHistoricoAsync("?limite=0"));
    }

    [Fact]
    public async Task Historico_PeriodoInvertido_Da400()
    {
        await AutenticarMasterAsync();
        var response = await _client.GetAsync("/api/execucoes/historico?de=2026-11-10&ate=2026-11-01");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Historico_FilhoInexistente_Da404()
    {
        await AutenticarMasterAsync();
        var response = await _client.GetAsync($"/api/execucoes/historico?usuarioComumId={Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Historico_ComumNaoAcessa_E_SemTokenDa401()
    {
        var semToken = await _client.GetAsync("/api/execucoes/historico");
        Assert.Equal(HttpStatusCode.Unauthorized, semToken.StatusCode);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _tokenComum);
        var comoComum = await _client.GetAsync("/api/execucoes/historico");
        Assert.Equal(HttpStatusCode.Forbidden, comoComum.StatusCode);
    }

    private async Task<List<ExecucaoHistoricoResponse>> ObterHistoricoAsync(string query)
    {
        var response = await _client.GetAsync($"/api/execucoes/historico{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<ExecucaoHistoricoResponse>>(MesadaJsonOptions.Default))!;
    }

    private async Task AutenticarMasterAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/master/login", new { email = _emailMasterA, senha = SenhaMasterA }, MesadaJsonOptions.Default);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<TokenResponse>(MesadaJsonOptions.Default);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.Token);
    }
}
