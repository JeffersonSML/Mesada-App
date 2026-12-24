using Mesada.Domain.Entities;

namespace Mesada.Application.Repositories;

/// <summary>Tenant-scoped (AppDbContext / mesada_app / RLS): o Master só enxerga os tickets da própria família.</summary>
public interface ISuporteTicketsRepository
{
    Task<IReadOnlyList<SuporteTicket>> ListarAsync(CancellationToken ct = default);

    void Adicionar(SuporteTicket ticket);
}
