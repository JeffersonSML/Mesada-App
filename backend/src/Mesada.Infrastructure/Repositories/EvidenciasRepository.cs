using Mesada.Application.Repositories;
using Mesada.Domain.Entities;
using Mesada.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Mesada.Infrastructure.Repositories;

/// <summary>Backed por AppDbContext (mesada_app) — RLS restringe as evidências à própria família.</summary>
public sealed class EvidenciasRepository(AppDbContext db) : IEvidenciasRepository
{
    public async Task<IReadOnlyList<Evidencia>> ListarPorExecucaoAsync(Guid execucaoId, CancellationToken ct = default) =>
        await db.Evidencias.Where(e => e.ExecucaoId == execucaoId).OrderBy(e => e.CreatedAt).ToListAsync(ct);

    public void Adicionar(Evidencia evidencia) => db.Evidencias.Add(evidencia);
}
