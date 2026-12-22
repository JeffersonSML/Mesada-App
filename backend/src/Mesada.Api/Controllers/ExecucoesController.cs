using Mesada.Api.Contracts;
using Mesada.Application.Auth;
using Mesada.Application.Exceptions;
using Mesada.Application.Execucoes;
using Mesada.Domain.Entities;
using Mesada.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mesada.Api.Controllers;

/// <summary>Fluxo de conclusão e aprovação de tarefas (docs/especificacao.md#fluxo-de-aprovação-de-tarefas).</summary>
[ApiController]
[Route("api/execucoes")]
[Authorize]
public sealed class ExecucoesController(
    MarcarExecucaoUseCase marcar,
    AprovarExecucaoUseCase aprovar,
    RejeitarExecucaoUseCase rejeitar,
    ListarExecucoesPendentesUseCase listarPendentes,
    ListarHistoricoExecucoesUseCase listarHistorico,
    EnviarEvidenciaUseCase enviarEvidencia,
    ListarEvidenciasDaExecucaoUseCase listarEvidencias) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = MesadaPapeis.Comum)]
    [ProducesResponseType<ExecucaoResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ExecucaoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Marcar([FromBody] MarcarExecucaoRequest request, CancellationToken ct)
    {
        try
        {
            var r = await marcar.ExecutarAsync(
                request.TarefaUsuarioId, request.Status, request.PercentualConclusao, request.ChaveIdempotencia, request.MarcadaEm, ct);
            return r.Criada
                ? CreatedAtAction(nameof(ListarPendentes), null, ParaResposta(r.Execucao))
                : Ok(ParaResposta(r.Execucao));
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

    [HttpPost("{id:guid}/aprovar")]
    [Authorize(Roles = MesadaPapeis.Master)]
    [ProducesResponseType<ExecucaoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Aprovar(Guid id, CancellationToken ct)
    {
        try
        {
            var execucao = await aprovar.ExecutarAsync(id, ct);
            return Ok(ParaResposta(execucao));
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

    [HttpPost("{id:guid}/rejeitar")]
    [Authorize(Roles = MesadaPapeis.Master)]
    [ProducesResponseType<ExecucaoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Rejeitar(Guid id, CancellationToken ct)
    {
        try
        {
            var execucao = await rejeitar.ExecutarAsync(id, ct);
            return Ok(ParaResposta(execucao));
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

    [HttpGet("pendentes")]
    [Authorize(Roles = MesadaPapeis.Master)]
    [ProducesResponseType<IReadOnlyList<ExecucaoResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListarPendentes(CancellationToken ct)
    {
        var execucoes = await listarPendentes.ExecutarAsync(ct);
        return Ok(execucoes.Select(ParaResposta));
    }

    /// <summary>Histórico/feed de atividade: execuções em qualquer situação, da mais recente para a mais antiga.</summary>
    [HttpGet("historico")]
    [Authorize(Roles = MesadaPapeis.Master)]
    [ProducesResponseType<IReadOnlyList<ExecucaoHistoricoResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Historico(
        [FromQuery] Guid? usuarioComumId, [FromQuery] DateOnly? de, [FromQuery] DateOnly? ate, [FromQuery] int? limite, CancellationToken ct)
    {
        try
        {
            var execucoes = await listarHistorico.ExecutarAsync(usuarioComumId, de, ate, limite, ct);
            return Ok(execucoes.Select(e => new ExecucaoHistoricoResponse(
                e.Id, e.TarefaUsuarioId, e.TarefaUsuario!.UsuarioComumId, e.TarefaUsuario.TarefaId,
                e.TarefaUsuario.Tarefa!.CategoriaId, e.DataExecucao, e.Status, e.PercentualConclusao, e.StatusAprovacao,
                e.ValorCalculado, e.PontosCalculado, e.TarefaUsuario.Tarefa.Nome, e.TarefaUsuario.Tarefa.Categoria?.Nome,
                e.TarefaUsuario.UsuarioComum?.Nome)));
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

    /// <summary>O filho anexa uma foto (multipart, campo `arquivo`; JPEG/PNG/WebP até 5 MB, no máximo 3 por execução).</summary>
    [HttpPost("{id:guid}/evidencias")]
    [Authorize(Roles = MesadaPapeis.Comum)]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<EvidenciaResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> EnviarEvidencia(Guid id, IFormFile? arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0)
            return BadRequest(new ProblemDetails { Title = "Envie a foto no campo 'arquivo'.", Status = StatusCodes.Status400BadRequest });
        try
        {
            await using var fluxo = arquivo.OpenReadStream();
            var evidencia = await enviarEvidencia.ExecutarAsync(id, fluxo, ct);
            var url = (await listarEvidencias.ExecutarAsync(id, ct)).First(x => x.Evidencia.Id == evidencia.Id).Url.ToString();
            return CreatedAtAction(nameof(ListarEvidencias), new { id }, new EvidenciaResponse(evidencia.Id, evidencia.Tipo, url, evidencia.CreatedAt));
        }
        catch (ValidacaoException ex)
        {
            return BadRequest(new ProblemDetails { Title = ex.Message, Status = StatusCodes.Status400BadRequest });
        }
        catch (RecursoNaoEncontradoException ex)
        {
            return NotFound(new ProblemDetails { Title = ex.Message, Status = StatusCodes.Status404NotFound });
        }
        catch (EvidenceStorageException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ProblemDetails { Title = "Não foi possível guardar a foto agora. Tente de novo em instantes.", Status = StatusCodes.Status503ServiceUnavailable });
        }
    }

    [HttpGet("{id:guid}/evidencias")]
    [Authorize(Roles = MesadaPapeis.Master)]
    [ProducesResponseType<IReadOnlyList<EvidenciaResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListarEvidencias(Guid id, CancellationToken ct)
    {
        try
        {
            var lista = await listarEvidencias.ExecutarAsync(id, ct);
            return Ok(lista.Select(x => new EvidenciaResponse(x.Evidencia.Id, x.Evidencia.Tipo, x.Url.ToString(), x.Evidencia.CreatedAt)));
        }
        catch (RecursoNaoEncontradoException ex)
        {
            return NotFound(new ProblemDetails { Title = ex.Message, Status = StatusCodes.Status404NotFound });
        }
        catch (EvidenceStorageException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ProblemDetails { Title = "Não foi possível carregar as fotos agora.", Status = StatusCodes.Status503ServiceUnavailable });
        }
    }

    private static ExecucaoResponse ParaResposta(Execucao e) => new(
        e.Id, e.TarefaUsuarioId, e.DataExecucao, e.Status, e.PercentualConclusao, e.StatusAprovacao, e.ValorCalculado, e.PontosCalculado,
        e.TarefaUsuario?.Tarefa?.Nome, e.TarefaUsuario?.UsuarioComum?.Nome,
        e.TarefaUsuario?.Tarefa?.TipoEvidencia, e.Evidencias.Count);
}
