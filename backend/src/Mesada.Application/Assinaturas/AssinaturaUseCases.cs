using Mesada.Application.Abstractions;
using Mesada.Application.Exceptions;
using Mesada.Application.Repositories;
using Mesada.Domain.Entities;
using Mesada.Domain.Enums;

namespace Mesada.Application.Assinaturas;

public sealed record MinhaAssinatura(
    Plano Plano,
    StatusAssinatura? Status,
    bool AguardandoConfirmacao,
    DateTimeOffset? DataInicio,
    DateTimeOffset? ProximaCobranca,
    IReadOnlyList<HistoricoCobranca> Cobrancas,
    IReadOnlyList<Plano> PlanosDisponiveis,
    bool PodeAlterar);

internal static class AssinaturaRegras
{
    public const string ProviderPagarMe = "pagarme";

    /// <summary>Só o Master financeiro ativo mexe em plano e pagamento. Conferido no banco, não por claim do token.</summary>
    public static async Task<UsuarioMaster> ExigirFinanceiroAsync(ITenantContextAccessor tenant, IMastersRepository masters, CancellationToken ct)
    {
        var id = tenant.UsuarioMasterId ?? throw new InvalidOperationException("Requisição sem Master autenticado.");
        var master = await masters.ObterPorIdAsync(id, ct) ?? throw new InvalidOperationException("Master autenticado não existe mais.");
        if (!master.IsFinanceiro || master.Status != "ativo")
            throw new PermissaoNegadaException("Só o responsável financeiro da família pode contratar ou cancelar o plano.");
        return master;
    }

    /// <summary>Assinatura com provedor mas ainda não confirmada por pagamento (aguarda o webhook).</summary>
    public static bool Aguardando(Assinatura a) => a.Status == StatusAssinatura.Trial && a.ProviderSubscriptionId is not null;
}

/// <summary>Plano atual (Free quando a família nunca assinou), cobranças recentes e planos disponíveis. Qualquer Master pode ver.</summary>
public sealed class ObterMinhaAssinaturaUseCase(
    IAssinaturasRepository assinaturas,
    IMastersRepository masters,
    ITenantContextAccessor tenant)
{
    public async Task<MinhaAssinatura> ExecutarAsync(CancellationToken ct = default)
    {
        var planos = await assinaturas.ListarPlanosAtivosAsync(ct);
        var vigente = await assinaturas.ObterVigenteAsync(ct);
        var plano = vigente?.Plano ?? planos.FirstOrDefault(p => p.PrecoMensal == 0)
            ?? throw new InvalidOperationException("Plano gratuito não encontrado — seed dos planos ausente.");
        var cobrancas = await assinaturas.ListarCobrancasRecentesAsync(20, ct);
        var eu = tenant.UsuarioMasterId is { } id ? await masters.ObterPorIdAsync(id, ct) : null;
        var podeAlterar = eu is { IsFinanceiro: true, Status: "ativo" };
        return new MinhaAssinatura(plano, vigente?.Status, vigente is not null && AssinaturaRegras.Aguardando(vigente),
            vigente?.DataInicio, vigente?.ProximaCobranca, cobrancas, planos, podeAlterar);
    }
}

