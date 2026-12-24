using System.Text.Json;
using Mesada.Application.Abstractions;
using Mesada.Application.Repositories;
using Mesada.Domain.Entities;
using Mesada.Domain.Enums;

namespace Mesada.Application.Assinaturas;

public enum ResultadoWebhook { Aplicado, Ignorado }

/// <summary>
/// Traduz eventos do Pagar.me em estado local: charge.paid → cobrança paga e assinatura Ativa;
/// charge.payment_failed → cobrança falhou e assinatura Inadimplente; charge.refunded → estornada;
/// subscription.canceled → assinatura Cancelada. Idempotente (o gateway reenvia): a cobrança é achada
/// pelo id do charge (índice único no banco) e repetir o mesmo evento não muda nada. Evento de assinatura
/// desconhecida ou de tipo que não tratamos é ignorado com 200 — responder erro só faria o gateway insistir.
/// </summary>
public sealed class ProcessarWebhookPagarMeUseCase(
    IAssinaturasWebhookRepository repositorio,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<ResultadoWebhook> ExecutarAsync(JsonElement evento, CancellationToken ct = default)
    {
        var tipo = Texto(evento, "type");
        if (tipo is null || !evento.TryGetProperty("data", out var dados) || dados.ValueKind != JsonValueKind.Object)
            return ResultadoWebhook.Ignorado;

        return tipo switch
        {
            "charge.paid" => await Cobranca(dados, StatusCobranca.Pago, StatusAssinatura.Ativa, ct),
            "charge.payment_failed" => await Cobranca(dados, StatusCobranca.Falhou, StatusAssinatura.Inadimplente, ct),
            "charge.refunded" => await Cobranca(dados, StatusCobranca.Estornado, null, ct),
            "subscription.canceled" => await AssinaturaCancelada(dados, ct),
            _ => ResultadoWebhook.Ignorado,
        };
    }

    private async Task<ResultadoWebhook> Cobranca(JsonElement dados, StatusCobranca novoStatus, StatusAssinatura? novoStatusAssinatura, CancellationToken ct)
    {
        var chargeId = Texto(dados, "id");
        var subscriptionId = SubscriptionIdDaCobranca(dados);
        if (chargeId is null || subscriptionId is null) return ResultadoWebhook.Ignorado;

        var assinatura = await repositorio.ObterPorProviderSubscriptionIdAsync(subscriptionId, ct);
        if (assinatura is null) return ResultadoWebhook.Ignorado;

        var agora = clock.UtcNow;
        var cobranca = await repositorio.ObterCobrancaPorChargeIdAsync(chargeId, ct);
        if (cobranca is null)
        {
            var centavos = dados.TryGetProperty("amount", out var a) && a.ValueKind == JsonValueKind.Number && a.TryGetInt64(out var c) ? c : 0;
            cobranca = new HistoricoCobranca
            {
                Id = Guid.NewGuid(), FamiliaId = assinatura.FamiliaId, AssinaturaId = assinatura.Id,
                Valor = centavos / 100m, ProviderChargeId = chargeId,
                DataCobranca = Data(dados, "paid_at") ?? Data(dados, "created_at") ?? agora,
            };
            repositorio.AdicionarCobranca(cobranca);
        }
        else if (cobranca.Status == StatusCobranca.Estornado)
        {
            return ResultadoWebhook.Ignorado; // estorno é final; evento atrasado não reabre
        }
        cobranca.Status = novoStatus;

        // Assinatura já cancelada não "volta" por causa de um evento de cobrança.
        if (novoStatusAssinatura is { } s && assinatura.Status != StatusAssinatura.Cancelada)
        {
            assinatura.Status = s;
            if (s == StatusAssinatura.Ativa)
                assinatura.ProximaCobranca = cobranca.DataCobranca.AddMonths(1);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return ResultadoWebhook.Aplicado;
    }

    private async Task<ResultadoWebhook> AssinaturaCancelada(JsonElement dados, CancellationToken ct)
    {
        var subscriptionId = Texto(dados, "id");
        if (subscriptionId is null) return ResultadoWebhook.Ignorado;
        var assinatura = await repositorio.ObterPorProviderSubscriptionIdAsync(subscriptionId, ct);
        if (assinatura is null || assinatura.Status == StatusAssinatura.Cancelada) return ResultadoWebhook.Ignorado;

        assinatura.Status = StatusAssinatura.Cancelada;
        assinatura.DataFim = clock.UtcNow;
        assinatura.ProximaCobranca = null;
        await unitOfWork.SaveChangesAsync(ct);
        return ResultadoWebhook.Aplicado;
    }

    /// <summary>O charge referencia a assinatura em lugares diferentes conforme o tipo de evento; aceita as formas conhecidas.</summary>
    private static string? SubscriptionIdDaCobranca(JsonElement dados)
    {
        if (dados.TryGetProperty("subscription", out var sub) && sub.ValueKind == JsonValueKind.Object && Texto(sub, "id") is { } a) return a;
        if (dados.TryGetProperty("invoice", out var inv) && inv.ValueKind == JsonValueKind.Object)
            return Texto(inv, "subscriptionId") ?? Texto(inv, "subscription_id")
                ?? (inv.TryGetProperty("subscription", out var s2) && s2.ValueKind == JsonValueKind.Object ? Texto(s2, "id") : null);
        return null;
    }

    private static string? Texto(JsonElement e, string nome) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())
            ? v.GetString() : null;

    private static DateTimeOffset? Data(JsonElement e, string nome) =>
        Texto(e, nome) is { } t && DateTimeOffset.TryParse(t, null, System.Globalization.DateTimeStyles.AssumeUniversal, out var d) ? d : null;
}
