using Mesada.Api.Contracts;
using Mesada.Application.Abstractions;
using Mesada.Application.Auth;
using Mesada.Application.Ciclos;
using Mesada.Application.Execucoes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mesada.Api.Controllers;

/// <summary>
/// Saldo, ciclos fechados e histórico do PRÓPRIO filho autenticado (telas "Meu saldo" e "Histórico" do app mobile).
/// O id do filho vem sempre do JWT — não há parâmetro de id, então um filho nunca consulta outro.
/// </summary>
[ApiController]
[Route("api/meu")]
[Authorize(Roles = MesadaPapeis.Comum)]
public sealed class MeuPainelController(
    ObterCicloAtualUseCase obterAtual,
    ListarHistoricoCiclosUseCase listarCiclos,
    ListarHistoricoExecucoesUseCase listarHistorico,
    ITenantContextAccessor tenant) : ControllerBase
{
    private Guid MeuId => tenant.UsuarioComumId ?? throw new InvalidOperationException("Requisição sem Comum autenticado.");

    /// <summary>Prévia do ciclo em andamento: quanto já acumulou desde o último fechamento.</summary>
    [HttpGet("saldo")]
    [ProducesResponseType<CicloAtualResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Saldo(CancellationToken ct)
    {
        var p = await obterAtual.ExecutarAsync(MeuId, ct);
        return Ok(new CicloAtualResponse(
            p.DataInicio, p.DataFim, p.MesadaBase, p.SomaBonus, p.SomaMultas,
            p.SaldoDevedorAnterior, p.ValorFinalPrevisto, p.SaldoDevedorPrevisto));
    }

    [HttpGet("ciclos")]
    [ProducesResponseType<IReadOnlyList<CicloResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Ciclos(CancellationToken ct)
    {
        var ciclos = await listarCiclos.ExecutarAsync(MeuId, ct);
        return Ok(ciclos.Select(c => new CicloResponse(
            c.Id, c.UsuarioComumId, c.DataInicio, c.DataFim, c.MesadaBase, c.SomaBonus, c.SomaMultas,
            c.SaldoDevedorAnterior, c.ValorFinal, c.SaldoDevedorResultante)));
    }

    /// <summary>Minhas execuções em qualquer situação, da mais recente para a mais antiga (padrão 50, máximo 200).</summary>
    [HttpGet("historico")]
    [ProducesResponseType<IReadOnlyList<ExecucaoHistoricoResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Historico([FromQuery] int? limite, CancellationToken ct)
    {
        var execucoes = await listarHistorico.ExecutarAsync(MeuId, null, null, limite, ct);
        return Ok(execucoes.Select(e => new ExecucaoHistoricoResponse(
            e.Id, e.TarefaUsuarioId, e.TarefaUsuario!.UsuarioComumId, e.TarefaUsuario.TarefaId,
            e.TarefaUsuario.Tarefa!.CategoriaId, e.DataExecucao, e.Status, e.PercentualConclusao, e.StatusAprovacao,
            e.ValorCalculado, e.PontosCalculado, e.TarefaUsuario.Tarefa.Nome, e.TarefaUsuario.Tarefa.Categoria?.Nome,
            e.TarefaUsuario.UsuarioComum?.Nome)));
    }
}
