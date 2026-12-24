namespace Mesada.Application.Abstractions;

/// <summary>
/// Diz se uma família está com acesso liberado (status Ativa). Consultado a cada requisição
/// autenticada de Master/Comum, então a implementação mantém cache curto; `Invalidar` deve ser
/// chamado ao suspender/reativar para a mudança valer de imediato.
/// </summary>
public interface IFamiliaAtivaChecker
{
    Task<bool> EstaAtivaAsync(Guid familiaId, CancellationToken ct = default);

    void Invalidar(Guid familiaId);
}
