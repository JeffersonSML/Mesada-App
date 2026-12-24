using Mesada.Application.Abstractions;
using Mesada.Application.Exceptions;
using Microsoft.Extensions.Logging;

namespace Mesada.Infrastructure.Notifications;

/// <summary>Envia em paralelo com limite de 8 s e nunca propaga falha do provedor. O log não leva o token nem o texto.</summary>
public sealed class PushDispatcher(IPushNotificationSender sender, ILogger<PushDispatcher> log) : IPushDispatcher
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(8);

    public async Task<IReadOnlyList<string>> TentarEnviarAsync(
        IReadOnlyCollection<string> tokens, string titulo, string corpo, IDictionary<string, string>? dados = null, CancellationToken ct = default)
    {
        if (tokens.Count == 0) return [];
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(Limite);

        var resultados = await Task.WhenAll(tokens.Distinct().Select(async token =>
        {
            try
            {
                await sender.EnviarAsync(token, titulo, corpo, dados, limite.Token);
                return (Token: token, Morto: false);
            }
            catch (PushTokenInvalidoException)
            {
                return (Token: token, Morto: true);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Falha ao enviar push \"{Titulo}\" a um dispositivo.", titulo);
                return (Token: token, Morto: false);
            }
        }));
        return resultados.Where(r => r.Morto).Select(r => r.Token).ToList();
    }
}

/// <summary>Usado quando `Fcm:CaminhoServiceAccount` não está configurado (dev, testes, produção antes do Firebase): registra e descarta.</summary>
public sealed class LogOnlyPushNotificationSender(ILogger<LogOnlyPushNotificationSender> log) : IPushNotificationSender
{
    public Task EnviarAsync(string tokenDispositivo, string titulo, string corpo, IDictionary<string, string>? dados = null, CancellationToken ct = default)
    {
        log.LogWarning("Push NÃO enviado (Fcm:CaminhoServiceAccount não configurado): \"{Titulo}\".", titulo);
        return Task.CompletedTask;
    }
}
