using Mesada.Application.Abstractions;
using Mesada.Domain.Enums;
using Mesada.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace Mesada.Infrastructure.Security;

/// <summary>
/// Cache curto (30 s) do status da família, para o filtro de token não ir ao banco em toda requisição.
/// Singleton: cria um escopo próprio para ler com AdminDbContext (a leitura é de uma única coluna e
/// precisa funcionar antes de haver contexto de tenant). Família inexistente conta como inativa.
/// </summary>
public sealed class FamiliaAtivaChecker(IMemoryCache cache, IServiceScopeFactory scopes) : IFamiliaAtivaChecker
{
    private static readonly TimeSpan Validade = TimeSpan.FromSeconds(30);

    public async Task<bool> EstaAtivaAsync(Guid familiaId, CancellationToken ct = default)
    {
        if (cache.TryGetValue(Chave(familiaId), out bool ativa)) return ativa;

        await using var escopo = scopes.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AdminDbContext>();
        ativa = await db.Familias.AnyAsync(f => f.Id == familiaId && f.Status == StatusFamilia.Ativa, ct);
        cache.Set(Chave(familiaId), ativa, Validade);
        return ativa;
    }

    public void Invalidar(Guid familiaId) => cache.Remove(Chave(familiaId));

    private static string Chave(Guid familiaId) => $"familia-ativa:{familiaId}";
}
