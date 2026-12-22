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

/// <summary>Telas "Meu saldo" e "Histórico" do app do filho: só os dados do próprio filho autenticado.</summary>
public sealed class MeuPainelEndToEndTests : IClassFixture<MesadaWebApplicationFactory>, IAsyncLifetime
{
    private readonly MesadaWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private readonly string _s = Guid.NewGuid().ToString("N")[..8];
    private Guid _familiaId, _aderenciaAna, _aderenciaBia;
    private string _tokenAna = default!, _tokenBia = default!, _tokenMaster = default!;

    public MeuPainelEndToEndTests(MesadaWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    public async Task InitializeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var tokens = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

        var familia = new Familia { Id = Guid.NewGuid(), Nome = $"[teste-e2e] Meu {_s}" };
        admin.Familias.Add(familia);
        await admin.SaveChangesAsync();
        var master = new UsuarioMaster { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Paula", Email = $"m-{_s}@teste.local", SenhaHash = hasher.Hash("x"), IsFinanceiro = true };
        var ana = new UsuarioComum { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Ana", MesadaBase = 100m };
        var bia = new UsuarioComum { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Bia", MesadaBase = 50m };
        var cat = new Categoria { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Casa" };
        admin.UsuariosMaster.Add(master);
        admin.UsuariosComuns.AddRange(ana, bia);
        admin.Categorias.Add(cat);
        await admin.SaveChangesAsync();
        var t = new Tarefa { Id = Guid.NewGuid(), FamiliaId = familia.Id, CategoriaId = cat.Id, Nome = "Lavar prato", ModoCalculo = ModoCalculo.ValorDireto, Valor = 5m, Natureza = NaturezaTarefa.Bonus, RequerAprovacao = false };
        admin.Tarefas.Add(t);
        await admin.SaveChangesAsync();
        var aa = new TarefaUsuario { Id = Guid.NewGuid(), FamiliaId = familia.Id, TarefaId = t.Id, UsuarioComumId = ana.Id };
        var ab = new TarefaUsuario { Id = Guid.NewGuid(), FamiliaId = familia.Id, TarefaId = t.Id, UsuarioComumId = bia.Id };
        admin.TarefasUsuarios.AddRange(aa, ab);
        await admin.SaveChangesAsync();

        _familiaId = familia.Id; _aderenciaAna = aa.Id; _aderenciaBia = ab.Id;
        _tokenAna = tokens.GerarTokenComum(ana, "disp-a");
        _tokenBia = tokens.GerarTokenComum(bia, "disp-b");
        _tokenMaster = tokens.GerarTokenMaster(master);
    }

    public async Task DisposeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        await admin.Familias.Where(f => f.Id == _familiaId).ExecuteDeleteAsync();
    }

    [Fact]
    public async Task Saldo_MostraSoOCicloDoProprioFilho_ComAExecucaoDele()
    {
        await Marcar(_tokenAna, _aderenciaAna);
        await Marcar(_tokenBia, _aderenciaBia);

        Autenticar(_tokenAna);
        var s = await _client.GetFromJsonAsync<CicloAtualResponse>("/api/meu/saldo", MesadaJsonOptions.Default);
        Assert.Equal(100m, s!.MesadaBase);
        Assert.Equal(5m, s.SomaBonus);
        Assert.Equal(105m, s.ValorFinalPrevisto);

        Autenticar(_tokenBia);
        var sb = await _client.GetFromJsonAsync<CicloAtualResponse>("/api/meu/saldo", MesadaJsonOptions.Default);
        Assert.Equal(50m, sb!.MesadaBase);
    }

    [Fact]
    public async Task Historico_SoDoProprioFilho_ELimiteRespeitado()
    {
        await Marcar(_tokenAna, _aderenciaAna);
        await Marcar(_tokenAna, _aderenciaAna);
        await Marcar(_tokenBia, _aderenciaBia);

        Autenticar(_tokenAna);
        var h = await _client.GetFromJsonAsync<List<ExecucaoHistoricoResponse>>("/api/meu/historico", MesadaJsonOptions.Default);
        Assert.Equal(2, h!.Count);
        Assert.All(h, e => Assert.Equal("Ana", e.NomeFilho));

        var um = await _client.GetFromJsonAsync<List<ExecucaoHistoricoResponse>>("/api/meu/historico?limite=1", MesadaJsonOptions.Default);
        Assert.Single(um!);
    }

    [Fact]
    public async Task Ciclos_ListaOsFechadosDoFilho()
    {
        Autenticar(_tokenAna);
        Assert.Empty((await _client.GetFromJsonAsync<List<CicloResponse>>("/api/meu/ciclos", MesadaJsonOptions.Default))!);

        Autenticar(_tokenMaster);
        var ana = await ObterIdAsync("Ana");
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync("/api/ciclos/fechar", new FecharCicloRequest(ana, hoje, hoje), MesadaJsonOptions.Default)).StatusCode);

        Autenticar(_tokenAna);
        var c = await _client.GetFromJsonAsync<List<CicloResponse>>("/api/meu/ciclos", MesadaJsonOptions.Default);
        Assert.Single(c!);
        Assert.Equal(ana, c![0].UsuarioComumId);
        Autenticar(_tokenBia);
        Assert.Empty((await _client.GetFromJsonAsync<List<CicloResponse>>("/api/meu/ciclos", MesadaJsonOptions.Default))!);
    }

    [Fact]
    public async Task MasterESemLogin_NaoAcessam()
    {
        Autenticar(_tokenMaster);
        foreach (var rota in new[] { "saldo", "ciclos", "historico" })
            Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/meu/{rota}")).StatusCode);
        _client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/meu/saldo")).StatusCode);
    }

    [Fact]
    public async Task Marcar_ComMesmaChave_NaoDuplica_Devolve200ComAMesmaExecucao()
    {
        Autenticar(_tokenAna);
        var chave = Guid.NewGuid();
        var req = new MarcarExecucaoRequest(_aderenciaAna, StatusExecucao.Feito, 100m, chave);
        var a = await _client.PostAsJsonAsync("/api/execucoes", req, MesadaJsonOptions.Default);
        var b = await _client.PostAsJsonAsync("/api/execucoes", req, MesadaJsonOptions.Default);
        Assert.Equal(HttpStatusCode.Created, a.StatusCode);
        Assert.Equal(HttpStatusCode.OK, b.StatusCode);
        Assert.Equal((await a.Content.ReadFromJsonAsync<ExecucaoResponse>(MesadaJsonOptions.Default))!.Id,
                     (await b.Content.ReadFromJsonAsync<ExecucaoResponse>(MesadaJsonOptions.Default))!.Id);

        Assert.Single((await _client.GetFromJsonAsync<List<ExecucaoHistoricoResponse>>("/api/meu/historico", MesadaJsonOptions.Default))!);
        Assert.Equal(5m, (await _client.GetFromJsonAsync<CicloAtualResponse>("/api/meu/saldo", MesadaJsonOptions.Default))!.SomaBonus); // bônus não dobrou
    }

    [Fact]
    public async Task Marcar_ChaveDeOutroFilho_Da400_ESemChaveContinuaComoAntes()
    {
        var chave = Guid.NewGuid();
        Autenticar(_tokenAna);
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync("/api/execucoes", new MarcarExecucaoRequest(_aderenciaAna, StatusExecucao.Feito, 100m, chave), MesadaJsonOptions.Default)).StatusCode);

