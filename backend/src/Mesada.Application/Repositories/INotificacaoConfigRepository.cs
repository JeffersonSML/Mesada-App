using Mesada.Domain.Entities;
using Mesada.Domain.Enums;

namespace Mesada.Application.Repositories;

/// <summary>Tenant-scoped (RLS). Ausência de linha = padrão do evento (ligado).</summary>
public interface INotificacaoConfigRepository
{
    Task<IReadOnlyList<NotificacaoConfig>> ListarAsync(CancellationToken ct = default);

    Task<NotificacaoConfig?> ObterAsync(EventoNotificacao evento, CanalNotificacao canal, CancellationToken ct = default);

    void Adicionar(NotificacaoConfig config);
}
