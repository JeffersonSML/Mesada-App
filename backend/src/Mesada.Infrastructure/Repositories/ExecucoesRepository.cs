using Mesada.Application.Repositories;
using Mesada.Domain.Entities;
using Mesada.Domain.Enums;
using Mesada.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Mesada.Infrastructure.Repositories;

/// <summary>Backed por AppDbContext (mesada_app) — RLS restringe as linhas à própria família, sem filtro em C#.</summary>
public sealed class ExecucoesRepository(AppDbContext db) : IExecucoesRepository
{
    public Task<Execucao?> ObterPorChaveIdempotenciaAsync(Guid chave, CancellationToken ct = default) =>
        db.Execucoes.Include(e => e.TarefaUsuario).ThenInclude(tu => tu!.Tarefa).Include(e => e.Evidencias)
            .SingleOrDefaultAsync(e => e.ChaveIdempotencia == chave, ct);

    public Task<Execucao?> ObterPorIdAsync(Guid id, CancellationToken ct = default) =>
        db.Execucoes
            .Include(e => e.TarefaUsuario)
            .ThenInclude(tu => tu!.Tarefa)
            .Include(e => e.TarefaUsuario)
            .ThenInclude(tu => tu!.UsuarioComum)
            .Include(e => e.Evidencias)
            .SingleOrDefaultAsync(e => e.Id == id, ct);

    public async Task<IReadOnlyList<Execucao>> ListarPendentesAprovacaoAsync(CancellationToken ct = default) =>
        await db.Execucoes
            .Include(e => e.TarefaUsuario)
            .ThenInclude(tu => tu!.Tarefa)
            .Include(e => e.TarefaUsuario)
            .ThenInclude(tu => tu!.UsuarioComum)
            .Include(e => e.Evidencias)
            .Where(e => e.StatusAprovacao == StatusAprovacao.Pendente)
            .OrderBy(e => e.DataExecucao)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Execucao>> ListarHistoricoAsync(
        Guid? usuarioComumId, DateOnly? de, DateOnly? ate, int limite, CancellationToken ct = default)
    {
        var consulta = db.Execucoes
            .Include(e => e.TarefaUsuario).ThenInclude(tu => tu!.Tarefa).ThenInclude(t => t!.Categoria)
            .Include(e => e.TarefaUsuario).ThenInclude(tu => tu!.UsuarioComum)
            .AsQueryable();

        if (usuarioComumId is { } uid)
            consulta = consulta.Where(e => e.TarefaUsuario!.UsuarioComumId == uid);
        if (de is { } d)
            consulta = consulta.Where(e => e.DataExecucao >= d.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        if (ate is { } a)
            consulta = consulta.Where(e => e.DataExecucao < a.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

        return await consulta
            .OrderByDescending(e => e.DataExecucao)
            .ThenByDescending(e => e.Id)
            .Take(limite)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Execucao>> ListarNaoConsolidadasAsync(
        Guid usuarioComumId, DateOnly dataInicio, DateOnly dataFim, CancellationToken ct = default)
    {
        var inicio = dataInicio.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var fimExclusivo = dataFim.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        return await db.Execucoes
            .Include(e => e.TarefaUsuario)
            .ThenInclude(tu => tu!.Tarefa)
            .Where(e => e.CicloMesadaId == null
                && e.TarefaUsuario!.UsuarioComumId == usuarioComumId
                && e.DataExecucao >= inicio && e.DataExecucao < fimExclusivo
                && (e.StatusAprovacao == StatusAprovacao.Aprovado || e.StatusAprovacao == StatusAprovacao.NaoAplicavel))
            .ToListAsync(ct);
    }

    public void Adicionar(Execucao execucao) => db.Execucoes.Add(execucao);
}
