---
version: 1
slug: "web-src-routes-app-tarefas-tsx"
primary_target: "web/src/routes/_app.tarefas.tsx"
related_targets: []
---

# Surface brief: Tarefas (web/src/routes/_app.tarefas.tsx)

Scope: extensão do mundo "painel financeiro claro" (DESIGN.md).
Mode: Operate. Job: achar uma tarefa, ver como é recompensada e quais regras tem, editar, remover e vincular filhos.
Proof: só campos de /api/tarefas e /api/categorias. A API não informa quais filhos já estão vinculados; o diálogo de vínculo não mostra estado atual.
Constraints: sem cartões iguais em grade; sem selos em excesso (só a natureza vira pílula); alvos de toque de 44px no celular; formulário em painel lateral mantido.
Direction: lista única em painel agrupada por categoria, filtros por natureza, categoria e busca; regras em linha de texto.
Open decisions: mostrar filhos vinculados quando a API passar a devolvê-los (Fase 3).
