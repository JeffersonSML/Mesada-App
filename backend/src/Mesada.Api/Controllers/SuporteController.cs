using Mesada.Api.Contracts;
using Mesada.Application.Auth;
using Mesada.Application.Exceptions;
using Mesada.Application.Suporte;
using Mesada.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mesada.Api.Controllers;

/// <summary>O Master abre tickets de suporte e acompanha os da própria família; a fila do Administrador fica em /api/admin/suporte.</summary>
[ApiController]
[Route("api/suporte/tickets")]
[Authorize(Roles = MesadaPapeis.Master)]
public sealed class SuporteController(AbrirTicketSuporteUseCase abrir, ListarMeusTicketsSuporteUseCase listar) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TicketResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar(CancellationToken ct) => Ok((await listar.ExecutarAsync(ct)).Select(ParaResposta));

    [HttpPost]
    [ProducesResponseType<TicketResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Abrir([FromBody] AbrirTicketRequest request, CancellationToken ct)
    {
        try
        {
            var ticket = await abrir.ExecutarAsync(request.Assunto, request.Descricao, request.Prioridade, ct);
            return CreatedAtAction(nameof(Listar), null, ParaResposta(ticket));
        }
        catch (ValidacaoException ex)
        {
            return BadRequest(new ProblemDetails { Title = ex.Message, Status = StatusCodes.Status400BadRequest });
        }
    }

    private static TicketResponse ParaResposta(SuporteTicket t) =>
        new(t.Id, t.Assunto, t.Descricao, t.Status, t.Prioridade, t.CreatedAt, t.ResolvidoEm);
}
