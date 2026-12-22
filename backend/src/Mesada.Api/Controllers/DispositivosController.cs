using Mesada.Api.Contracts;
using Mesada.Application.Auth;
using Mesada.Application.Exceptions;
using Mesada.Application.Notificacoes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mesada.Api.Controllers;

/// <summary>
/// Registro do token FCM do aparelho pelo app (Master ou Comum). O app chama `POST` depois do login e sempre que o
/// FCM renovar o token, e `POST remover` no logout. A identidade vem do JWT — o corpo só traz o token do aparelho.
/// </summary>
[ApiController]
[Route("api/dispositivos")]
[Authorize(Roles = $"{MesadaPapeis.Master},{MesadaPapeis.Comum}")]
public sealed class DispositivosController(
    RegistrarDispositivoPushUseCase registrar,
    RemoverDispositivoPushUseCase remover) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Registrar([FromBody] RegistrarDispositivoRequest request, CancellationToken ct)
    {
        try
        {
            await registrar.ExecutarAsync(request.Token, request.Plataforma, ct);
            return NoContent();
        }
        catch (ValidacaoException ex)
        {
            return BadRequest(new ProblemDetails { Title = ex.Message, Status = StatusCodes.Status400BadRequest });
        }
    }

    [HttpPost("remover")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Remover([FromBody] RemoverDispositivoRequest request, CancellationToken ct)
    {
        await remover.ExecutarAsync(request.Token, ct);
        return NoContent();
    }
}
