---
version: 1
slug: "web-src-routes-admin-painel-familias-tsx"
primary_target: "web/src/routes/admin._painel.familias.tsx"
related_targets: []
---

# Surface brief: Famílias no painel admin (web/src/routes/admin._painel.familias.tsx e familias.$id)

Mundo: "financeiro claro", operacional. Mode: Operate.
Job lista: achar uma família pelo nome e ver de relance situação, plano e tamanho. Job detalhe: entender uma família (quem são os responsáveis, filhos, plano, cobranças, tickets) e suspender/reativar com consciência do efeito.
Proof: GET /api/admin/familias(?busca&status) e /familias/{id}; POST suspender/reativar. Suspender bloqueia login e tokens de Master e Comum em até 30 s; o diálogo de confirmação diz exatamente isso e reativar desfaz.
Forms: lista = tabela no desktop, lista de linhas no mobile; busca + filtro de situação (Todas/Ativas/Suspensas) em uma linha; detalhe = cabeçalho com nome, pílula de situação e ação, depois painéis planos (Responsáveis, Filhos, Assinatura e cobranças, Tickets) em duas colunas no desktop.
Color: pílulas de status (ok/warn/danger/neutral) com texto; vermelho só na ação destrutiva de suspender.
A11y: busca com label, linhas da tabela com link de verdade (nome), ações com aria-label citando a família.
Constraints: sem cartões aninhados, sem eyebrow, sem faixa lateral; ConfirmDialog antes de suspender; estados vazio/erro/carregando.
