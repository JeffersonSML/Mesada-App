using Mesada.Application.Abstractions;
using Mesada.Application.Notificacoes;
using Mesada.Application.Repositories;
using Mesada.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Mesada.Infrastructure.Notifications;

/// <summary>
/// Destinatários = Masters ativos da família + e-mails extras ativos (sem repetir). Tudo lido pelo
/// contexto tenant (RLS), então só alcança a família da requisição. Qualquer falha é registrada e engolida.
/// </summary>
public sealed class NotificadorFamilia(
    IMastersRepository masters,
    IDestinatariosNotificacaoRepository extras,
    INotificacaoConfigRepository config,
    IExecucoesRepository execucoes,
    IEmailDispatcher email,
    IPushDispatcher push,
    IDispositivosPushRepository dispositivos,
    ITenantUnitOfWork unitOfWork,
    IAppUrlProvider urls,
    ILogger<NotificadorFamilia> log) : INotificadorFamilia
{
    public async Task AprovacaoNecessariaAsync(string nomeFilho, string nomeTarefa, CancellationToken ct = default)
    {
        // Um aviso por "fila": se já havia outra execução aguardando, o Master já foi avisado (vale para os dois canais).
        var primeiraDaFila = true;
        try { primeiraDaFila = (await execucoes.ListarPendentesAprovacaoAsync(ct)).Count <= 1; }
        catch (Exception ex) when (ex is not OperationCanceledException) { log.LogWarning(ex, "Falha ao consultar a fila de aprovação."); }
        if (!primeiraDaFila) return;

        await Tentar(EventoNotificacao.AprovacaoNecessaria,
            () => Task.FromResult<(string, string)?>(EmailTemplates.AprovacaoNecessaria(nomeFilho, nomeTarefa, urls.UrlBaseWeb)), ct);
        var (titulo, corpo) = PushTemplates.AprovacaoNecessaria(nomeFilho, nomeTarefa);
        await TentarPush(EventoNotificacao.AprovacaoNecessaria, titulo, corpo, new() { ["evento"] = "aprovacao_necessaria" }, paraMasters: true, filho: null, ct);
    }

    public async Task ExecucaoDecididaAsync(Guid usuarioComumId, Guid execucaoId, string nomeTarefa, bool aprovada, CancellationToken ct = default)
    {
        var (titulo, corpo) = aprovada ? PushTemplates.TarefaAprovada(nomeTarefa) : PushTemplates.TarefaRejeitada(nomeTarefa);
        await TentarPush(aprovada ? EventoNotificacao.TarefaAprovada : EventoNotificacao.TarefaRejeitada, titulo, corpo,
            new() { ["evento"] = aprovada ? "tarefa_aprovada" : "tarefa_rejeitada", ["execucaoId"] = execucaoId.ToString() },
            paraMasters: false, filho: usuarioComumId, ct);
    }

    public async Task MesadaFechadaAsync(Guid usuarioComumId, string nomeFilho, DateOnly inicio, DateOnly fim, decimal valorFinal, decimal saldoDevedor, CancellationToken ct = default)
    {
        await Tentar(EventoNotificacao.MesadaFechada,
            () => Task.FromResult<(string, string)?>(EmailTemplates.MesadaFechada(nomeFilho, inicio, fim, valorFinal, saldoDevedor, urls.UrlBaseWeb)), ct);
        var dados = new Dictionary<string, string> { ["evento"] = "mesada_fechada" };
        var (tm, cm) = PushTemplates.MesadaFechadaParaMaster(nomeFilho);
        await TentarPush(EventoNotificacao.MesadaFechada, tm, cm, dados, paraMasters: true, filho: null, ct);
        var (tf, cf) = PushTemplates.MesadaFechadaParaFilho();
        await TentarPush(EventoNotificacao.MesadaFechada, tf, cf, dados, paraMasters: false, filho: usuarioComumId, ct);
    }

    /// <summary>Push aos aparelhos dos Masters ativos (`paraMasters`) ou do filho indicado. Token morto é apagado.</summary>
    private async Task TentarPush(EventoNotificacao evento, string titulo, string corpo, Dictionary<string, string> dados, bool paraMasters, Guid? filho, CancellationToken ct)
    {
        try
        {
            var linha = await config.ObterAsync(evento, CanalNotificacao.Push, ct);
            if (linha is { Ativo: false }) return;

            var todos = await dispositivos.ListarAsync(ct);
            IEnumerable<Mesada.Domain.Entities.DispositivoPush> alvo;
            if (paraMasters)
            {
                var ativos = (await masters.ListarAsync(ct)).Where(x => x.Status == "ativo").Select(x => x.Id).ToHashSet();
                alvo = todos.Where(d => d.Papel == "master" && ativos.Contains(d.UsuarioId));
            }
            else
            {
                alvo = todos.Where(d => d.Papel == "comum" && d.UsuarioId == filho);
            }

            var tokens = alvo.Select(d => d.Token).Distinct().ToList();
            if (tokens.Count == 0) return;

            var mortos = await push.TentarEnviarAsync(tokens, titulo, corpo, dados, ct);
            if (mortos.Count > 0)
            {
                await dispositivos.RemoverPorTokensAsync(mortos, ct);
                await unitOfWork.SaveChangesAsync(ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Falha ao preparar o push do evento {Evento}.", evento);
        }
    }

    private async Task Tentar(EventoNotificacao evento, Func<Task<(string Assunto, string Html)?>> montar, CancellationToken ct)
    {
        try
        {
            var linha = await config.ObterAsync(evento, CanalNotificacao.Email, ct);
            if (linha is { Ativo: false }) return;

            var mensagem = await montar();
            if (mensagem is not { } m) return;

            var destinatarios = (await masters.ListarAsync(ct)).Where(x => x.Status == "ativo").Select(x => x.Email)
                .Concat((await extras.ListarAsync(ct)).Where(x => x.Ativo && x.Tipo == TipoDestinatarioNotificacao.Email).Select(x => x.Valor))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            await Task.WhenAll(destinatarios.Select(d => email.TentarEnviarAsync(d, m.Assunto, m.Html, ct)));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Falha ao preparar o aviso por e-mail do evento {Evento}.", evento);
        }
    }
}
