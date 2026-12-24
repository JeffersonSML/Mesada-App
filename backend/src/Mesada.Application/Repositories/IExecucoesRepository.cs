using Mesada.Domain.Entities;

namespace Mesada.Application.Repositories;

/// <summary>Tenant-scoped (AppDbContext / mesada_app / RLS).</summary>
public interface IExecucoesRepository
{
    Task<Execucao?> ObterPorIdAsync(Guid id, CancellationToken ct = default);

    Task<Execucao?> ObterPorChaveIdempotenciaAsync(Guid chave, CancellationToken ct = default);

    Task<IReadOnlyList<Execucao>> ListarPendentesAprovacaoAsync(CancellationToken ct = default);

    /// <summary>
    /// Histórico de execuções em qualquer estado (Pendente, Aprovado, Rejeitado,
    /// NaoAplicavel), da mais recente para a mais antiga. Traz Tarefa (com
    /// Categoria) e filho já carregados. Alimenta o feed de atividade e os
    /// gráficos de tarefas.
    /// </summary>
    Task<IReadOnlyList<Execucao>> ListarHistoricoAsync(
        Guid? usuarioComumId, DateOnly? de, DateOnly? ate, int limite, CancellationToken ct = default);

    /// <summary>
    /// Execuções ainda não consolidadas em nenhum ciclo (ciclo_mesada_id
    /// IS NULL) de um filho, dentro de um período — só as já resolvidas
    /// (Aprovado ou NaoAplicavel; Pendente/Rejeitado nunca entram no
    /// fechamento). Traz Tarefa/TarefaUsuario já carregados.
    /// </summary>
    Task<IReadOnlyList<Execucao>> ListarNaoConsolidadasAsync(
        Guid usuarioComumId, DateOnly dataInicio, DateOnly dataFim, CancellationToken ct = default);

    void Adicionar(Execucao execucao);
}
