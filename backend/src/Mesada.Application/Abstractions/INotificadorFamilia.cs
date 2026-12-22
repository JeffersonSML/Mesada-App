namespace Mesada.Application.Abstractions;

/// <summary>
/// Avisos por e-mail aos Masters da família (e aos e-mails extras cadastrados), respeitando o liga/desliga
/// por evento. Best-effort: nunca lança por falha de envio. Chamado depois de salvar a mudança que gerou o aviso.
/// </summary>
public interface INotificadorFamilia
{
    Task AprovacaoNecessariaAsync(string nomeFilho, string nomeTarefa, CancellationToken ct = default);

    Task MesadaFechadaAsync(string nomeFilho, DateOnly inicio, DateOnly fim, decimal valorFinal, decimal saldoDevedor, CancellationToken ct = default);
}