        Autenticar(_tokenBia);
        var r = await _client.PostAsJsonAsync("/api/execucoes", new MarcarExecucaoRequest(_aderenciaBia, StatusExecucao.Feito, 100m, chave), MesadaJsonOptions.Default);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);

        // Sem chave, duas marcações seguem sendo duas execuções (comportamento anterior preservado).
        Autenticar(_tokenAna);
        await Marcar(_tokenAna, _aderenciaAna);
        await Marcar(_tokenAna, _aderenciaAna);
        Assert.Equal(3, (await _client.GetFromJsonAsync<List<ExecucaoHistoricoResponse>>("/api/meu/historico", MesadaJsonOptions.Default))!.Count);
    }

    [Fact]
    public async Task Marcar_ComHoraDoAparelho_ValeDentroDaJanela_NuncaNoFuturo()
    {
        Autenticar(_tokenAna);
        var agora = DateTimeOffset.UtcNow;
        async Task<DateTimeOffset> Enviar(DateTimeOffset h)
        {
            var r = await _client.PostAsJsonAsync("/api/execucoes", new MarcarExecucaoRequest(_aderenciaAna, StatusExecucao.Feito, 100m, Guid.NewGuid(), h), MesadaJsonOptions.Default);
            Assert.Equal(HttpStatusCode.Created, r.StatusCode);
            return (await r.Content.ReadFromJsonAsync<ExecucaoResponse>(MesadaJsonOptions.Default))!.DataExecucao;
        }

        var doisDias = await Enviar(agora.AddDays(-2));
        Assert.InRange((agora.AddDays(-2) - doisDias).Duration().TotalSeconds, 0, 1);

        var futuro = await Enviar(agora.AddHours(5));
        Assert.True(futuro <= DateTimeOffset.UtcNow.AddSeconds(1));
        Assert.True(futuro >= agora.AddSeconds(-1));

        var antigo = await Enviar(agora.AddDays(-30));
        Assert.InRange((agora.AddDays(-7) - antigo).Duration().TotalSeconds, 0, 2); // recortado para 7 dias
    }

    private void Autenticar(string token) => _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private async Task Marcar(string token, Guid aderencia)
    {
        Autenticar(token);
        var r = await _client.PostAsJsonAsync("/api/execucoes", new MarcarExecucaoRequest(aderencia, StatusExecucao.Feito, 100m), MesadaJsonOptions.Default);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
    }

    private async Task<Guid> ObterIdAsync(string nome)
    {
        using var scope = _factory.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        return await admin.UsuariosComuns.Where(u => u.FamiliaId == _familiaId && u.Nome == nome).Select(u => u.Id).SingleAsync();
    }
}
