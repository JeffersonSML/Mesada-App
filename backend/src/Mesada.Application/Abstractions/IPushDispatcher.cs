namespace Mesada.Application.Abstractions;

/// <summary>
/// Envia um push a vários aparelhos, em paralelo e com limite de tempo; nunca propaga falha do provedor.
/// Devolve os tokens que o provedor declarou inexistentes, para o chamador apagá-los.
/// </summary>
public interface IPushDispatcher
{
    Task<IReadOnlyList<string>> TentarEnviarAsync(
        IReadOnlyCollection<string> tokens, string titulo, string corpo, IDictionary<string, string>? dados = null, CancellationToken ct = default);
}
