using System.Net;
using System.Globalization;

namespace Mesada.Application.Notificacoes;

/// <summary>Textos dos e-mails do MesadApp. Todo valor vindo do usuário passa por HtmlEncode.</summary>
public static class EmailTemplates
{
    private static readonly CultureInfo PtBr = new("pt-BR");
    private static string E(string s) => WebUtility.HtmlEncode(s);

    public static string Moeda(decimal v) => v.ToString("C", PtBr);

    /// <summary>Moldura comum: sem imagens remotas, largura de leitura, botão de ação opcional.</summary>
    public static string Layout(string titulo, string corpoHtml, (string Texto, string Url)? acao = null)
    {
        var botao = acao is null
            ? ""
            : $"""<p style="margin:24px 0"><a href="{E(acao.Value.Url)}" style="background:#5650ef;color:#ffffff;text-decoration:none;padding:12px 20px;border-radius:10px;font-weight:600;display:inline-block">{E(acao.Value.Texto)}</a></p>""";
        return $"""
            <!doctype html>
            <html lang="pt-BR"><body style="margin:0;background:#f4f6fb;font-family:Arial,Helvetica,sans-serif;color:#16233a">
            <div style="max-width:520px;margin:0 auto;padding:24px">
              <p style="font-size:18px;font-weight:700;margin:0 0 16px">MesadApp</p>
              <div style="background:#ffffff;border-radius:14px;padding:24px;line-height:1.55">
                <h1 style="font-size:20px;margin:0 0 12px">{E(titulo)}</h1>
                {corpoHtml}
                {botao}
              </div>
              <p style="font-size:12px;color:#6b7690;margin:16px 4px">Você recebe este e-mail por ter uma conta no MesadApp. Para escolher quais avisos receber, abra Notificações no painel.</p>
            </div>
            </body></html>
            """;
    }

    public static (string Assunto, string Html) BoasVindas(string nomeMaster, string nomeFamilia, string urlBase) =>
        ($"Bem-vindo ao MesadApp, {nomeMaster}",
         Layout("Sua família está criada",
             $"<p>Olá, {E(nomeMaster)}! A família <strong>{E(nomeFamilia)}</strong> já está no MesadApp.</p>" +
             "<p>Para começar: cadastre os filhos, crie as tarefas e gere o convite para o app deles.</p>",
             ("Abrir o painel", $"{urlBase.TrimEnd('/')}/dashboard")));

    public static (string Assunto, string Html) AprovacaoNecessaria(string nomeFilho, string nomeTarefa, string urlBase) =>
        ($"{nomeFilho} marcou uma tarefa para você aprovar",
         Layout("Tem tarefa aguardando aprovação",
             $"<p><strong>{E(nomeFilho)}</strong> marcou <strong>{E(nomeTarefa)}</strong> como feita e aguarda a sua decisão.</p>" +
             "<p>Se chegarem outras, avisamos de novo só quando a fila zerar.</p>",
             ("Ver aprovações", $"{urlBase.TrimEnd('/')}/aprovacoes")));

    public static (string Assunto, string Html) MesadaFechada(
        string nomeFilho, DateOnly inicio, DateOnly fim, decimal valorFinal, decimal saldoDevedor, string urlBase)
    {
        var periodo = $"{inicio.ToString("dd/MM/yyyy", PtBr)} a {fim.ToString("dd/MM/yyyy", PtBr)}";
        var divida = saldoDevedor > 0
            ? $"<p>Ficou uma dívida de <strong>{E(Moeda(saldoDevedor))}</strong> para o próximo ciclo.</p>"
            : "";
        return ($"Mesada de {nomeFilho} fechada: {Moeda(valorFinal)}",
            Layout($"Mesada de {nomeFilho} fechada",
                $"<p>O ciclo de {E(periodo)} foi fechado. Valor a pagar: <strong>{E(Moeda(valorFinal))}</strong>.</p>" + divida,
                ("Ver o extrato", $"{urlBase.TrimEnd('/')}/extrato")));
    }
}
