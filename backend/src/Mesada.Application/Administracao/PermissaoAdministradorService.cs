using Mesada.Application.Abstractions;
using Mesada.Application.Repositories;

namespace Mesada.Application.Administracao;

/// <summary>
/// Decide se o Administrador autenticado pode usar uma área do painel. Owner (grupo sistema) tem tudo;
/// os demais dependem do mapa `permissoes` do grupo, lido do banco a cada chamada — assim, mudar o grupo
/// ou desativar o administrador vale de imediato, sem esperar o token expirar. Ausência da chave = negado.
/// </summary>
public sealed class PermissaoAdministradorService(
    ITenantContextAccessor tenantContext,
    IAdministradorRepository administradores,
    IGrupoAdministradorRepository grupos)
{
    public async Task<bool> PossuiAsync(string chave, CancellationToken ct = default)
    {
        if (tenantContext.AdministradorId is not { } id) return false;
        var admin = await administradores.ObterPorIdAsync(id, ct);
        if (admin is null || admin.Status != "ativo") return false;
        if (tenantContext.AdministradorEhOwner) return true;
        if (admin.GrupoId is not { } grupoId) return false;
        var grupo = await grupos.ObterPorIdAsync(grupoId, ct);
        if (grupo is null) return false;
        if (grupo.Sistema) return true;
        return PermissoesJson.Desserializar(grupo.Permissoes).TryGetValue(chave, out var ok) && ok;
    }
}
