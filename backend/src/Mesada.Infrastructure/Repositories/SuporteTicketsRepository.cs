using Mesada.Application.Repositories;
using Mesada.Domain.Entities;
using Mesada.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Mesada.Infrastructure.Repositories;

/// <summary>Backed por AppDbContext (mesada_app) — RLS restringe os tickets à própria família.</summary>
public sealed class SuporteTicketsRepository(AppDbContext db) : ISuporteTicketsRepository
{
    public async Task<IReadOnlyList<SuporteTicket>> ListarAsync(CancellationToken ct = default) =>
        await db.SuporteTickets.OrderByDescending(t => t.CreatedAt).ToListAsync(ct);

    public void Adicionar(SuporteTicket ticket) => db.SuporteTickets.Add(ticket);
}

/// <summary>Backed por AdminDbContext (mesada_admin, BYPASSRLS) — o Administrador atua em tickets de qualquer família.</summary>
public sealed class AdminSuporteTicketsRepository(AdminDbContext db) : ISuporteTicketsAdminRepository
{
    public Task<SuporteTicket?> ObterPorIdAsync(Guid id, CancellationToken ct = default) =>
        db.SuporteTickets.SingleOrDefaultAsync(t => t.Id == id, ct);
}
