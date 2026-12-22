namespace Mesada.Application.Abstractions;

/// <summary>
/// Avisos por e-mail e push aos Masters e ao Comum envolvido (e aos e-mails extras cadastrados), respeitando o
/// liga/desliga por evento e canal. Best-effort: nunca lança por falha de envio. Chamado depois de salvar a mudança que gerou o aviso.
/// </summary>
public interface INotificadorFamilia
{
    Task AprovacaoNecessariaAsync(string nomeFilho, string nomeTarefa, CancellationToken ct = default);

    Task MesadaFechadaAsync(Guid usuarioComumId, string nomeFilho, DateOnly inicio, DateOnly fim, decimal valorFinal, decimal saldoDevedor, CancellationToken ct = default);

    /// <summary>Push ao filho quando o Master decide sobre uma execução pendente.</summary>
    Task ExecucaoDecididaAsync(Guid usuarioComumId, Guid execucaoId, string nomeTarefa, bool aprovada, CancellationToken ct = default);
}
