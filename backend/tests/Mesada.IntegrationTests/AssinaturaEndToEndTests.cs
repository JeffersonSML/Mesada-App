using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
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
/// Contratar/cancelar plano e webhooks do Pagar.me de ponta a ponta. O gateway é um fake (mesmo critério de
/// ResendEmailSenderTests/PagarMePaymentProviderTests: sem chave de sandbox, provamos o NOSSO fluxo, não a API
/// deles). Os payloads de webhook seguem o formato documentado do Pagar.me v5, mas só um webhook real de
/// sandbox confirma os nomes dos campos.
/// </summary>
public sealed class AssinaturaEndToEndTests : IClassFixture<MesadaWebApplicationFactory>, IAsyncLifetime
{
    private const string WebhookUser = "hook-user";
    private const string WebhookSenha = "hook-senha-de-teste";

    private readonly MesadaWebApplicationFactory _factory;
    private readonly FakeProvider _provider = new();
    private WebApplicationFactory<Program> _app = default!;
    private HttpClient _client = default!;

    private readonly string _sufixo = Guid.NewGuid().ToString("N")[..8];
    private Guid _familiaId, _outraFamiliaId;
    private string _tokenFinanceiro = default!, _tokenSecundario = default!, _tokenOutraFamilia = default!;

    public AssinaturaEndToEndTests(MesadaWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        _app = _factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("PagarMe:WebhookUser", WebhookUser);
            b.UseSetting("PagarMe:WebhookPassword", WebhookSenha);
            b.ConfigureServices(s =>
            {
                s.RemoveAll<IPaymentProvider>();
                s.AddSingleton<IPaymentProvider>(_provider);
            });
        });
        _client = _app.CreateClient();

        using var scope = _app.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var tokens = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

        var familia = new Familia { Id = Guid.NewGuid(), Nome = $"[teste-e2e] Assinatura {_sufixo}" };
        var outra = new Familia { Id = Guid.NewGuid(), Nome = $"[teste-e2e] Assinatura Outra {_sufixo}" };
        admin.Familias.AddRange(familia, outra);
        await admin.SaveChangesAsync();

        var fin = new UsuarioMaster { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Paula", Email = $"fin-{_sufixo}@teste.local", SenhaHash = hasher.Hash("x"), IsFinanceiro = true };
        var sec = new UsuarioMaster { Id = Guid.NewGuid(), FamiliaId = familia.Id, Nome = "Ricardo", Email = $"sec-{_sufixo}@teste.local", SenhaHash = hasher.Hash("x"), IsFinanceiro = false };
        var mo = new UsuarioMaster { Id = Guid.NewGuid(), FamiliaId = outra.Id, Nome = "Outra", Email = $"mo-{_sufixo}@teste.local", SenhaHash = hasher.Hash("x"), IsFinanceiro = true };
        admin.UsuariosMaster.AddRange(fin, sec, mo);
        await admin.SaveChangesAsync();

        _familiaId = familia.Id; _outraFamiliaId = outra.Id;
        _tokenFinanceiro = tokens.GerarTokenMaster(fin);
        _tokenSecundario = tokens.GerarTokenMaster(sec);
        _tokenOutraFamilia = tokens.GerarTokenMaster(mo);
    }

    public async Task DisposeAsync()
    {
        using var scope = _app.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        await admin.Familias.Where(f => f.Id == _familiaId || f.Id == _outraFamiliaId).ExecuteDeleteAsync();
        _app.Dispose();
    }

    // ---- leitura ----

    [Fact]
    public async Task Obter_SemAssinatura_MostraFreeEOsPlanosDisponiveis()
    {
        Autenticar(_tokenSecundario); // qualquer Master pode ver
        var a = await Obter();
        Assert.Equal("free", a.PlanoAtual.Codigo);
        Assert.Null(a.Status);
        Assert.Empty(a.Cobrancas);
        Assert.Contains(a.PlanosDisponiveis, p => p.Codigo == "basico" && p.PrecoMensal == 19.90m);
        Assert.Contains(a.PlanosDisponiveis, p => p.Codigo == "premium");
        Assert.False(a.PodeAlterar);

        Autenticar(_tokenFinanceiro);
        Assert.True((await Obter()).PodeAlterar);
    }

    [Fact]
    public async Task Obter_SemTokenDa401_FilhoDa403()
    {
        _client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/assinatura")).StatusCode);
    }

    // ---- contratar ----

    [Fact]
    public async Task Contratar_Financeiro_CobraNoGatewayEGravaAssinaturaAtiva()
    {
        Autenticar(_tokenFinanceiro);
        var r = await Contratar("basico", "token_abc");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var a = (await r.Content.ReadFromJsonAsync<MinhaAssinaturaResponse>(MesadaJsonOptions.Default))!;
        Assert.Equal("basico", a.PlanoAtual.Codigo);
        Assert.Equal(StatusAssinatura.Ativa, a.Status);
        Assert.False(a.AguardandoConfirmacao);
        Assert.NotNull(a.ProximaCobranca);

        var chamada = Assert.Single(_provider.Criadas);
        Assert.Equal(1990, chamada.Centavos);
        Assert.Equal("token_abc", chamada.CardToken);
        Assert.Equal("Paula", _provider.ClientesCriados.Single().Nome);

        var linha = await LerAssinaturaAsync();
        Assert.Equal("pagarme", linha!.Provider);
        Assert.Equal(chamada.IdRetornado, linha.ProviderSubscriptionId);
        Assert.StartsWith("cus_fake", linha.ProviderCustomerId);
    }

    [Fact]
    public async Task Contratar_MasterNaoFinanceiro_Da403_SemTocarNoGateway()
    {
        Autenticar(_tokenSecundario);
        var r = await Contratar("basico", "token_abc");
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Contains("financeiro", await r.Content.ReadAsStringAsync());
        Assert.Empty(_provider.Criadas);
        Assert.Empty(_provider.ClientesCriados);
        Assert.Null(await LerAssinaturaAsync());

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.PostAsync("/api/assinatura/cancelar", null)).StatusCode);
    }

    [Theory]
    [InlineData("free", "token_abc")]
    [InlineData("nao-existe", "token_abc")]
    [InlineData("basico", "")]
    [InlineData("basico", "   ")]
    public async Task Contratar_DadosInvalidos_Da400(string plano, string token)
    {
        Autenticar(_tokenFinanceiro);
        Assert.Equal(HttpStatusCode.BadRequest, (await Contratar(plano, token)).StatusCode);
        Assert.Empty(_provider.Criadas);
    }

    [Fact]
    public async Task Contratar_CartaoRecusado_Da402_CancelaNoGatewayENaoGravaNada()
    {
        _provider.StatusRetorno = "failed";
        Autenticar(_tokenFinanceiro);
        var r = await Contratar("basico", "token_abc");
        Assert.Equal(HttpStatusCode.PaymentRequired, r.StatusCode);
        Assert.Contains("recusado", await r.Content.ReadAsStringAsync());
        Assert.Single(_provider.Canceladas);
        Assert.Null(await LerAssinaturaAsync());
    }

    [Fact]
    public async Task Contratar_GatewayRecusaOuForaDoAr_Da402ComMensagem_ENaoGravaNada()
    {
        _provider.ErroNaCriacao = "token de cartão inválido";
        Autenticar(_tokenFinanceiro);
        var r = await Contratar("basico", "token_ruim");
        Assert.Equal(HttpStatusCode.PaymentRequired, r.StatusCode);
        Assert.Contains("token de cartão inválido", await r.Content.ReadAsStringAsync());
        Assert.Null(await LerAssinaturaAsync());
    }

    [Fact]
    public async Task Contratar_QuandoJaTemAssinatura_Da400_EmUsoSoDepoisDeCancelar()
    {
        Autenticar(_tokenFinanceiro);
        Assert.Equal(HttpStatusCode.OK, (await Contratar("basico", "t1")).StatusCode);
        var segunda = await Contratar("premium", "t2");
        Assert.Equal(HttpStatusCode.BadRequest, segunda.StatusCode);
        Assert.Contains("Cancele", await segunda.Content.ReadAsStringAsync());
        Assert.Single(_provider.Criadas);
    }

    [Fact]
    public async Task Cancelar_CancelaNoGatewayVoltaParaFree_EPermiteContratarDeNovo()
    {
        Autenticar(_tokenFinanceiro);
        await Contratar("basico", "t1");
        var subId = _provider.Criadas.Single().IdRetornado;

        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsync("/api/assinatura/cancelar", null)).StatusCode);
        Assert.Equal(subId, Assert.Single(_provider.Canceladas));
        var depois = await Obter();
        Assert.Equal("free", depois.PlanoAtual.Codigo);
        Assert.Null(depois.Status);

        // Cancelar sem assinatura vigente: 400.
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync("/api/assinatura/cancelar", null)).StatusCode);

        // Recontratar reaproveita o cliente do gateway? Não: a linha cancelada saiu de cena (a vigente é outra).
        Assert.Equal(HttpStatusCode.OK, (await Contratar("premium", "t3")).StatusCode);
        Assert.Equal("premium", (await Obter()).PlanoAtual.Codigo);
    }

    [Fact]
    public async Task Cancelar_GatewayFalha_Da402_EMantemAssinaturaAtiva()
    {
        Autenticar(_tokenFinanceiro);
        await Contratar("basico", "t1");
        _provider.ErroNoCancelamento = "gateway indisponível";
        var r = await _client.PostAsync("/api/assinatura/cancelar", null);
        Assert.Equal(HttpStatusCode.PaymentRequired, r.StatusCode);
        Assert.Equal(StatusAssinatura.Ativa, (await Obter()).Status);
    }

    [Fact]
    public async Task OutraFamilia_NaoVeAAssinaturaDaPrimeira()
    {
        Autenticar(_tokenFinanceiro);
        await Contratar("basico", "t1");
        Autenticar(_tokenOutraFamilia);
        var a = await Obter();
        Assert.Equal("free", a.PlanoAtual.Codigo);
        Assert.Null(a.Status);
    }

    // ---- pagamento pendente + webhooks ----

    [Fact]
    public async Task PagamentoPendente_FicaAguardando_EOWebhookDePagamentoConfirma_Idempotente()
    {
        _provider.StatusRetorno = "future";
        Autenticar(_tokenFinanceiro);
        var r = await Contratar("basico", "t1");
        var pendente = (await r.Content.ReadFromJsonAsync<MinhaAssinaturaResponse>(MesadaJsonOptions.Default))!;
        Assert.True(pendente.AguardandoConfirmacao);
        Assert.Equal(StatusAssinatura.Trial, pendente.Status);

        var subId = _provider.Criadas.Single().IdRetornado;
        var evento = Charge("charge.paid", $"ch_{_sufixo}", subId, 1990);
        Assert.Equal(HttpStatusCode.OK, (await Webhook(evento)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Webhook(evento)).StatusCode); // reenvio do gateway

        var a = await Obter();
        Assert.Equal(StatusAssinatura.Ativa, a.Status);
        Assert.False(a.AguardandoConfirmacao);
        var cobranca = Assert.Single(a.Cobrancas);
        Assert.Equal(19.90m, cobranca.Valor);
        Assert.Equal(StatusCobranca.Pago, cobranca.Status);
        Assert.NotNull(a.ProximaCobranca);
    }

    [Fact]
    public async Task Webhook_PagamentoFalhou_MarcaInadimplente_EPagamentoPosteriorReativa()
    {
        var subId = await ContratarBasicoAsync();
        await Webhook(Charge("charge.payment_failed", $"ch1_{_sufixo}", subId, 1990));
        var a = await Obter();
        Assert.Equal(StatusAssinatura.Inadimplente, a.Status);
        Assert.Equal(StatusCobranca.Falhou, a.Cobrancas.Single().Status);

        await Webhook(Charge("charge.paid", $"ch2_{_sufixo}", subId, 1990));
        Assert.Equal(StatusAssinatura.Ativa, (await Obter()).Status);
        Assert.Equal(2, (await Obter()).Cobrancas.Count);
    }

    [Fact]
    public async Task Webhook_EstornoEFinal_EventoAtrasadoNaoReabre()
    {
        var subId = await ContratarBasicoAsync();
        var charge = $"ch_{_sufixo}";
        await Webhook(Charge("charge.paid", charge, subId, 1990));
        await Webhook(Charge("charge.refunded", charge, subId, 1990));
        await Webhook(Charge("charge.paid", charge, subId, 1990)); // reenvio atrasado
        Assert.Equal(StatusCobranca.Estornado, (await Obter()).Cobrancas.Single().Status);
    }

    [Fact]
    public async Task Webhook_AssinaturaCancelada_VoltaParaFree_EPagamentoAtrasadoNaoRessuscita()
    {
        var subId = await ContratarBasicoAsync();
        var cancelada = $$$"""{"type":"subscription.canceled","data":{"id":"{{{subId}}}"}}""";
        Assert.Equal(HttpStatusCode.OK, (await Webhook(cancelada)).StatusCode);
        Assert.Equal("free", (await Obter()).PlanoAtual.Codigo);

        await Webhook(Charge("charge.paid", $"ch_{_sufixo}", subId, 1990));
        Assert.Null((await Obter()).Status);
    }

    [Fact]
    public async Task Webhook_AssinaturaDesconhecidaOuEventoNaoTratado_Da200SemEfeito()
    {
        Assert.Equal(HttpStatusCode.OK, (await Webhook(Charge("charge.paid", "ch_x", "sub_nao_existe", 1990))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Webhook("""{"type":"order.created","data":{"id":"or_1"}}""")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Webhook("""{"sem":"tipo"}""")).StatusCode);
        using var scope = _app.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        Assert.False(await admin.HistoricoCobrancas.AnyAsync(h => h.ProviderChargeId == "ch_x"));
    }

    [Fact]
    public async Task Webhook_SemCredenciaisOuComSenhaErrada_Da401_ComJsonQuebradoDa400()
    {
        var corpo = new StringContent(Charge("charge.paid", "ch_z", "sub_z", 100), Encoding.UTF8, "application/json");
        _client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsync("/api/webhooks/pagarme", corpo)).StatusCode);

        _client.DefaultRequestHeaders.Authorization = Basic(WebhookUser, "errada");
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsync("/api/webhooks/pagarme", new StringContent("{}", Encoding.UTF8, "application/json"))).StatusCode);

        // Um token de Master NÃO serve de credencial de webhook.
        Autenticar(_tokenFinanceiro);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsync("/api/webhooks/pagarme", new StringContent("{}", Encoding.UTF8, "application/json"))).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await Webhook("{quebrado")).StatusCode);
    }

    [Fact]
    public async Task Webhook_SemCredenciaisConfiguradas_Da503_NuncaAceitaAnonimo()
    {
        using var semConfig = _factory.CreateClient(); // fábrica padrão: PagarMe:Webhook* vazios
        var r = await semConfig.PostAsync("/api/webhooks/pagarme", new StringContent("{}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
    }

    [Fact]
    public async Task SemChaveDoPagarMe_ContratarResponde402ComMensagemClara()
    {
        using var scope = _factory.Services.CreateScope();
        var tokens = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        var master = await admin.UsuariosMaster.SingleAsync(m => m.FamiliaId == _familiaId && m.IsFinanceiro);
        using var cliente = _factory.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.GerarTokenMaster(master));
        var r = await cliente.PostAsJsonAsync("/api/assinatura/contratar", new ContratarPlanoRequest("basico", "tok"), MesadaJsonOptions.Default);
        Assert.Equal(HttpStatusCode.PaymentRequired, r.StatusCode);
        Assert.Contains("não está configurado", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PainelAdmin_VeAAssinaturaContratada()
    {
        await ContratarBasicoAsync();
        using var scope = _app.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        Assert.True(await admin.Assinaturas.AnyAsync(a => a.FamiliaId == _familiaId && a.Status == StatusAssinatura.Ativa && a.Provider == "pagarme"));
    }

    // ---- helpers ----

    private void Autenticar(string token) => _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private static AuthenticationHeaderValue Basic(string u, string s) =>
        new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{u}:{s}")));

    private async Task<string> ContratarBasicoAsync()
    {
        Autenticar(_tokenFinanceiro);
        (await Contratar("basico", "t1")).EnsureSuccessStatusCode();
        return _provider.Criadas.Last().IdRetornado;
    }

    private Task<HttpResponseMessage> Contratar(string plano, string token) =>
        _client.PostAsJsonAsync("/api/assinatura/contratar", new ContratarPlanoRequest(plano, token), MesadaJsonOptions.Default);

    private async Task<MinhaAssinaturaResponse> Obter()
    {
        var r = await _client.GetAsync("/api/assinatura");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<MinhaAssinaturaResponse>(MesadaJsonOptions.Default))!;
    }

    private async Task<Assinatura?> LerAssinaturaAsync()
    {
        using var scope = _app.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        return await admin.Assinaturas.AsNoTracking().SingleOrDefaultAsync(a => a.FamiliaId == _familiaId && a.Status != StatusAssinatura.Cancelada);
    }

    private static string Charge(string tipo, string chargeId, string subscriptionId, int centavos) => $$$"""
        {"id":"hook_1","type":"{{{tipo}}}","data":{"id":"{{{chargeId}}}","amount":{{{centavos}}},"status":"x",
         "paid_at":"{{{DateTime.UtcNow:O}}}","invoice":{"id":"in_1","subscriptionId":"{{{subscriptionId}}}"} }
        }
        """;

    private async Task<HttpResponseMessage> Webhook(string json)
    {
        var anterior = _client.DefaultRequestHeaders.Authorization;
        _client.DefaultRequestHeaders.Authorization = Basic(WebhookUser, WebhookSenha);
        try { return await _client.PostAsync("/api/webhooks/pagarme", new StringContent(json, Encoding.UTF8, "application/json")); }
        finally { _client.DefaultRequestHeaders.Authorization = anterior; }
    }

    private sealed record Criada(string IdRetornado, int Centavos, string CardToken);

    private sealed class FakeProvider : IPaymentProvider
    {
        public List<Criada> Criadas { get; } = [];
        public List<(Guid Familia, string Nome)> ClientesCriados { get; } = [];
        public List<string> Canceladas { get; } = [];
        public string StatusRetorno { get; set; } = "active";
        public string? ErroNaCriacao { get; set; }
        public string? ErroNoCancelamento { get; set; }

        public Task<string> CriarClienteAsync(Guid familiaId, string nome, string email, CancellationToken ct = default)
        {
            ClientesCriados.Add((familiaId, nome));
            return Task.FromResult($"cus_fake_{familiaId:N}");
        }

        public Task<AssinaturaNoProvider> CriarAssinaturaAsync(string providerCustomerId, string planoCodigo, int precoMensalCentavos, string cardToken, CancellationToken ct = default)
        {
            if (ErroNaCriacao is not null) throw new PaymentProviderException(ErroNaCriacao);
            var id = $"sub_fake_{Guid.NewGuid():N}";
            Criadas.Add(new Criada(id, precoMensalCentavos, cardToken));
            return Task.FromResult(new AssinaturaNoProvider(id, StatusRetorno, DateTimeOffset.UtcNow.AddMonths(1)));
        }

        public Task CancelarAssinaturaAsync(string providerSubscriptionId, CancellationToken ct = default)
        {
            if (ErroNoCancelamento is not null) throw new PaymentProviderException(ErroNoCancelamento);
            Canceladas.Add(providerSubscriptionId);
            return Task.CompletedTask;
        }
    }
}
