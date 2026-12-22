---
version: 1
slug: "web-src-routes-admin-painel-metricas-tsx"
primary_target: "web/src/routes/admin._painel.metricas.tsx"
related_targets: []
---

# Surface brief: Visão geral do painel admin (web/src/routes/admin._painel.metricas.tsx)

Mundo: "financeiro claro" (DESIGN.md), versão operacional para a equipe interna. Mode: Operate/Read.
Job: em 10 segundos, saber se o negócio está saudável: quantas famílias, quanto entra por mês (MRR), quantas saem (churn), se há suporte pendente.
Proof: só campos de GET /api/admin/metricas. MRR conta só assinaturas Ativas (trial não entra); churn = canceladas em 30 dias / (ativas + canceladas) e aparece como "—" quando não há base. A tela diz isso em uma linha de nota, não promete previsão.
Forms: 4 números lado a lado sem hero-metric (famílias ativas, MRR, churn 30 dias, tickets abertos) em uma única faixa de dl; crescimento de famílias = colunas de um só matiz por mês (6 meses, zero preenchido) com tabela alternativa; assinaturas por status = lista de linhas com contagem e barra proporcional de um matiz, nunca pizza.
Color: índigo (--viz-1) só nas colunas; status em pílulas com texto.
A11y: tabela alternativa do gráfico, números em tabular-nums, sem cor como único sinal.
Constraints: sem cartões aninhados, sem eyebrow, sem faixa lateral. Estados: carregando (skeleton), erro, 403 (grupo sem permissão) com mensagem clara.
