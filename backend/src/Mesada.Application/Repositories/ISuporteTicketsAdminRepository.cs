using Mesada.Domain.Entities;

namespace Mesada.Application.Repositories;

/// <summary>Admin-scoped (mesada_admin, BYPASSRLS): o Administrador atua em tickets de qualquer família.</summary>
public interface ISuporteTicketsAdminRepository
{
    Task<SuporteTicket?> ObterPorIdAsync(Guid id, CancellationToken ct = default);
}
