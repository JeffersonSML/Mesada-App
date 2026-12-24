using Mesada.Application.Repositories;
using Mesada.Domain.Entities;
using Mesada.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Mesada.Infrastructure.Repositories;

public sealed class DispositivosPushRepository(AppDbContext db) : IDispositivosPushRepository
{
    public async Task<IReadOnlyList<DispositivoPush>> ListarAsync(CancellationToken ct = default) =>
        await db.DispositivosPush.AsNoTracking().ToListAsync(ct);

    public async Task RemoverPorTokensAsync(IReadOnlyCollection<string> tokens, CancellationToken ct = default)
    {
        var mortos = await db.DispositivosPush.Where(d => tokens.Contains(d.Token)).ToListAsync(ct);
        db.DispositivosPush.RemoveRange(mortos);
    }
}

public sealed class AdminRegistroDispositivosPushRepository(AdminDbContext db) : IRegistroDispositivosPushRepository
{
    public async Task RegistrarAsync(Guid familiaId, string papel, Guid usuarioId, string token, string plataforma, int maximoPorUsuario, CancellationToken ct = default)
    {
        var existente = await db.DispositivosPush.SingleOrDefaultAsync(d => d.Token == token, ct);
        if (existente is null)
        {
            db.DispositivosPush.Add(new DispositivoPush
            {
                Id = Guid.NewGuid(), FamiliaId = familiaId, Papel = papel, UsuarioId = usuarioId, Token = token, Plataforma = plataforma,
            });
        }
        else
        {
            // Mesmo aparelho, outra pessoa (ou outra família): o aparelho passa a ser dela.
            existente.FamiliaId = familiaId;
            existente.Papel = papel;
            existente.UsuarioId = usuarioId;
            existente.Plataforma = plataforma;
            existente.UpdatedAt = DateTimeOffset.UtcNow;
        }
        await db.SaveChangesAsync(ct);

        // Teto por usuário: quem reinstala muito não acumula tokens mortos; fica com os mais recentes.
        var excedentes = await db.DispositivosPush.Where(d => d.UsuarioId == usuarioId && d.Papel == papel)
            .OrderByDescending(d => d.UpdatedAt).ThenByDescending(d => d.CreatedAt).Skip(maximoPorUsuario).ToListAsync(ct);
        if (excedentes.Count > 0)
        {
            db.DispositivosPush.RemoveRange(excedentes);
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task RemoverAsync(string papel, Guid usuarioId, string token, CancellationToken ct = default) =>
        await db.DispositivosPush.Where(d => d.Token == token && d.Papel == papel && d.UsuarioId == usuarioId).ExecuteDeleteAsync(ct);
}
