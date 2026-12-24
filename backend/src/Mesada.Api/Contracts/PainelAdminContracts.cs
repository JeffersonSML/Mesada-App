using Mesada.Domain.Enums;

namespace Mesada.Api.Contracts;

public sealed record AtualizarStatusTicketRequest(StatusTicket Status);

public sealed record AbrirTicketRequest(string Assunto, string? Descricao, string? Prioridade);

public sealed record TicketResponse(
    Guid Id, string Assunto, string? Descricao, StatusTicket Status, string Prioridade, DateTimeOffset CriadoEm, DateTimeOffset? ResolvidoEm);
