using Mesada.Application.Abstractions;
using Mesada.Application.Exceptions;
using Mesada.Application.Repositories;

namespace Mesada.Application.Notificacoes;

internal static class IdentidadeDoAparelho
{
    /// <summary>Papel e id do usuário vêm do JWT; o corpo da requisição só traz o token do aparelho.</summary>
    public static (Guid FamiliaId, string Papel, Guid UsuarioId) Atual(ITenantContextAccessor tenant)
    {
        var familia = tenant.FamiliaId ?? throw new InvalidOperationException("Requisição sem contexto de família.");
        if (tenant.UsuarioMasterId is { } m) return (familia, "master", m);
        if (tenant.UsuarioComumId is { } c) return (familia, "comum", c);
        throw new InvalidOperationException("Requisição sem Master ou Comum autenticado.");
    }
}

/// <summary>O app informa o token FCM no login e quando o FCM o renova. Idempotente.</summary>
public sealed class RegistrarDispositivoPushUseCase(IRegistroDispositivosPushRepository registro, ITenantContextAccessor tenant)
{
    public const int MaximoPorUsuario = 10;
    private static readonly string[] Plataformas = ["android", "ios", "web"];

    public async Task ExecutarAsync(string token, string plataforma, CancellationToken ct = default)
    {
        token = (token ?? "").Trim();
        plataforma = (plataforma ?? "").Trim().ToLowerInvariant();
        if (token.Length is < 20 or > 4096 || token.Any(char.IsWhiteSpace))
            throw new ValidacaoException("Token do dispositivo inválido.");
        if (!Plataformas.Contains(plataforma))
            throw new ValidacaoException("Plataforma inválida. Use android, ios ou web.");

        var (familia, papel, usuario) = IdentidadeDoAparelho.Atual(tenant);
        await registro.RegistrarAsync(familia, papel, usuario, token, plataforma, MaximoPorUsuario, ct);
    }
}

/// <summary>Chamado no logout do app, para o aparelho deixar de receber avisos daquela pessoa.</summary>
public sealed class RemoverDispositivoPushUseCase(IRegistroDispositivosPushRepository registro, ITenantContextAccessor tenant)
{
    public async Task ExecutarAsync(string token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token)) return;
        var (_, papel, usuario) = IdentidadeDoAparelho.Atual(tenant);
        await registro.RemoverAsync(papel, usuario, token.Trim(), ct);
    }
}
