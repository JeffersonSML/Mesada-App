using Mesada.Application.Abstractions;
using Mesada.Application.Exceptions;
using Mesada.Application.Repositories;
using Mesada.Domain.Enums;

namespace Mesada.Application.Administracao;

public sealed class ObterMetricasAdminUseCase(IPainelAdminQuery query, IClock clock)
{
    public Task<MetricasAdmin> ExecutarAsync(CancellationToken ct = default) => query.ObterMetricasAsync(clock.UtcNow, ct);
}

public sealed class ListarFamiliasAdminUseCase(IPainelAdminQuery query)
{
    public Task<IReadOnlyList<FamiliaAdminItem>> ExecutarAsync(string? busca, StatusFamilia? status, CancellationToken ct = default) =>
        query.ListarFamiliasAsync(string.IsNullOrWhiteSpace(busca) ? null : busca.Trim(), status, ct);
}

public sealed class ObterFamiliaAdminUseCase(IPainelAdminQuery query)
{
    public async Task<FamiliaAdminDetalhe> ExecutarAsync(Guid id, CancellationToken ct = default) =>
        await query.ObterFamiliaAsync(id, ct) ?? throw new RecursoNaoEncontradoException("Família não encontrada.");
}

/// <summary>Suspende ou reativa uma família. Suspensa = Master e Comum não entram nem usam a API até a reativação.</summary>
public sealed class AlterarStatusFamiliaUseCase(IFamiliaRepository familias, IUnitOfWork unitOfWork, IFamiliaAtivaChecker checker)
{
    public async Task ExecutarAsync(Guid id, bool suspender, CancellationToken ct = default)
    {
        var familia = await familias.ObterPorIdAsync(id, ct) ?? throw new RecursoNaoEncontradoException("Família não encontrada.");
        if (familia.Status == StatusFamilia.Excluida)
            throw new ValidacaoException("Esta família foi excluída e não pode mudar de situação.");

        var novo = suspender ? StatusFamilia.Suspensa : StatusFamilia.Ativa;
        if (familia.Status == novo)
            throw new ValidacaoException(suspender ? "A família já está suspensa." : "A família já está ativa.");

        familia.Status = novo;
        await unitOfWork.SaveChangesAsync(ct);
        checker.Invalidar(id);
    }
}

public sealed class ListarPlanosAdminUseCase(IPainelAdminQuery query)
{
    public Task<IReadOnlyList<PlanoAdminItem>> ExecutarAsync(CancellationToken ct = default) => query.ListarPlanosAsync(ct);
}

public sealed class ListarAssinaturasAdminUseCase(IPainelAdminQuery query)
{
    public Task<IReadOnlyList<AssinaturaAdminItem>> ExecutarAsync(StatusAssinatura? status, CancellationToken ct = default) =>
        query.ListarAssinaturasAsync(status, ct);
}

public sealed class ListarTicketsAdminUseCase(IPainelAdminQuery query)
{
    public Task<IReadOnlyList<TicketAdminItem>> ExecutarAsync(StatusTicket? status, CancellationToken ct = default) =>
        query.ListarTicketsAsync(status, ct);
}

public sealed class AtualizarStatusTicketAdminUseCase(
    ISuporteTicketsAdminRepository tickets, IPainelAdminQuery query, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<TicketAdminItem> ExecutarAsync(Guid id, StatusTicket novoStatus, CancellationToken ct = default)
    {
        var ticket = await tickets.ObterPorIdAsync(id, ct) ?? throw new RecursoNaoEncontradoException("Ticket não encontrado.");
        ticket.Status = novoStatus;
        ticket.ResolvidoEm = novoStatus is StatusTicket.Resolvido or StatusTicket.Fechado ? ticket.ResolvidoEm ?? clock.UtcNow : null;
        await unitOfWork.SaveChangesAsync(ct);
        return (await query.ObterTicketAsync(id, ct))!;
    }
}
