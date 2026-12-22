using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Mesada.Api.Contracts;
using Mesada.Application.Abstractions;
using Mesada.Application.Exceptions;
using Mesada.Domain.Entities;
using Mesada.Domain.Enums;
using Mesada.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Mesada.IntegrationTests;

/// <summary>
/// Envio de foto de evidência: regras de quem pode anexar, validação pelo conteúdo do arquivo e
/// isolamento entre famílias. O storage é trocado por uma memória fake — o adaptador S3 real tem
/// seus próprios testes (S3EvidenceStorageServiceTests).
/// </summary>
public sealed class EvidenciasEndToEndTests : IClassFixture<MesadaWebApplicationFactory>, IAsyncLifetime
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46, 0, 1];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

    private readonly MesadaWebApplicationFactory _factory;
    private readonly FakeStorage _storage = new();
    private WebApplicationFactory<Program> _app = default!;
    private HttpClient _client = default!;

    private readonly string _sufixo = Guid.NewGuid().ToString("N")[..8];
    private Guid _familiaId, _outraFamiliaId, _filhoId, _outroFilhoId, _aderenciaFotoId, _aderenciaSemFotoId;
    private string _tokenFilho = default!, _tokenOutroFilho = default!, _tokenMaster = default!, _tokenMasterOutra = default!;

    public EvidenciasEndToEndTests(MesadaWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        _app = _factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.RemoveAll<IEvidenceStorageService>();
            s.AddSingleton<IEvidenceStorageService>(_storage);
        }));
        _client = _app.CreateClient();

        using var scope = _app.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var tokens = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

        var familia = new Familia { Id = Guid.NewGuid(), Nome = $"[teste-e2e] Evidências {_sufixo}" };
        var outra = new Familia { Id = Guid.NewGuid(), Nome = $"[teste-e2e] Evidências Outra {_sufixo}" };
        admin.Familias.AddRange(familia, outra);
        await admin.SaveChangesAsync();

        var master = new UsuarioMaster { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Master", Email = $"m-{_sufixo}@teste.local", SenhaHash = hasher.Hash("x"), IsFinanceiro = true };
        var masterOutra = new UsuarioMaster { Id = Guid.NewGuid(), FamiliaId = outra.Id, Nome = "Master Outra", Email = $"mo-{_sufixo}@teste.local", SenhaHash = hasher.Hash("x"), IsFinanceiro = true };
        var filho = new UsuarioComum { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Filho", MesadaBase = 50m };
        var outroFilho = new UsuarioComum { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Outro filho", MesadaBase = 50m };
        admin.UsuariosMaster.AddRange(master, masterOutra);
        admin.UsuariosComuns.AddRange(filho, outroFilho);
        var cat = new Categoria { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Casa" };
        admin.Categorias.Add(cat);
        await admin.SaveChangesAsync();

        Tarefa T(string nome, TipoEvidencia tipo) => new()
        {
            Id = Guid.NewGuid(), FamiliaId = familia.Id, CategoriaId = cat.Id, Nome = nome, ModoCalculo = ModoCalculo.ValorDireto,
            Valor = 5m, Natureza = NaturezaTarefa.Bonus, RequerAprovacao = true, TipoEvidencia = tipo,
        };
        var tFoto = T("Arrumar a cama", TipoEvidencia.Foto);
        var tSemFoto = T("Escovar os dentes", TipoEvidencia.Nenhuma);
        admin.Tarefas.AddRange(tFoto, tSemFoto);
        await admin.SaveChangesAsync();
        var aFoto = new TarefaUsuario { Id = Guid.NewGuid(), FamiliaId = familia.Id, TarefaId = tFoto.Id, UsuarioComumId = filho.Id };
        var aSem = new TarefaUsuario { Id = Guid.NewGuid(), FamiliaId = familia.Id, TarefaId = tSemFoto.Id, UsuarioComumId = filho.Id };
        admin.TarefasUsuarios.AddRange(aFoto, aSem);
        await admin.SaveChangesAsync();

        _familiaId = familia.Id; _outraFamiliaId = outra.Id; _filhoId = filho.Id; _outroFilhoId = outroFilho.Id;
        _aderenciaFotoId = aFoto.Id; _aderenciaSemFotoId = aSem.Id;
        _tokenFilho = tokens.GerarTokenComum(filho, "disp-1");
        _tokenOutroFilho = tokens.GerarTokenComum(outroFilho, "disp-2");
        _tokenMaster = tokens.GerarTokenMaster(master);
        _tokenMasterOutra = tokens.GerarTokenMaster(masterOutra);
    }

    public async Task DisposeAsync()
    {
        using var scope = _app.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        await admin.Familias.Where(f => f.Id == _familiaId || f.Id == _outraFamiliaId).ExecuteDeleteAsync();
        _app.Dispose();
    }

    [Fact]
    public async Task Filho_EnviaFoto_MasterVeComLinkTemporario_E_ContagemApareceNosPendentes()
    {
        var execucaoId = await MarcarAsync(_aderenciaFotoId);

        Autenticar(_tokenFilho);
        var enviado = await Enviar(execucaoId, Jpeg, "image/jpeg");
        Assert.Equal(HttpStatusCode.Created, enviado.StatusCode);
        var e = await enviado.Content.ReadFromJsonAsync<EvidenciaResponse>(MesadaJsonOptions.Default);
        Assert.Equal(TipoEvidencia.Foto, e!.Tipo);
        Assert.StartsWith("https://fake-storage.test/", e.Url);
        Assert.Equal("image/jpeg", Assert.Single(_storage.Enviados.Values).ContentType);
        Assert.Contains($"evidencias/{_familiaId}/{execucaoId}/", _storage.Enviados.Keys.Single());

        Autenticar(_tokenMaster);
        var lista = await _client.GetFromJsonAsync<List<EvidenciaResponse>>($"/api/execucoes/{execucaoId}/evidencias", MesadaJsonOptions.Default);
        Assert.Single(lista!);
        var pendentes = await _client.GetFromJsonAsync<List<ExecucaoResponse>>("/api/execucoes/pendentes", MesadaJsonOptions.Default);
        var p = Assert.Single(pendentes!, x => x.Id == execucaoId);
        Assert.Equal(1, p.QuantidadeEvidencias);
        Assert.Equal(TipoEvidencia.Foto, p.TipoEvidencia);
    }

    [Fact]
    public async Task Envio_AceitaPngEWebp_RecusaOQueNaoEImagem_MesmoComContentTypeMentiroso()
    {
        var id = await MarcarAsync(_aderenciaFotoId);
        Autenticar(_tokenFilho);
        Assert.Equal(HttpStatusCode.Created, (await Enviar(id, Png, "image/png")).StatusCode);

        var html = System.Text.Encoding.UTF8.GetBytes("<html><script>alert(1)</script></html>");
        var falso = await Enviar(id, html, "image/jpeg");
        Assert.Equal(HttpStatusCode.BadRequest, falso.StatusCode);
        Assert.Contains("JPEG, PNG ou WebP", await falso.Content.ReadAsStringAsync());
        Assert.Single(_storage.Enviados); // o arquivo recusado nem chegou ao storage
    }

    [Fact]
    public async Task Envio_RecusaArquivoVazioGrandeDemaisEMaisDeTresFotos()
    {
        var id = await MarcarAsync(_aderenciaFotoId);
        Autenticar(_tokenFilho);

        Assert.Equal(HttpStatusCode.BadRequest, (await Enviar(id, [], "image/jpeg")).StatusCode);

        var grande = new byte[5 * 1024 * 1024 + 1];
        Jpeg.CopyTo(grande, 0);
        var resposta = await Enviar(id, grande, "image/jpeg");
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains("5 MB", await resposta.Content.ReadAsStringAsync());

        for (var i = 0; i < 3; i++) Assert.Equal(HttpStatusCode.Created, (await Enviar(id, Jpeg, "image/jpeg")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Enviar(id, Jpeg, "image/jpeg")).StatusCode);
    }

    [Fact]
    public async Task Envio_TarefaSemFoto_Da400_ExecucaoDeOutroFilhoDa404_SemTokenDa401_MasterDa403()
    {
        var semFoto = await MarcarAsync(_aderenciaSemFotoId);
        Autenticar(_tokenFilho);
        var r = await Enviar(semFoto, Jpeg, "image/jpeg");
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("não pede foto", await r.Content.ReadAsStringAsync());

        var comFoto = await MarcarAsync(_aderenciaFotoId);
        Autenticar(_tokenOutroFilho);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(comFoto, Jpeg, "image/jpeg")).StatusCode);

        _client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await Enviar(comFoto, Jpeg, "image/jpeg")).StatusCode);

        Autenticar(_tokenMaster);
        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(comFoto, Jpeg, "image/jpeg")).StatusCode);
        Assert.Empty(_storage.Enviados);
    }

    [Fact]
    public async Task Envio_DepoisDeDecidida_Da400()
    {
        var id = await MarcarAsync(_aderenciaFotoId);
        Autenticar(_tokenMaster);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync($"/api/execucoes/{id}/aprovar", null)).StatusCode);

        Autenticar(_tokenFilho);
        var r = await Enviar(id, Jpeg, "image/jpeg");
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("aguardando aprovação", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Listar_MasterDeOutraFamilia_Da404_EFilhoNaoPodeListar()
    {
        var id = await MarcarAsync(_aderenciaFotoId);
        Autenticar(_tokenFilho);
        await Enviar(id, Jpeg, "image/jpeg");
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/execucoes/{id}/evidencias")).StatusCode);

        Autenticar(_tokenMasterOutra);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/execucoes/{id}/evidencias")).StatusCode); // RLS
    }

    [Fact]
    public async Task Envio_FalhaNoStorage_Da503SemCriarEvidencia()
    {
        var id = await MarcarAsync(_aderenciaFotoId);
        _storage.Falhar = true;
        Autenticar(_tokenFilho);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Enviar(id, Jpeg, "image/jpeg")).StatusCode);

        _storage.Falhar = false;
        Autenticar(_tokenMaster);
        var lista = await _client.GetFromJsonAsync<List<EvidenciaResponse>>($"/api/execucoes/{id}/evidencias", MesadaJsonOptions.Default);
        Assert.Empty(lista!);
    }

    [Fact]
    public async Task MinhasTarefas_InformaSeATarefaPedeFoto()
    {
        Autenticar(_tokenFilho);
        var tarefas = await _client.GetFromJsonAsync<List<MinhaTarefaResponse>>("/api/tarefas/minhas", MesadaJsonOptions.Default);
        Assert.Equal(TipoEvidencia.Foto, tarefas!.Single(t => t.Nome == "Arrumar a cama").TipoEvidencia);
        Assert.Equal(TipoEvidencia.Nenhuma, tarefas!.Single(t => t.Nome == "Escovar os dentes").TipoEvidencia);
    }

    // ---- helpers ----

    private void Autenticar(string token) => _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private async Task<Guid> MarcarAsync(Guid aderenciaId)
    {
        Autenticar(_tokenFilho);
        var r = await _client.PostAsJsonAsync("/api/execucoes", new MarcarExecucaoRequest(aderenciaId, StatusExecucao.Feito, 100m), MesadaJsonOptions.Default);
        r.EnsureSuccessStatusCode();
        return (await r.Content.ReadFromJsonAsync<ExecucaoResponse>(MesadaJsonOptions.Default))!.Id;
    }

    private Task<HttpResponseMessage> Enviar(Guid execucaoId, byte[] bytes, string contentType)
    {
        var conteudo = new ByteArrayContent(bytes);
        conteudo.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        var form = new MultipartFormDataContent { { conteudo, "arquivo", "foto" } };
        return _client.PostAsync($"/api/execucoes/{execucaoId}/evidencias", form);
    }

    private sealed class FakeStorage : IEvidenceStorageService
    {
        public ConcurrentDictionary<string, (string ContentType, int Tamanho)> Enviados { get; } = new();
        public bool Falhar { get; set; }

        public async Task<string> EnviarAsync(Guid familiaId, Guid execucaoId, Stream conteudo, string contentType, CancellationToken ct = default)
        {
            if (Falhar) throw new EvidenceStorageException("storage fora do ar");
            using var ms = new MemoryStream();
            await conteudo.CopyToAsync(ms, ct);
            var chave = $"evidencias/{familiaId}/{execucaoId}/{Guid.NewGuid()}";
            Enviados[chave] = (contentType, (int)ms.Length);
            return chave;
        }

        public Task<Uri> ObterUrlTemporariaAsync(string storageKey, TimeSpan validade, CancellationToken ct = default) =>
            Task.FromResult(new Uri($"https://fake-storage.test/{storageKey}?expira={(int)validade.TotalSeconds}"));
    }
}
