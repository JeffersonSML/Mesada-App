---
version: 1
slug: "web-src-routes-app-extrato-tsx"
primary_target: "web/src/routes/_app.extrato.tsx"
related_targets: []
---

# Surface brief: Extrato e Histórico (web/src/routes/_app.extrato.tsx)

Scope: extensão do mundo "painel financeiro claro" (DESIGN.md).
Mode: Operate. Job: escolher um filho, entender como o valor do ciclo atual se forma, conferir ciclos fechados e fechar o ciclo.
Proof: só campos de /api/ciclos/atual e /api/ciclos/historico. A fórmula exata do valor final não é afirmada na tela; os componentes são listados sem sinais de soma que a API não confirma (exceto bônus e multas, já usados no Dashboard).
Constraints: fechamento é definitivo: diálogo mostra o valor previsto; sem rótulos em caixa alta; histórico legível no celular (lista de linhas); filho escolhido por abas com rolagem horizontal.
Direction: abas por filho, painel "Período em andamento" em formato de extrato, painel de resultado previsto, histórico em tabela (desktop) e lista (celular), mais recente primeiro.
Open decisions: gráfico de evolução fica para a tela Gráficos.
