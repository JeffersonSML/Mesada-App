using Mesada.Application.Abstractions;
using Mesada.Application.Exceptions;
using Mesada.Application.Repositories;
using Mesada.Domain.Entities;

namespace Mesada.Application.Suporte;

/// <summary>Master abre um ticket de suporte; ele entra na fila do painel do Administrador.</summary>
public sealed class AbrirTicketSuporteUseCase(
    ISuporteTicketsRepository tickets, ITenantContextAccessor tenantContext, ITenantUnitOfWork unitOfWork)
{
    public static readonly IReadOnlyList<string> Prioridades = ["baixa", "normal", "alta", "urgente"];

    public async Task<SuporteTicket> ExecutarAsync(string assunto, string? descricao, string? prioridade, CancellationToken ct = default)
    {
        assunto = (assunto ?? "").Trim();
        if (assunto.Length is < 3 or > 150)
            throw new ValidacaoException("Informe um assunto de 3 a 150 caracteres.");
        descricao = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim();
        if (descricao is { Length: > 4000 })
            throw new ValidacaoException("A descrição pode ter no máximo 4000 caracteres.");
        prioridade = string.IsNullOrWhiteSpace(prioridade) ? "normal" : prioridade.Trim().ToLowerInvariant();
        if (!Prioridades.Contains(prioridade))
            throw new ValidacaoException("Prioridade inválida. Use baixa, normal, alta ou urgente.");

        var ticket = new SuporteTicket
        {
            Id = Guid.NewGuid(),
            FamiliaId = tenantContext.FamiliaId ?? throw new InvalidOperationException("Requisição sem contexto de família."),
            UsuarioMasterId = tenantContext.UsuarioMasterId ?? throw new InvalidOperationException("Requisição sem Master autenticado."),
            Assunto = assunto,
            Descricao = descricao,
            Prioridade = prioridade,
        };
        tickets.Adicionar(ticket);
        await unitOfWork.SaveChangesAsync(ct);
        return ticket;
    }
}

public sealed class ListarMeusTicketsSuporteUseCase(ISuporteTicketsRepository tickets)
{
    public Task<IReadOnlyList<SuporteTicket>> ExecutarAsync(CancellationToken ct = default) => tickets.ListarAsync(ct);
}
