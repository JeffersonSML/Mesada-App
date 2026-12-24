using Mesada.Api.Contracts;
using Mesada.Application.Assinaturas;
using Mesada.Application.Auth;
using Mesada.Application.Exceptions;
using Mesada.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mesada.Api.Controllers;

/// <summary>Plano e cobrança da própria família. Ver e contratar/cancelar: qualquer Master vê; só o financeiro altera.</summary>
[ApiController]
[Route("api/assinatura")]
[Authorize(Roles = MesadaPapeis.Master)]
public sealed class AssinaturaController(
    ObterMinhaAssinaturaUseCase obter,
    ContratarPlanoUseCase contratar,
    CancelarAssinaturaUseCase cancelar) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<MinhaAssinaturaResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Obter(CancellationToken ct) => Ok(ParaResposta(await obter.ExecutarAsync(ct)));

    [HttpPost("contratar")]
    [ProducesResponseType<MinhaAssinaturaResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status402PaymentRequired)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Contratar([FromBody] ContratarPlanoRequest request, CancellationToken ct) =>
        Executar(async () => Ok(ParaResposta(await contratar.ExecutarAsync(request.PlanoCodigo, request.CardToken, obter, ct))));

    [HttpPost("cancelar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status402PaymentRequired)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Cancelar(CancellationToken ct) =>
        Executar(async () => { await cancelar.ExecutarAsync(ct); return NoContent(); });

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
        catch (PermissaoNegadaException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails { Title = ex.Message, Status = StatusCodes.Status403Forbidden });
        }
        catch (PagamentoRecusadoException ex)
        {
            return StatusCode(StatusCodes.Status402PaymentRequired, new ProblemDetails { Title = ex.Message, Status = StatusCodes.Status402PaymentRequired });
        }
    }

    private static PlanoResponse Plano(Plano p) =>
        new(p.Codigo, p.Nome, p.PrecoMensal, p.LimiteFilhos, p.LimiteMastersAdicionais, p.PermiteCategoriasCustomizadas, p.PermiteIntegracoesExternas);

    private static MinhaAssinaturaResponse ParaResposta(MinhaAssinatura m) => new(
        Plano(m.Plano), m.Status, m.AguardandoConfirmacao, m.DataInicio, m.ProximaCobranca,
        m.Cobrancas.Select(c => new CobrancaResponse(c.Id, c.Valor, c.Status, c.DataCobranca)).ToList(),
        m.PlanosDisponiveis.Select(Plano).ToList(), m.PodeAlterar);
}
