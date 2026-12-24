using Mesada.Application.Administracao;
using Mesada.Domain.Enums;

namespace Mesada.Application.Repositories;

/// <summary>Consultas de leitura do painel do Administrador — cruzam todas as famílias (AdminDbContext / mesada_admin, BYPASSRLS).</summary>
public interface IPainelAdminQuery
{
    Task<MetricasAdmin> ObterMetricasAsync(DateTimeOffset agora, CancellationToken ct = default);

    Task<IReadOnlyList<FamiliaAdminItem>> ListarFamiliasAsync(string? busca, StatusFamilia? status, CancellationToken ct = default);

    Task<FamiliaAdminDetalhe?> ObterFamiliaAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<PlanoAdminItem>> ListarPlanosAsync(CancellationToken ct = default);

    Task<IReadOnlyList<AssinaturaAdminItem>> ListarAssinaturasAsync(StatusAssinatura? status, CancellationToken ct = default);

    Task<IReadOnlyList<TicketAdminItem>> ListarTicketsAsync(StatusTicket? status, CancellationToken ct = default);

    Task<TicketAdminItem?> ObterTicketAsync(Guid id, CancellationToken ct = default);
}
