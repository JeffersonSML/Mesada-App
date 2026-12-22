using Mesada.Domain.Entities;

namespace Mesada.Application.Repositories;

/// <summary>Tenant-scoped (RLS): leitura para enviar e limpeza de tokens mortos, só da própria família.</summary>
public interface IDispositivosPushRepository
{
    Task<IReadOnlyList<DispositivoPush>> ListarAsync(CancellationToken ct = default);

    Task RemoverPorTokensAsync(IReadOnlyCollection<string> tokens, CancellationToken ct = default);
}

/// <summary>
/// Admin-backed (BYPASSRLS): o token é único no sistema, então registrar um aparelho que já pertencia a outra
/// família/usuário precisa enxergar e tomar o registro antigo. A identidade vem sempre do JWT, nunca do corpo.
/// </summary>
public interface IRegistroDispositivosPushRepository
{
    Task RegistrarAsync(Guid familiaId, string papel, Guid usuarioId, string token, string plataforma, int maximoPorUsuario, CancellationToken ct = default);

    Task RemoverAsync(string papel, Guid usuarioId, string token, CancellationToken ct = default);
}
