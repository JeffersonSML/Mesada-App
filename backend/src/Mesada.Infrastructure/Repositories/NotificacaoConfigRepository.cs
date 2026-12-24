using Mesada.Application.Repositories;
using Mesada.Domain.Entities;
using Mesada.Domain.Enums;
using Mesada.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Mesada.Infrastructure.Repositories;

/// <summary>Backed por AppDbContext (mesada_app) — RLS restringe à própria família.</summary>
public sealed class NotificacaoConfigRepository(AppDbContext db) : INotificacaoConfigRepository
{
    public async Task<IReadOnlyList<NotificacaoConfig>> ListarAsync(CancellationToken ct = default) =>
        await db.NotificacoesConfig.ToListAsync(ct);

    public Task<NotificacaoConfig?> ObterAsync(EventoNotificacao evento, CanalNotificacao canal, CancellationToken ct = default) =>
        db.NotificacoesConfig.SingleOrDefaultAsync(c => c.Evento == evento && c.Canal == canal, ct);

    public void Adicionar(NotificacaoConfig config) => db.NotificacoesConfig.Add(config);
}
