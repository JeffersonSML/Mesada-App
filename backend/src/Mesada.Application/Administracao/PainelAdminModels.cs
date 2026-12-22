using Mesada.Domain.Enums;

namespace Mesada.Application.Administracao;

/// <summary>Chaves do mapa de permissões dos grupos de administrador (jsonb). O grupo Owner ignora o mapa e tem tudo.</summary>
public static class PermissoesAdmin
{
    public const string Familias = "familias";
    public const string Assinaturas = "assinaturas";
    public const string Suporte = "suporte";
    public const string Metricas = "metricas";

    public static readonly IReadOnlyList<string> Todas = [Familias, Assinaturas, Suporte, Metricas];
}

public sealed record ResumoAssinatura(Guid Id, StatusAssinatura Status, string PlanoCodigo, string PlanoNome, decimal PrecoMensal);

public sealed record FamiliaAdminItem(
    Guid Id, string Nome, StatusFamilia Status, DateTimeOffset CriadaEm, int Masters, int Filhos, ResumoAssinatura? Assinatura);

public sealed record MasterAdminItem(Guid Id, string Nome, string Email, bool IsFinanceiro, string Status);

public sealed record FilhoAdminItem(Guid Id, string Nome, string? Apelido, string Status, decimal MesadaBase);

public sealed record CobrancaAdminItem(Guid Id, decimal Valor, StatusCobranca Status, DateTimeOffset DataCobranca);

public sealed record TicketAdminItem(
    Guid Id, Guid FamiliaId, string NomeFamilia, string? NomeMaster, string Assunto, string? Descricao,
    StatusTicket Status, string Prioridade, DateTimeOffset CriadoEm, DateTimeOffset? ResolvidoEm);

public sealed record FamiliaAdminDetalhe(
    FamiliaAdminItem Familia,
    IReadOnlyList<MasterAdminItem> Masters,
    IReadOnlyList<FilhoAdminItem> Filhos,
    IReadOnlyList<CobrancaAdminItem> Cobrancas,
    IReadOnlyList<TicketAdminItem> Tickets);

public sealed record PlanoAdminItem(
    Guid Id, string Codigo, string Nome, decimal PrecoMensal, int? LimiteFilhos, int? LimiteMastersAdicionais,
    bool PermiteCategoriasCustomizadas, bool PermiteIntegracoesExternas, bool Ativo);

public sealed record AssinaturaAdminItem(
    Guid Id, Guid FamiliaId, string NomeFamilia, string PlanoCodigo, string PlanoNome, decimal PrecoMensal,
    StatusAssinatura Status, DateTimeOffset DataInicio, DateTimeOffset? DataFim, DateTimeOffset? ProximaCobranca,
    StatusCobranca? UltimaCobranca);

public sealed record CrescimentoMensal(string Mes, int NovasFamilias);

/// <summary>
/// Métricas do painel. MRR = soma do preço mensal do plano das assinaturas Ativas (trial e
/// inadimplentes não entram). Churn = canceladas nos últimos 30 dias / (ativas + canceladas nesses 30 dias);
/// nulo quando não há base para calcular.
/// </summary>
public sealed record MetricasAdmin(
    int FamiliasAtivas,
    int FamiliasSuspensas,
    int TotalMasters,
    int TotalFilhos,
    IReadOnlyDictionary<StatusAssinatura, int> AssinaturasPorStatus,
    decimal Mrr,
    int CanceladasUltimos30Dias,
    decimal? Churn,
    int TicketsAbertos,
    IReadOnlyList<CrescimentoMensal> Crescimento);