/// <summary>
/// Contrata um plano pago com um cartão já tokenizado no navegador (o número do cartão nunca passa pelo nosso
/// backend). Versão 1: só sai de Free/teste/cancelada para um plano pago; trocar entre planos pagos é cancelar e
/// contratar de novo — evita ficar com duas cobranças ativas se uma das duas chamadas ao gateway falhar.
/// </summary>
public sealed class ContratarPlanoUseCase(
    IAssinaturasRepository assinaturas,
    IMastersRepository masters,
    IPaymentProvider provider,
    ITenantContextAccessor tenant,
    ITenantUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<MinhaAssinatura> ExecutarAsync(string planoCodigo, string cardToken, ObterMinhaAssinaturaUseCase obter, CancellationToken ct = default)
    {
        var master = await AssinaturaRegras.ExigirFinanceiroAsync(tenant, masters, ct);
        var familiaId = tenant.FamiliaId ?? throw new InvalidOperationException("Requisição sem contexto de família.");

        cardToken = (cardToken ?? "").Trim();
        if (cardToken.Length is 0 or > 200)
            throw new ValidacaoException("Dados do cartão ausentes. Preencha o cartão e tente de novo.");

        var plano = (await assinaturas.ListarPlanosAtivosAsync(ct)).FirstOrDefault(p => p.Codigo == planoCodigo)
            ?? throw new ValidacaoException("Plano não encontrado.");
        if (plano.PrecoMensal <= 0)
            throw new ValidacaoException("Este plano é gratuito e não precisa de pagamento.");

        var vigente = await assinaturas.ObterVigenteAsync(ct);
        if (vigente is { ProviderSubscriptionId: not null } && vigente.Status is StatusAssinatura.Ativa or StatusAssinatura.Inadimplente
            || vigente is not null && AssinaturaRegras.Aguardando(vigente))
            throw new ValidacaoException("A família já tem uma assinatura em andamento. Cancele-a antes de contratar outro plano.");

        var customerId = vigente?.ProviderCustomerId;
        AssinaturaNoProvider criada;
        try
        {
            customerId ??= await provider.CriarClienteAsync(familiaId, master.Nome, master.Email, ct);
            criada = await provider.CriarAssinaturaAsync(customerId, plano.Codigo, (int)Math.Round(plano.PrecoMensal * 100m), cardToken, ct);
        }
        catch (PaymentProviderException ex)
        {
            throw new PagamentoRecusadoException($"Não foi possível concluir o pagamento: {ex.Message}", ex);
        }

        if (criada.Recusada)
        {
            await TentarCancelarAsync(criada.Id, ct);
            throw new PagamentoRecusadoException("O cartão foi recusado. Confira os dados ou use outro cartão.");
        }

        try
        {
            var agora = clock.UtcNow;
            var status = criada.Confirmada ? StatusAssinatura.Ativa : StatusAssinatura.Trial; // Trial + id do provedor = aguardando o webhook
            if (vigente is null)
            {
                assinaturas.Adicionar(new Assinatura
                {
                    Id = Guid.NewGuid(), FamiliaId = familiaId, PlanoId = plano.Id, Status = status,
                    Provider = AssinaturaRegras.ProviderPagarMe, ProviderCustomerId = customerId, ProviderSubscriptionId = criada.Id,
                    DataInicio = agora, ProximaCobranca = criada.ProximaCobranca,
                });
            }
            else
            {
                vigente.PlanoId = plano.Id;
                vigente.Plano = plano;
                vigente.Status = status;
                vigente.Provider = AssinaturaRegras.ProviderPagarMe;
                vigente.ProviderCustomerId = customerId;
                vigente.ProviderSubscriptionId = criada.Id;
                vigente.DataInicio = agora;
                vigente.DataFim = null;
                vigente.ProximaCobranca = criada.ProximaCobranca;
            }
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch
        {
            // Cobrança criada no gateway sem registro aqui: desfaz para não cobrar quem não vê a assinatura.
            await TentarCancelarAsync(criada.Id, CancellationToken.None);
            throw;
        }

        return await obter.ExecutarAsync(ct);
    }

    private async Task TentarCancelarAsync(string subscriptionId, CancellationToken ct)
    {
        try { await provider.CancelarAssinaturaAsync(subscriptionId, ct); }
        catch (PaymentProviderException) { /* melhor esforço: a conciliação pelo webhook/painel do gateway cobre o resto */ }
    }
}

/// <summary>Cancela a assinatura no gateway e na família. Vale imediatamente (não há ciclo "pago até o fim" nesta versão).</summary>
public sealed class CancelarAssinaturaUseCase(
    IAssinaturasRepository assinaturas,
    IMastersRepository masters,
    IPaymentProvider provider,
    ITenantContextAccessor tenant,
    ITenantUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task ExecutarAsync(CancellationToken ct = default)
    {
        await AssinaturaRegras.ExigirFinanceiroAsync(tenant, masters, ct);

        var vigente = await assinaturas.ObterVigenteAsync(ct);
        if (vigente?.ProviderSubscriptionId is null)
            throw new ValidacaoException("Não há assinatura paga para cancelar.");

        try
        {
            await provider.CancelarAssinaturaAsync(vigente.ProviderSubscriptionId, ct);
        }
        catch (PaymentProviderException ex)
        {
            throw new PagamentoRecusadoException($"Não foi possível cancelar agora: {ex.Message}", ex);
        }

        vigente.Status = StatusAssinatura.Cancelada;
        vigente.DataFim = clock.UtcNow;
        vigente.ProximaCobranca = null;
        await unitOfWork.SaveChangesAsync(ct);
    }
}
