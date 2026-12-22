namespace Mesada.Application.Exceptions;

/// <summary>O gateway não aprovou o pagamento (cartão recusado, token inválido...). A mensagem é segura para mostrar ao usuário.</summary>
public sealed class PagamentoRecusadoException(string mensagem, Exception? innerException = null)
    : Exception(mensagem, innerException);
