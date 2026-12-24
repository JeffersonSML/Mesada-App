using Mesada.Domain.Enums;

namespace Mesada.Api.Contracts;

/// <summary>
/// `chaveIdempotencia`: id local da marcação gerado pelo app — reenviar a mesma chave devolve a execução já criada (200)
/// em vez de duplicar. `marcadaEm`: hora em que o filho marcou, no aparelho (vale até 7 dias atrás, nunca no futuro).
/// </summary>
public sealed record MarcarExecucaoRequest(
    Guid TarefaUsuarioId, StatusExecucao Status, decimal PercentualConclusao,
    Guid? ChaveIdempotencia = null, DateTimeOffset? MarcadaEm = null);

public sealed record ExecucaoResponse(
    Guid Id,
    Guid TarefaUsuarioId,
    DateTimeOffset DataExecucao,
    StatusExecucao Status,
    decimal PercentualConclusao,
    StatusAprovacao StatusAprovacao,
    decimal? ValorCalculado,
    decimal? PontosCalculado,
    string? NomeTarefa,
    string? NomeFilho,
    TipoEvidencia? TipoEvidencia,
    int QuantidadeEvidencias);

/// <summary>Uma linha do histórico/feed de atividade: execução em qualquer situação, com os nomes já resolvidos.</summary>
public sealed record ExecucaoHistoricoResponse(
    Guid Id,
    Guid TarefaUsuarioId,
    Guid UsuarioComumId,
    Guid TarefaId,
    Guid CategoriaId,
    DateTimeOffset DataExecucao,
    StatusExecucao Status,
    decimal PercentualConclusao,
    StatusAprovacao StatusAprovacao,
    decimal? ValorCalculado,
    decimal? PontosCalculado,
    string? NomeTarefa,
    string? NomeCategoria,
    string? NomeFilho);

public sealed record MinhaTarefaResponse(
    Guid TarefaUsuarioId,
    Guid TarefaId,
    string Nome,
    string? Descricao,
    ModoCalculo ModoCalculo,
    decimal? Valor,
    decimal? Pontos,
    bool PermiteParcial,
    bool RequerAprovacao,
    TipoEvidencia TipoEvidencia);

/// <summary>Foto anexada a uma execução; `url` é temporária (10 min).</summary>
public sealed record EvidenciaResponse(Guid Id, TipoEvidencia Tipo, string Url, DateTimeOffset CriadaEm);

public sealed record ConfigEmailEventoResponse(EventoNotificacao Evento, bool Ativo);

public sealed record AtualizarConfigEmailRequest(bool Ativo);

public sealed record ConfigPushEventoResponse(EventoNotificacao Evento, bool Ativo);

public sealed record AtualizarConfigPushRequest(bool Ativo);

/// <summary>`token` é o token FCM do aparelho; `plataforma` é android, ios ou web.</summary>
public sealed record RegistrarDispositivoRequest(string Token, string Plataforma);

public sealed record RemoverDispositivoRequest(string Token);
