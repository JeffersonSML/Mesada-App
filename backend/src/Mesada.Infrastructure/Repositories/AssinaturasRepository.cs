using Mesada.Application.Repositories;
using Mesada.Domain.Entities;
using Mesada.Domain.Enums;
using Mesada.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Mesada.Infrastructure.Repositories;

public sealed class AssinaturasRepository(AppDbContext db) : IAssinaturasRepository
{
    public Task<Assinatura?> ObterVigenteAsync(CancellationToken ct = default) =>
        db.Assinaturas.Include(a => a.Plano).SingleOrDefaultAsync(a => a.Status != StatusAssinatura.Cancelada, ct);

    public async Task<IReadOnlyList<HistoricoCobranca>> ListarCobrancasRecentesAsync(int limite, CancellationToken ct = default) =>
        await db.HistoricoCobrancas.OrderByDescending(h => h.DataCobranca).Take(limite).ToListAsync(ct);

    public async Task<IReadOnlyList<Plano>> ListarPlanosAtivosAsync(CancellationToken ct = default) =>
        await db.Planos.Where(p => p.Ativo).OrderBy(p => p.PrecoMensal).ToListAsync(ct);

    public void Adicionar(Assinatura assinatura) => db.Assinaturas.Add(assinatura);
}

public sealed class AdminAssinaturasWebhookRepository(AdminDbContext db) : IAssinaturasWebhookRepository
{
    public Task<Assinatura?> ObterPorProviderSubscriptionIdAsync(string providerSubscriptionId, CancellationToken ct = default) =>
        db.Assinaturas.SingleOrDefaultAsync(a => a.ProviderSubscriptionId == providerSubscriptionId, ct);

    public Task<HistoricoCobranca?> ObterCobrancaPorChargeIdAsync(string providerChargeId, CancellationToken ct = default) =>
        db.HistoricoCobrancas.SingleOrDefaultAsync(h => h.ProviderChargeId == providerChargeId, ct);

    public void AdicionarCobranca(HistoricoCobranca cobranca) => db.HistoricoCobrancas.Add(cobranca);
}
