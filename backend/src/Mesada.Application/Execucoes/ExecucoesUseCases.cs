using Mesada.Application.Abstractions;
using Mesada.Application.Exceptions;
using Mesada.Application.Repositories;
using Mesada.Domain.Calculo;
using Mesada.Domain.Entities;
using Mesada.Domain.Enums;

namespace Mesada.Application.Execucoes;

/// <summary>
/// Marca a conclusão de uma tarefa aderente (docs/especificacao.md
/// #fluxo-de-aprovação-de-tarefas) — ação do próprio filho (Comum) no app
/// mobile. O valor/pontos é calculado imediatamente (via MotorCalculoMesada,
/// usando *_override quando presente), mesmo que a tarefa exija aprovação:
/// serve de prévia para o Master, mas só entra no fechamento do ciclo
/// depois de aprovado (FecharCicloUseCase ignora execuções Pendente/Rejeitado).
/// </summary>
/// <summary>`Criada` é falso quando a mesma chave de idempotência já tinha gerado esta execução (reenvio do app).</summary>
public sealed record ResultadoMarcacao(Execucao Execucao, bool Criada);

public sealed class MarcarExecucaoUseCase(
    IAderenciasRepository aderencias,
    IExecucoesRepository execucoes,
    IFilhosRepository filhos,
    ITenantContextAccessor tenantContext,
    ITenantUnitOfWork unitOfWork,
    IClock clock,
    INotificadorFamilia notificador)
{
    /// <summary>Quanto tempo atrás o app offline pode ter marcado a tarefa e ainda ser aceito com a hora do aparelho.</summary>
    public static readonly TimeSpan JanelaOffline = TimeSpan.FromDays(7);

    public async Task<ResultadoMarcacao> ExecutarAsync(
        Guid tarefaUsuarioId, StatusExecucao status, decimal percentualConclusao,
        Guid? chaveIdempotencia = null, DateTimeOffset? marcadaEm = null, CancellationToken ct = default)
    {
        if (percentualConclusao is < 0 or > 100)
            throw new ValidacaoException("Percentual de conclusão deve estar entre 0 e 100.");
        if (status == StatusExecucao.Pendente)
            throw new ValidacaoException("Status 'pendente' é o estado inicial, não pode ser marcado explicitamente.");

        var usuarioComumId = tenantContext.UsuarioComumId
            ?? throw new InvalidOperationException("Requisição sem usuário Comum autenticado.");

        if (chaveIdempotencia is { } chave && await execucoes.ObterPorChaveIdempotenciaAsync(chave, ct) is { } ja)
        {
            // RLS já limita à família; ainda assim a chave só vale para o mesmo filho e a mesma aderência.
            if (ja.TarefaUsuarioId != tarefaUsuarioId || ja.TarefaUsuario?.UsuarioComumId != usuarioComumId)
                throw new ValidacaoException("Chave de idempotência já usada em outra marcação.");
            return new ResultadoMarcacao(ja, false);
        }

        var aderencia = await aderencias.ObterPorIdComTarefaAsync(tarefaUsuarioId, ct)
            ?? throw new RecursoNaoEncontradoException("Aderência não encontrada.");

        if (aderencia.UsuarioComumId != usuarioComumId)
            throw new ValidacaoException("Esta aderência não pertence ao usuário autenticado.");
        if (!aderencia.Ativo)
            throw new ValidacaoException("Esta aderência está inativa.");

        var tarefa = aderencia.Tarefa!;

        if (status == StatusExecucao.Parcial && (percentualConclusao == 100 || !tarefa.PermiteParcial))
            throw new ValidacaoException("Esta tarefa não permite conclusão parcial.");
        if (status == StatusExecucao.Feito && percentualConclusao != 100)
            throw new ValidacaoException("Status 'feito' exige percentual de conclusão igual a 100.");

        var filho = await filhos.ObterPorIdAsync(usuarioComumId, ct)
            ?? throw new InvalidOperationException("Usuário Comum autenticado não existe mais.");

        var (valorCalculado, pontosCalculado) = CalcularValores(tarefa, aderencia, filho, status, percentualConclusao);

        var execucao = new Execucao
        {
            Id = Guid.NewGuid(),
            FamiliaId = aderencia.FamiliaId,
            TarefaUsuarioId = tarefaUsuarioId,
            DataExecucao = HoraDaMarcacao(marcadaEm, clock.UtcNow),
            ChaveIdempotencia = chaveIdempotencia,
            Status = status,
            PercentualConclusao = percentualConclusao,
            StatusAprovacao = tarefa.RequerAprovacao ? StatusAprovacao.Pendente : StatusAprovacao.NaoAplicavel,
            ValorCalculado = valorCalculado,
            PontosCalculado = pontosCalculado,
        };

        execucoes.Adicionar(execucao);
        await unitOfWork.SaveChangesAsync(ct);

        if (execucao.StatusAprovacao == StatusAprovacao.Pendente)
            await notificador.AprovacaoNecessariaAsync(filho.Nome, tarefa.Nome, ct);
        return new ResultadoMarcacao(execucao, true);
    }

    /// <summary>A hora do aparelho vale (marcação feita offline), mas nunca no futuro nem além da janela: relógio errado não reescreve o ciclo.</summary>
    internal static DateTimeOffset HoraDaMarcacao(DateTimeOffset? informada, DateTimeOffset agora)
    {
        if (informada is not { } h) return agora;
        if (h > agora) return agora;
        return h < agora - JanelaOffline ? agora - JanelaOffline : h;
    }

    private static (decimal? Valor, decimal? Pontos) CalcularValores(
        Tarefa tarefa, TarefaUsuario aderencia, UsuarioComum filho, StatusExecucao status, decimal percentual)
    {
        // Espelha a regra de agregação de MotorCalculoMesada.CalcularResumoCiclo:
        // só tarefas Bônus cumpridas geram valor extra aqui; Obrigatória
        // cumprida não soma nada (só evita multa, apurada no fechamento do
        // ciclo); Não feito também não gera valor nesta execução.
        if (status == StatusExecucao.NaoFeito || tarefa.Natureza != NaturezaTarefa.Bonus)
            return (0m, 0m);

        var valorEfetivo = aderencia.ValorOverride ?? tarefa.Valor;
        var pontosEfetivo = aderencia.PontosOverride ?? tarefa.Pontos;

        var valor = MotorCalculoMesada.CalcularValorTarefa(tarefa.ModoCalculo, valorEfetivo, pontosEfetivo, filho.ValorPonto, percentual);
        return tarefa.ModoCalculo == ModoCalculo.Pontos ? (0m, valor) : (valor, 0m);
    }
}

