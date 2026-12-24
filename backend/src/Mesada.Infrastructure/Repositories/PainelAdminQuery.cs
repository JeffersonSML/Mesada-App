using Mesada.Application.Administracao;
using Mesada.Application.Repositories;
using Mesada.Domain.Enums;
using Mesada.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Mesada.Infrastructure.Repositories;

/// <summary>Leituras do painel do Administrador. Backed por AdminDbContext (mesada_admin, BYPASSRLS) — cruza todas as famílias.</summary>
public sealed class PainelAdminQuery(AdminDbContext db) : IPainelAdminQuery
{
    public async Task<MetricasAdmin> ObterMetricasAsync(DateTimeOffset agora, CancellationToken ct = default)
    {
        var porStatusFamilia = await db.Familias.GroupBy(f => f.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
        int Familias(StatusFamilia s) => porStatusFamilia.FirstOrDefault(x => x.Key == s)?.N ?? 0;

        var masters = await db.UsuariosMaster.CountAsync(m => m.Familia!.Status != StatusFamilia.Excluida, ct);
        var filhos = await db.UsuariosComuns.CountAsync(c => c.Familia!.Status != StatusFamilia.Excluida, ct);

        var porStatus = await db.Assinaturas.GroupBy(a => a.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
        var assinaturas = Enum.GetValues<StatusAssinatura>().ToDictionary(s => s, s => porStatus.FirstOrDefault(x => x.Key == s)?.N ?? 0);

        var mrr = await db.Assinaturas.Where(a => a.Status == StatusAssinatura.Ativa).SumAsync(a => (decimal?)a.Plano!.PrecoMensal, ct) ?? 0m;

        var corte = agora.AddDays(-30);
        var canceladas30 = await db.Assinaturas.CountAsync(a => a.Status == StatusAssinatura.Cancelada && (a.DataFim ?? a.UpdatedAt) >= corte, ct);
        var baseChurn = assinaturas[StatusAssinatura.Ativa] + canceladas30;
        decimal? churn = baseChurn > 0 ? Math.Round((decimal)canceladas30 / baseChurn, 4) : null;

        var tickets = await db.SuporteTickets.CountAsync(t => t.Status == StatusTicket.Aberto || t.Status == StatusTicket.EmAndamento, ct);

        // Últimos 6 meses (incluindo o atual), com zero nos meses sem cadastro.
        var inicioMesAtual = new DateTimeOffset(agora.Year, agora.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var inicio = inicioMesAtual.AddMonths(-5);
        var criadas = await db.Familias.Where(f => f.CreatedAt >= inicio).Select(f => f.CreatedAt).ToListAsync(ct);
        var crescimento = Enumerable.Range(0, 6).Select(i =>
        {
            var mes = inicio.AddMonths(i);
            var n = criadas.Count(c => c.UtcDateTime.Year == mes.Year && c.UtcDateTime.Month == mes.Month);
            return new CrescimentoMensal($"{mes.Year:0000}-{mes.Month:00}", n);
        }).ToList();

        return new MetricasAdmin(Familias(StatusFamilia.Ativa), Familias(StatusFamilia.Suspensa), masters, filhos, assinaturas, mrr, canceladas30, churn, tickets, crescimento);
    }

    public async Task<IReadOnlyList<FamiliaAdminItem>> ListarFamiliasAsync(string? busca, StatusFamilia? status, CancellationToken ct = default)
    {
        var consulta = db.Familias.Where(f => f.Status != StatusFamilia.Excluida || status == StatusFamilia.Excluida);
        if (status is { } s) consulta = consulta.Where(f => f.Status == s);
        if (busca is not null) consulta = consulta.Where(f => EF.Functions.ILike(f.Nome, $"%{EscaparLike(busca)}%"));

        var familias = await consulta
            .OrderBy(f => f.Nome)
            .Select(f => new
            {
                f.Id, f.Nome, f.Status, f.CreatedAt,
                Masters = f.Masters.Count,
                Filhos = f.Filhos.Count,
            })
            .ToListAsync(ct);
        var assinaturas = await AssinaturasAtuaisAsync(familias.Select(f => f.Id).ToList(), ct);
        return familias.Select(f => new FamiliaAdminItem(f.Id, f.Nome, f.Status, f.CreatedAt, f.Masters, f.Filhos, assinaturas.GetValueOrDefault(f.Id))).ToList();
    }

    public async Task<FamiliaAdminDetalhe?> ObterFamiliaAsync(Guid id, CancellationToken ct = default)
    {
        var lista = await db.Familias.Where(f => f.Id == id)
            .Select(f => new { f.Id, f.Nome, f.Status, f.CreatedAt, Masters = f.Masters.Count, Filhos = f.Filhos.Count })
            .SingleOrDefaultAsync(ct);
        if (lista is null) return null;

        var assinatura = (await AssinaturasAtuaisAsync([id], ct)).GetValueOrDefault(id);
        var masters = await db.UsuariosMaster.Where(m => m.FamiliaId == id).OrderBy(m => m.Nome)
            .Select(m => new MasterAdminItem(m.Id, m.Nome, m.Email, m.IsFinanceiro, m.Status)).ToListAsync(ct);
        var filhos = await db.UsuariosComuns.Where(c => c.FamiliaId == id).OrderBy(c => c.Nome)
            .Select(c => new FilhoAdminItem(c.Id, c.Nome, c.Apelido, c.Status, c.MesadaBase)).ToListAsync(ct);
        var cobrancas = await db.HistoricoCobrancas.Where(h => h.FamiliaId == id).OrderByDescending(h => h.DataCobranca).Take(20)
            .Select(h => new CobrancaAdminItem(h.Id, h.Valor, h.Status, h.DataCobranca)).ToListAsync(ct);
        var tickets = await TicketsAsync(t => t.FamiliaId == id, 10, ct);

        return new FamiliaAdminDetalhe(
            new FamiliaAdminItem(lista.Id, lista.Nome, lista.Status, lista.CreatedAt, lista.Masters, lista.Filhos, assinatura),
            masters, filhos, cobrancas, tickets);
    }

    public async Task<IReadOnlyList<PlanoAdminItem>> ListarPlanosAsync(CancellationToken ct = default) =>
        await db.Planos.OrderBy(p => p.PrecoMensal)
            .Select(p => new PlanoAdminItem(p.Id, p.Codigo, p.Nome, p.PrecoMensal, p.LimiteFilhos, p.LimiteMastersAdicionais,
                p.PermiteCategoriasCustomizadas, p.PermiteIntegracoesExternas, p.Ativo))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<AssinaturaAdminItem>> ListarAssinaturasAsync(StatusAssinatura? status, CancellationToken ct = default)
    {
        var consulta = db.Assinaturas.AsQueryable();
        if (status is { } s) consulta = consulta.Where(a => a.Status == s);

        return await consulta
            .OrderBy(a => a.Status).ThenByDescending(a => a.DataInicio)
            .Select(a => new AssinaturaAdminItem(
                a.Id, a.FamiliaId, db.Familias.Where(f => f.Id == a.FamiliaId).Select(f => f.Nome).First(),
                a.Plano!.Codigo, a.Plano.Nome, a.Plano.PrecoMensal, a.Status, a.DataInicio, a.DataFim, a.ProximaCobranca,
                a.HistoricoCobrancas.OrderByDescending(h => h.DataCobranca).Select(h => (StatusCobranca?)h.Status).FirstOrDefault()))
            .ToListAsync(ct);
    }

    public Task<IReadOnlyList<TicketAdminItem>> ListarTicketsAsync(StatusTicket? status, CancellationToken ct = default) =>
        TicketsAsync(status is { } s ? t => t.Status == s : _ => true, 500, ct);

    public async Task<TicketAdminItem?> ObterTicketAsync(Guid id, CancellationToken ct = default) =>
        (await TicketsAsync(t => t.Id == id, 1, ct)).FirstOrDefault();

    private async Task<IReadOnlyList<TicketAdminItem>> TicketsAsync(
        System.Linq.Expressions.Expression<Func<Domain.Entities.SuporteTicket, bool>> filtro, int limite, CancellationToken ct) =>
        await db.SuporteTickets.Where(filtro)
            .OrderBy(t => t.Status == StatusTicket.Resolvido || t.Status == StatusTicket.Fechado ? 1 : 0)
            .ThenByDescending(t => t.CreatedAt)
            .Take(limite)
            .Select(t => new TicketAdminItem(
                t.Id, t.FamiliaId, db.Familias.Where(f => f.Id == t.FamiliaId).Select(f => f.Nome).First(),
                db.UsuariosMaster.Where(m => m.Id == t.UsuarioMasterId).Select(m => m.Nome).FirstOrDefault(),
                t.Assunto, t.Descricao, t.Status, t.Prioridade, t.CreatedAt, t.ResolvidoEm))
            .ToListAsync(ct);

    /// <summary>Assinatura mais recente de cada família (a vigente para o painel).</summary>
    private async Task<Dictionary<Guid, ResumoAssinatura>> AssinaturasAtuaisAsync(IReadOnlyCollection<Guid> familiaIds, CancellationToken ct)
    {
        var linhas = await db.Assinaturas.Where(a => familiaIds.Contains(a.FamiliaId))
            .Select(a => new { a.FamiliaId, a.DataInicio, Resumo = new ResumoAssinatura(a.Id, a.Status, a.Plano!.Codigo, a.Plano.Nome, a.Plano.PrecoMensal) })
            .ToListAsync(ct);
        return linhas.GroupBy(l => l.FamiliaId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.DataInicio).First().Resumo);
    }

    private static string EscaparLike(string texto) => texto.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
