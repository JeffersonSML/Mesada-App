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
    IAppUrlProvider urls,
    ILogger<NotificadorFamilia> log) : INotificadorFamilia
{
    public async Task AprovacaoNecessariaAsync(string nomeFilho, string nomeTarefa, CancellationToken ct = default)
    {
        await Tentar(EventoNotificacao.AprovacaoNecessaria, async () =>
        {
            // Um aviso por "fila": se já havia outra execução aguardando, o Master já foi avisado.
            if ((await execucoes.ListarPendentesAprovacaoAsync(ct)).Count > 1) return null;
            return EmailTemplates.AprovacaoNecessaria(nomeFilho, nomeTarefa, urls.UrlBaseWeb);
        }, ct);
    }

    public Task MesadaFechadaAsync(string nomeFilho, DateOnly inicio, DateOnly fim, decimal valorFinal, decimal saldoDevedor, CancellationToken ct = default) =>
        Tentar(EventoNotificacao.MesadaFechada,
            () => Task.FromResult<(string, string)?>(EmailTemplates.MesadaFechada(nomeFilho, inicio, fim, valorFinal, saldoDevedor, urls.UrlBaseWeb)), ct);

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
