---
version: 1
slug: "web-src-routes-app-graficos-tsx"
primary_target: "web/src/routes/_app.graficos.tsx"
related_targets: []
---

# Surface brief: Gráficos de Desempenho (web/src/routes/_app.graficos.tsx)

Scope: extensão do mundo "painel financeiro claro" (DESIGN.md) + método da skill dataviz.
Mode: Operate/Read. Job: ver se o filho está melhorando ou piorando ciclo a ciclo e comparar os filhos.
Proof: só campos de /api/ciclos/historico. Não há dados de tarefas por semana ou por categoria na API; a tela não promete isso.
Forms: valor final = colunas com média tracejada (um só matiz, ênfase no último valor); bônus x multas = colunas divergentes em torno do zero; dívida = linha, ou aviso "Sem dívida" quando todos os ciclos terminam em zero; comparativo = barras horizontais ranqueadas, um só matiz.
Color: índigo (bônus/valor), vermelho (multas), laranja (dívida). Pares validados com validate_palette nos dois temas (claro #ffffff, escuro #111e2d).
A11y: legenda quando há 2 séries, tabela alternativa em cada gráfico, tooltips com valor em destaque, texto nunca usa a cor da série.
Constraints: mínimo de 2 ciclos fechados para desenhar evolução; sem eixo duplo; sem número em todos os pontos.
