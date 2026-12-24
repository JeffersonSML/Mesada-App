using Mesada.Application.Abstractions;
using Mesada.Application.Exceptions;
using Mesada.Application.Repositories;
using Mesada.Domain.Entities;
using Mesada.Domain.Enums;

namespace Mesada.Application.Notificacoes;

public sealed record ConfigEventoEmail(EventoNotificacao Evento, bool Ativo);

/// <summary>Eventos que hoje geram e-mail para os Masters. Os demais (Comum, push) entram com o FCM.</summary>
public static class EventosPorEmail
{
    public static readonly IReadOnlyList<EventoNotificacao> Todos = [EventoNotificacao.AprovacaoNecessaria, EventoNotificacao.MesadaFechada];
}

public sealed class ListarConfigEmailUseCase(INotificacaoConfigRepository config)
{
    public async Task<IReadOnlyList<ConfigEventoEmail>> ExecutarAsync(CancellationToken ct = default)
    {
        var linhas = await config.ListarAsync(ct);
        return EventosPorEmail.Todos
            .Select(e => new ConfigEventoEmail(e, linhas.FirstOrDefault(l => l.Evento == e && l.Canal == CanalNotificacao.Email)?.Ativo ?? true))
            .ToList();
    }
}

public sealed class AtualizarConfigEmailUseCase(
    INotificacaoConfigRepository config, ITenantContextAccessor tenantContext, ITenantUnitOfWork unitOfWork)
{
    public async Task<ConfigEventoEmail> ExecutarAsync(EventoNotificacao evento, bool ativo, CancellationToken ct = default)
    {
        if (!EventosPorEmail.Todos.Contains(evento))
            throw new ValidacaoException("Este evento ainda não envia e-mail.");

        var linha = await config.ObterAsync(evento, CanalNotificacao.Email, ct);
        if (linha is null)
        {
            config.Adicionar(new NotificacaoConfig
            {
                Id = Guid.NewGuid(),
                FamiliaId = tenantContext.FamiliaId ?? throw new InvalidOperationException("Requisição sem contexto de família."),
                Evento = evento,
                Canal = CanalNotificacao.Email,
                Ativo = ativo,
            });
        }
        else
        {
            linha.Ativo = ativo;
        }
        await unitOfWork.SaveChangesAsync(ct);
        return new ConfigEventoEmail(evento, ativo);
    }
}

public sealed record ConfigEventoPush(EventoNotificacao Evento, bool Ativo);

/// <summary>Eventos que hoje geram push. Tarefa pendente e avulsa expirando dependem de agendador e ficam de fora.</summary>
public static class EventosPorPush
{
    public static readonly IReadOnlyList<EventoNotificacao> Todos =
        [EventoNotificacao.AprovacaoNecessaria, EventoNotificacao.TarefaAprovada, EventoNotificacao.TarefaRejeitada, EventoNotificacao.MesadaFechada];
}

public sealed class ListarConfigPushUseCase(INotificacaoConfigRepository config)
{
    public async Task<IReadOnlyList<ConfigEventoPush>> ExecutarAsync(CancellationToken ct = default)
    {
        var linhas = await config.ListarAsync(ct);
        return EventosPorPush.Todos
            .Select(e => new ConfigEventoPush(e, linhas.FirstOrDefault(l => l.Evento == e && l.Canal == CanalNotificacao.Push)?.Ativo ?? true))
            .ToList();
    }
}

public sealed class AtualizarConfigPushUseCase(
    INotificacaoConfigRepository config, ITenantContextAccessor tenantContext, ITenantUnitOfWork unitOfWork)
{
    public async Task<ConfigEventoPush> ExecutarAsync(EventoNotificacao evento, bool ativo, CancellationToken ct = default)
    {
        if (!EventosPorPush.Todos.Contains(evento))
            throw new ValidacaoException("Este evento ainda não envia push.");

        var linha = await config.ObterAsync(evento, CanalNotificacao.Push, ct);
        if (linha is null)
        {
            config.Adicionar(new NotificacaoConfig
            {
                Id = Guid.NewGuid(),
                FamiliaId = tenantContext.FamiliaId ?? throw new InvalidOperationException("Requisição sem contexto de família."),
                Evento = evento,
                Canal = CanalNotificacao.Push,
                Ativo = ativo,
            });
        }
        else
        {
            linha.Ativo = ativo;
        }
        await unitOfWork.SaveChangesAsync(ct);
        return new ConfigEventoPush(evento, ativo);
    }
}
