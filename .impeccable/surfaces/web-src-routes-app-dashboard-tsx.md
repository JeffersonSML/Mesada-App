---
version: 1
slug: "web-src-routes-app-dashboard-tsx"
primary_target: "web/src/routes/_app.dashboard.tsx"
related_targets: ["web/src/components/app/AppShell.tsx","web/src/styles.css"]
---

# Surface brief: Dashboard da Família (web/src/routes/_app.dashboard.tsx)

Scope: Dashboard + shell (AppShell, tokens in styles.css) as the new world for the Master panel.
Mode: Operate. Audience: responsável (Master). Job: ver o que depende dele (aprovar), quanto cada filho recebe, dívida.
Proof: só dados da API (filhos, ciclo atual por filho, execuções pendentes). Pendentes não trazem nome de filho/tarefa: não inventar.
Constraints: menu lateral mantido; sem gamificação infantil; evitar cara de brinquedo, dark+laranja genérico e densidade excessiva.
User took the standing exit (the usual), benchmark: "Financeiro claro" (Stripe-like dashboard craft level).
Open decisions: logo definitivo (monograma provisório "M"); telas Aprovações/Filhos/Tarefas/Extrato/Gráficos herdam os tokens e serão refeitas depois.

## Direction contract

THESIS: Quem decide o dinheiro da família precisa ver primeiro o que espera por ele. Recusa o painel de "cartões de boas-vindas" e a cara de brinquedo: é uma conta limpa, com a aprovação em destaque.
OWN-WORLD: Painel financeiro claro e sóbrio: fundo azul-acinzentado muito claro, tinta azul-marinho, acento índigo para ação e seleção, vermelho só para dívida, verde só para saldo ok. Inter, números tabulares, raios pequenos, sombras de duas camadas muito sutis. Cartão âncora em azul-marinho.
STORY: Abro e entendo em 3 segundos quantas aprovações esperam e quanto valem; aprovo ou rejeito ali mesmo; vejo quanto cada filho deve receber no ciclo e quem está com dívida.
FIRST VIEWPORT: Menu lateral claro à esquerda. Faixa de 3 indicadores: cartão marinho "Aguardando aprovação" (contagem, valor total, botão Revisar), "Mesada prevista no ciclo" (soma), "Dívida da família". Abaixo, à esquerda tabela de filhos (base, bônus, multas, previsto, dívida), à direita lista de aprovações com Aprovar/Rejeitar.
FORM: Dashboard financeiro padrão (canon, saída padrão escolhida pelo usuário), posição na lista: n/a (canon), seed:1df1a7470d9df76b
FINISH: "unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance"
