using Mesada.Api.Contracts;
using Mesada.Application.Auth;
using Mesada.Application.Exceptions;
using Mesada.Application.Notificacoes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mesada.Api.Controllers;

/// <summary>
/// Destinatários extras (e-mail/telefone) que recebem as notificações da
/// família, além do cadastro principal do Master/Comum — tela de
/// configuração do Master (docs/especificacao.md#notificações). Não
/// confundir com credenciais dos provedores (Resend/FCM), que são segredo
/// de infraestrutura configurado via ambiente, nunca por endpoint.
/// </summary>
[ApiController]
[Route("api/notificacoes/destinatarios")]
[Authorize(Roles = MesadaPapeis.Master)]
public sealed class NotificacoesController(
    ListarDestinatariosNotificacaoUseCase listar,
    AdicionarDestinatarioNotificacaoUseCase adicionar,
    AtualizarDestinatarioNotificacaoUseCase atualizar,
    RemoverDestinatarioNotificacaoUseCase remover,
    ListarConfigEmailUseCase listarConfigEmail,
    AtualizarConfigEmailUseCase atualizarConfigEmail,
    ListarConfigPushUseCase listarConfigPush,
    AtualizarConfigPushUseCase atualizarConfigPush) : ControllerBase
{
    /// <summary>Quais avisos por e-mail a família recebe (ligado por padrão).</summary>
    [HttpGet("/api/notificacoes/email")]
    [ProducesResponseType<IReadOnlyList<ConfigEmailEventoResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListarConfigEmail(CancellationToken ct) =>
        Ok((await listarConfigEmail.ExecutarAsync(ct)).Select(c => new ConfigEmailEventoResponse(c.Evento, c.Ativo)));

    [HttpPut("/api/notificacoes/email/{evento}")]
    [ProducesResponseType<ConfigEmailEventoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AtualizarConfigEmail(Mesada.Domain.Enums.EventoNotificacao evento, [FromBody] AtualizarConfigEmailRequest request, CancellationToken ct)
    {
        try
        {
            var c = await atualizarConfigEmail.ExecutarAsync(evento, request.Ativo, ct);
            return Ok(new ConfigEmailEventoResponse(c.Evento, c.Ativo));
        }
        catch (ValidacaoException ex)
        {
            return BadRequest(new ProblemDetails { Title = ex.Message, Status = StatusCodes.Status400BadRequest });
        }
    }

    /// <summary>Quais avisos por push a família recebe (ligado por padrão).</summary>
    [HttpGet("/api/notificacoes/push")]
    [ProducesResponseType<IReadOnlyList<ConfigPushEventoResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListarConfigPush(CancellationToken ct) =>
        Ok((await listarConfigPush.ExecutarAsync(ct)).Select(c => new ConfigPushEventoResponse(c.Evento, c.Ativo)));

    [HttpPut("/api/notificacoes/push/{evento}")]
    [ProducesResponseType<ConfigPushEventoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AtualizarConfigPush(Mesada.Domain.Enums.EventoNotificacao evento, [FromBody] AtualizarConfigPushRequest request, CancellationToken ct)
    {
        try
        {
            var c = await atualizarConfigPush.ExecutarAsync(evento, request.Ativo, ct);
            return Ok(new ConfigPushEventoResponse(c.Evento, c.Ativo));
        }
        catch (ValidacaoException ex)
        {
            return BadRequest(new ProblemDetails { Title = ex.Message, Status = StatusCodes.Status400BadRequest });
        }
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<DestinatarioNotificacaoResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar(CancellationToken ct)
    {
        var destinatarios = await listar.ExecutarAsync(ct);
        var resposta = destinatarios.Select(d => new DestinatarioNotificacaoResponse(d.Id, d.Tipo, d.Valor, d.Ativo));
        return Ok(resposta);
    }

    [HttpPost]
    [ProducesResponseType<DestinatarioNotificacaoResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Adicionar([FromBody] AdicionarDestinatarioNotificacaoRequest request, CancellationToken ct)
    {
        try
        {
            var destinatario = await adicionar.ExecutarAsync(request.Tipo, request.Valor, ct);
            var resposta = new DestinatarioNotificacaoResponse(destinatario.Id, destinatario.Tipo, destinatario.Valor, destinatario.Ativo);
            return CreatedAtAction(nameof(Listar), null, resposta);
        }
        catch (ValidacaoException ex)
        {
            return BadRequest(new ProblemDetails { Title = ex.Message, Status = StatusCodes.Status400BadRequest });
        }
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<DestinatarioNotificacaoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Atualizar(Guid id, [FromBody] AtualizarDestinatarioNotificacaoRequest request, CancellationToken ct)
    {
        try
        {
            var destinatario = await atualizar.ExecutarAsync(id, request.Ativo, ct);
            return Ok(new DestinatarioNotificacaoResponse(destinatario.Id, destinatario.Tipo, destinatario.Valor, destinatario.Ativo));
        }
        catch (RecursoNaoEncontradoException ex)
        {
            return NotFound(new ProblemDetails { Title = ex.Message, Status = StatusCodes.Status404NotFound });
        }
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remover(Guid id, CancellationToken ct)
    {
        try
        {
            await remover.ExecutarAsync(id, ct);
            return NoContent();
        }
        catch (RecursoNaoEncontradoException ex)
        {
            return NotFound(new ProblemDetails { Title = ex.Message, Status = StatusCodes.Status404NotFound });
        }
    }
}
