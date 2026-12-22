using Mesada.Domain.Enums;

namespace Mesada.Api.Contracts;

public sealed record PlanoResponse(
    string Codigo, string Nome, decimal PrecoMensal, int? LimiteFilhos, int? LimiteMastersAdicionais,
    bool PermiteCategoriasCustomizadas, bool PermiteIntegracoesExternas);

public sealed record CobrancaResponse(Guid Id, decimal Valor, StatusCobranca Status, DateTimeOffset DataCobranca);

/// <summary>`podeAlterar`: só o Master financeiro contrata/cancela. `status` é nulo quando a família nunca assinou (plano Free). `aguardandoConfirmacao`: pagamento enviado, esperando o gateway confirmar.</summary>
public sealed record MinhaAssinaturaResponse(
    PlanoResponse PlanoAtual,
    StatusAssinatura? Status,
    bool AguardandoConfirmacao,
    DateTimeOffset? DataInicio,
    DateTimeOffset? ProximaCobranca,
    IReadOnlyList<CobrancaResponse> Cobrancas,
    IReadOnlyList<PlanoResponse> PlanosDisponiveis,
    bool PodeAlterar);

/// <summary>`cardToken` vem do tokenizador do Pagar.me no navegador (chave pública); o número do cartão nunca chega aqui.</summary>
public sealed record ContratarPlanoRequest(string PlanoCodigo, string CardToken);
