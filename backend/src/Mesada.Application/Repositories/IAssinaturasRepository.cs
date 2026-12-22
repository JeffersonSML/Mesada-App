using Mesada.Domain.Entities;

namespace Mesada.Application.Repositories;

/// <summary>Tenant-scoped (AppDbContext / RLS): a família só enxerga a própria assinatura e as próprias cobranças.</summary>
public interface IAssinaturasRepository
{
    /// <summary>A assinatura não cancelada da família (no máximo uma, por índice único), com o plano.</summary>
    Task<Assinatura?> ObterVigenteAsync(CancellationToken ct = default);

    Task<IReadOnlyList<HistoricoCobranca>> ListarCobrancasRecentesAsync(int limite, CancellationToken ct = default);

    /// <summary>Planos ativos, do mais barato ao mais caro.</summary>
    Task<IReadOnlyList<Plano>> ListarPlanosAtivosAsync(CancellationToken ct = default);

    void Adicionar(Assinatura assinatura);
}

/// <summary>Admin-scoped (BYPASSRLS): o webhook do gateway chega sem tenant e precisa localizar a assinatura pelo id do provedor.</summary>
public interface IAssinaturasWebhookRepository
{
    Task<Assinatura?> ObterPorProviderSubscriptionIdAsync(string providerSubscriptionId, CancellationToken ct = default);

    Task<HistoricoCobranca?> ObterCobrancaPorChargeIdAsync(string providerChargeId, CancellationToken ct = default);

    void AdicionarCobranca(HistoricoCobranca cobranca);
}
