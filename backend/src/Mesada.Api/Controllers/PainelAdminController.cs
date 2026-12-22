using Mesada.Api.Contracts;
using Mesada.Api.Security;
using Mesada.Application.Administracao;
using Mesada.Application.Auth;
using Mesada.Application.Exceptions;
using Mesada.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mesada.Api.Controllers;

/// <summary>
/// Telas de gestão do painel do Administrador: métricas, famílias, assinaturas e suporte. Cada área exige a
/// permissão correspondente no grupo do administrador (Owner tem todas). Leituras cruzam todas as famílias.
/// </summary>
[ApiController]
[Route("api/admin")]
[Authorize(Roles = MesadaPapeis.Administrador)]
public sealed class PainelAdminController(
    ObterMetricasAdminUseCase metricas,
    ListarFamiliasAdminUseCase listarFamilias,
    ObterFamiliaAdminUseCase obterFamilia,
    AlterarStatusFamiliaUseCase alterarStatusFamilia,
    ListarPlanosAdminUseCase listarPlanos,
    ListarAssinaturasAdminUseCase listarAssinaturas,
    ListarTicketsAdminUseCase listarTickets,
    AtualizarStatusTicketAdminUseCase atualizarTicket) : ControllerBase
{
    [HttpGet("metricas")]
    [ExigirPermissaoAdmin(PermissoesAdmin.Metricas)]
    [ProducesResponseType<MetricasAdmin>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Metricas(CancellationToken ct) => Ok(await metricas.ExecutarAsync(ct));

    [HttpGet("familias")]
    [ExigirPermissaoAdmin(PermissoesAdmin.Familias)]
    [ProducesResponseType<IReadOnlyList<FamiliaAdminItem>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Familias([FromQuery] string? busca, [FromQuery] StatusFamilia? status, CancellationToken ct) =>
        Ok(await listarFamilias.ExecutarAsync(busca, status, ct));

    [HttpGet("familias/{id:guid}")]
    [ExigirPermissaoAdmin(PermissoesAdmin.Familias)]
    [ProducesResponseType<FamiliaAdminDetalhe>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Familia(Guid id, CancellationToken ct) =>
        Executar(async () => Ok(await obterFamilia.ExecutarAsync(id, ct)));

    [HttpPost("familias/{id:guid}/suspender")]
    [ExigirPermissaoAdmin(PermissoesAdmin.Familias)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Suspender(Guid id, CancellationToken ct) =>
        Executar(async () => { await alterarStatusFamilia.ExecutarAsync(id, suspender: true, ct); return NoContent(); });

    [HttpPost("familias/{id:guid}/reativar")]
    [ExigirPermissaoAdmin(PermissoesAdmin.Familias)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Reativar(Guid id, CancellationToken ct) =>
        Executar(async () => { await alterarStatusFamilia.ExecutarAsync(id, suspender: false, ct); return NoContent(); });

    [HttpGet("planos")]
    [ExigirPermissaoAdmin(PermissoesAdmin.Assinaturas)]
    [ProducesResponseType<IReadOnlyList<PlanoAdminItem>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Planos(CancellationToken ct) => Ok(await listarPlanos.ExecutarAsync(ct));

    [HttpGet("assinaturas")]
    [ExigirPermissaoAdmin(PermissoesAdmin.Assinaturas)]
    [ProducesResponseType<IReadOnlyList<AssinaturaAdminItem>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Assinaturas([FromQuery] StatusAssinatura? status, CancellationToken ct) =>
        Ok(await listarAssinaturas.ExecutarAsync(status, ct));

    [HttpGet("suporte/tickets")]
    [ExigirPermissaoAdmin(PermissoesAdmin.Suporte)]
    [ProducesResponseType<IReadOnlyList<TicketAdminItem>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Tickets([FromQuery] StatusTicket? status, CancellationToken ct) =>
        Ok(await listarTickets.ExecutarAsync(status, ct));

    [HttpPut("suporte/tickets/{id:guid}/status")]
    [ExigirPermissaoAdmin(PermissoesAdmin.Suporte)]
    [ProducesResponseType<TicketAdminItem>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> AtualizarTicket(Guid id, [FromBody] AtualizarStatusTicketRequest request, CancellationToken ct) =>
        Executar(async () => Ok(await atualizarTicket.ExecutarAsync(id, request.Status, ct)));

    private async Task<IActionResult> Executar(Func<Task<IActionResult>> acao)
    {
        try
        {
            return await acao();
        }
        catch (ValidacaoException ex)
        {
            return BadRequest(new ProblemDetails { Title = ex.Message, Status = StatusCodes.Status400BadRequest });
        }
        catch (RecursoNaoEncontradoException ex)
        {
            return NotFound(new ProblemDetails { Title = ex.Message, Status = StatusCodes.Status404NotFound });
        }
    }
}