public sealed class AprovarExecucaoUseCase(
    IExecucoesRepository execucoes,
    ITenantContextAccessor tenantContext,
    ITenantUnitOfWork unitOfWork,
    IClock clock,
    INotificadorFamilia notificador)
{
    public async Task<Execucao> ExecutarAsync(Guid id, CancellationToken ct = default)
    {
        var execucao = await execucoes.ObterPorIdAsync(id, ct)
            ?? throw new RecursoNaoEncontradoException("Execução não encontrada.");

        if (execucao.StatusAprovacao != StatusAprovacao.Pendente)
            throw new ValidacaoException("Só é possível aprovar uma execução pendente.");

        execucao.StatusAprovacao = StatusAprovacao.Aprovado;
        execucao.AprovadoPor = tenantContext.UsuarioMasterId
            ?? throw new InvalidOperationException("Requisição sem usuário Master autenticado.");
        execucao.AprovadoEm = clock.UtcNow;

        await unitOfWork.SaveChangesAsync(ct);
        if (execucao.TarefaUsuario is { } tu)
            await notificador.ExecucaoDecididaAsync(tu.UsuarioComumId, execucao.Id, tu.Tarefa?.Nome ?? "Tarefa", true, ct);
        return execucao;
    }
}

public sealed class RejeitarExecucaoUseCase(
    IExecucoesRepository execucoes,
    ITenantContextAccessor tenantContext,
    ITenantUnitOfWork unitOfWork,
    IClock clock,
    INotificadorFamilia notificador)
{
    public async Task<Execucao> ExecutarAsync(Guid id, CancellationToken ct = default)
    {
        var execucao = await execucoes.ObterPorIdAsync(id, ct)
            ?? throw new RecursoNaoEncontradoException("Execução não encontrada.");

        if (execucao.StatusAprovacao != StatusAprovacao.Pendente)
            throw new ValidacaoException("Só é possível rejeitar uma execução pendente.");

        execucao.StatusAprovacao = StatusAprovacao.Rejeitado;
        execucao.AprovadoPor = tenantContext.UsuarioMasterId
            ?? throw new InvalidOperationException("Requisição sem usuário Master autenticado.");
        execucao.AprovadoEm = clock.UtcNow;

        await unitOfWork.SaveChangesAsync(ct);
        if (execucao.TarefaUsuario is { } tu)
            await notificador.ExecucaoDecididaAsync(tu.UsuarioComumId, execucao.Id, tu.Tarefa?.Nome ?? "Tarefa", false, ct);
        return execucao;
    }
}

public sealed class ListarExecucoesPendentesUseCase(IExecucoesRepository execucoes)
{
    public Task<IReadOnlyList<Execucao>> ExecutarAsync(CancellationToken ct = default) =>
        execucoes.ListarPendentesAprovacaoAsync(ct);
}

/// <summary>
/// Histórico de execuções do tenant (todas as situações), com filtros opcionais
/// por filho e período. `limite` é sempre limitado a [1, LimiteMaximo] para
/// que um cliente não consiga pedir a tabela inteira de uma vez.
/// </summary>
public sealed class ListarHistoricoExecucoesUseCase(IExecucoesRepository execucoes, IFilhosRepository filhos)
{
    public const int LimitePadrao = 50;
    public const int LimiteMaximo = 200;

    public async Task<IReadOnlyList<Execucao>> ExecutarAsync(
        Guid? usuarioComumId, DateOnly? de, DateOnly? ate, int? limite, CancellationToken ct = default)
    {
        if (de is not null && ate is not null && ate < de)
            throw new ValidacaoException("A data final deve ser igual ou posterior à inicial.");
        if (usuarioComumId is { } uid && await filhos.ObterPorIdAsync(uid, ct) is null)
            throw new RecursoNaoEncontradoException("Filho não encontrado.");

        var tamanho = Math.Clamp(limite ?? LimitePadrao, 1, LimiteMaximo);
        return await execucoes.ListarHistoricoAsync(usuarioComumId, de, ate, tamanho, ct);
    }
}

/// <summary>Tarefas às quais o filho autenticado está aderente — usado pelo app mobile do Comum.</summary>
public sealed class ListarMinhasTarefasUseCase(
    IAderenciasRepository aderencias,
    ITenantContextAccessor tenantContext)
{
    public Task<IReadOnlyList<TarefaUsuario>> ExecutarAsync(CancellationToken ct = default)
    {
        var usuarioComumId = tenantContext.UsuarioComumId
            ?? throw new InvalidOperationException("Requisição sem usuário Comum autenticado.");

        return aderencias.ListarAtivasComTarefaPorUsuarioComumAsync(usuarioComumId, ct);
    }
}
