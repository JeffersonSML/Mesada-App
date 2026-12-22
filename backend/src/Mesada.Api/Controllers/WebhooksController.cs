using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Mesada.Application.Assinaturas;
using Microsoft.AspNetCore.Authorization;
using Mesada.Infrastructure.Payments;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Mesada.Api.Controllers;

/// <summary>
/// Entrada dos webhooks do Pagar.me. Anônima para o JWT, mas autenticada por Basic Auth (usuário/senha que
/// configuramos junto com a URL no painel deles). Sem credenciais configuradas, recusa tudo (503).
/// </summary>
[ApiController]
[Route("api/webhooks")]
[AllowAnonymous]
public sealed class WebhooksController(
    IOptions<PagarMeOptions> options,
    ProcessarWebhookPagarMeUseCase processar,
    ILogger<WebhooksController> log) : ControllerBase
{
    [HttpPost("pagarme")]
    [RequestSizeLimit(256 * 1024)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> PagarMe(CancellationToken ct)
    {
        var cfg = options.Value;
        if (string.IsNullOrEmpty(cfg.WebhookUser) || string.IsNullOrEmpty(cfg.WebhookPassword))
            return StatusCode(StatusCodes.Status503ServiceUnavailable);

        if (!CredenciaisConferem(Request.Headers.Authorization.ToString(), cfg.WebhookUser, cfg.WebhookPassword))
        {
            Response.Headers.WWWAuthenticate = "Basic realm=\"webhooks\"";
            return Unauthorized();
        }

        JsonDocument corpo;
        try
        {
            corpo = await JsonDocument.ParseAsync(Request.Body, cancellationToken: ct);
        }
        catch (JsonException)
        {
            return BadRequest(); // corpo ilegível não melhora com reenvio, mas também não é caso de 5xx
        }

        using (corpo)
        {
            var resultado = await processar.ExecutarAsync(corpo.RootElement, ct);
            var tipo = corpo.RootElement.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : "?";
            log.LogInformation("Webhook Pagar.me {Tipo}: {Resultado}.", tipo, resultado);
        }
        return Ok();
    }

    private static bool CredenciaisConferem(string cabecalho, string usuario, string senha)
    {
        const string prefixo = "Basic ";
        if (!cabecalho.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase)) return false;
        string recebido;
        try { recebido = Encoding.UTF8.GetString(Convert.FromBase64String(cabecalho[prefixo.Length..].Trim())); }
        catch (FormatException) { return false; }

        // Compara hashes de tamanho fixo em tempo constante (não vaza o tamanho nem o prefixo certo).
        var esperado = SHA256.HashData(Encoding.UTF8.GetBytes($"{usuario}:{senha}"));
        var obtido = SHA256.HashData(Encoding.UTF8.GetBytes(recebido));
        return CryptographicOperations.FixedTimeEquals(esperado, obtido);
    }
}
