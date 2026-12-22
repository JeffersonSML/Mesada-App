namespace Mesada.Application.Exceptions;

/// <summary>O provedor disse que o token não existe mais (app desinstalado, token renovado). Quem chama apaga o registro.</summary>
public sealed class PushTokenInvalidoException(string mensagem, Exception? innerException = null)
    : Exception(mensagem, innerException);
