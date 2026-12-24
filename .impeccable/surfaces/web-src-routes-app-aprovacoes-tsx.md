---
version: 1
slug: "web-src-routes-app-aprovacoes-tsx"
primary_target: "web/src/routes/_app.aprovacoes.tsx"
related_targets: ["web/src/components/app/LinhaAprovacao.tsx"]
---

# Surface brief: Aprovações Pendentes (web/src/routes/_app.aprovacoes.tsx)

Scope: extensão do mundo "painel financeiro claro" (DESIGN.md); sem nova identidade.
Mode: Operate. Job: decidir várias execuções rápido (aprovar/rejeitar), sozinha ou em lote.
Proof: só dados de /api/execucoes/pendentes (data, status, %, valor, pontos). Sem nome de filho/tarefa até o backend devolver (ADR 0009 e Fase 3).
Constraints: sem gamificação; alvo de toque mínimo 44px; confirmação antes de decisão em lote.
Direction: herdar DESIGN.md. Hierarquia: filtros por status com contagem, agrupamento por dia, barra de seleção em lote, linha compartilhada com o Dashboard.
Open decisions: exibir filho e tarefa quando a API os devolver.
