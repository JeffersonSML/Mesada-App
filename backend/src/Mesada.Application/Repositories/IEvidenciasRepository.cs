using Mesada.Domain.Entities;

namespace Mesada.Application.Repositories;

public interface IEvidenciasRepository
{
    Task<IReadOnlyList<Evidencia>> ListarPorExecucaoAsync(Guid execucaoId, CancellationToken ct = default);

    void Adicionar(Evidencia evidencia);
}
