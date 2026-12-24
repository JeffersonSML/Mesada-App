using Mesada.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Mesada.Infrastructure.Notifications;

/// <summary>Envia com limite de 8 s e nunca propaga falha do provedor. O log leva só o domínio do destinatário e o assunto.</summary>
public sealed class EmailDispatcher(IEmailSender sender, ILogger<EmailDispatcher> log) : IEmailDispatcher
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(8);

    public async Task<bool> TentarEnviarAsync(string destinatarioEmail, string assunto, string corpoHtml, CancellationToken ct = default)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(Limite);
        try
        {
            await sender.EnviarAsync(destinatarioEmail, assunto, corpoHtml, limite.Token);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Falha ao enviar e-mail \"{Assunto}\" para o domínio {Dominio}.", assunto, Dominio(destinatarioEmail));
            return false;
        }
    }

    internal static string Dominio(string email) => email[(email.LastIndexOf('@') + 1)..];
}

/// <summary>Usado quando `Email:ResendApiKey` não está configurada (dev, testes, produção antes da chave): registra e descarta.</summary>
public sealed class LogOnlyEmailSender(ILogger<LogOnlyEmailSender> log) : IEmailSender
{
    public Task EnviarAsync(string destinatarioEmail, string assunto, string corpoHtml, CancellationToken ct = default)
    {
        // Nunca registra o corpo: ele pode conter link de redefinição de senha.
        log.LogWarning("E-mail NÃO enviado (Email:ResendApiKey não configurada): \"{Assunto}\" para o domínio {Dominio}.",
            assunto, EmailDispatcher.Dominio(destinatarioEmail));
        return Task.CompletedTask;
    }
}
