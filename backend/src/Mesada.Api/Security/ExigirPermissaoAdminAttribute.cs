using Mesada.Application.Administracao;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Mesada.Api.Security;

/// <summary>
/// Exige que o Administrador autenticado tenha a permissão `chave` no grupo dele (Owner tem todas).
/// Responde 403 com ProblemDetails; sem login quem responde é o [Authorize] (401).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigirPermissaoAdminAttribute(string chave) : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (context.HttpContext.User.Identity?.IsAuthenticated != true) return;

        var servico = context.HttpContext.RequestServices.GetRequiredService<PermissaoAdministradorService>();
        if (await servico.PossuiAsync(chave, context.HttpContext.RequestAborted)) return;

        context.Result = new ObjectResult(new ProblemDetails
        {
            Title = "Seu grupo não tem permissão para esta área do painel.",
            Status = StatusCodes.Status403Forbidden,
        })
        { StatusCode = StatusCodes.Status403Forbidden };
    }
}
