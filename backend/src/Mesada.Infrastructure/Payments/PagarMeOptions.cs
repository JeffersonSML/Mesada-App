namespace Mesada.Infrastructure.Payments;

public sealed class PagarMeOptions
{
    public const string SecaoConfiguracao = "PagarMe";

    /// <summary>Chave secreta (sk_test_... em sandbox, sk_... em produção) — nunca versionada, só via variável de ambiente/cofre.</summary>
    public string SecretKey { get; set; } = default!;

    /// <summary>
    /// Usuário/senha do Basic Auth que o Pagar.me envia nos webhooks (configurados juntos com a URL no painel
    /// deles). Sem os dois, o endpoint de webhook recusa tudo (503): nunca aceita chamada não autenticada.
    /// </summary>
    public string? WebhookUser { get; set; }

    public string? WebhookPassword { get; set; }
}
