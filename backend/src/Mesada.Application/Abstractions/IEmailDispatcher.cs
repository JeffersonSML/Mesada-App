namespace Mesada.Application.Abstractions;

/// <summary>
/// Envio de e-mail "que não pode derrubar o fluxo": cadastro, aprovação e fechamento de ciclo seguem
/// mesmo que o provedor esteja fora do ar. Implementação registra a falha e devolve false, nunca lança
/// (exceto cancelamento). Para e-mails cujo envio É o resultado esperado, usar IEmailSender direto.
/// </summary>
public interface IEmailDispatcher
{
    Task<bool> TentarEnviarAsync(string destinatarioEmail, string assunto, string corpoHtml, CancellationToken ct = default);
}
