---
version: 1
slug: "web-src-routes-app-notificacoes-tsx"
primary_target: "web/src/routes/_app.notificacoes.tsx"
related_targets: []
---

# Surface brief: Notificações — avisos por e-mail (web/src/routes/_app.notificacoes.tsx)

Mundo: "financeiro claro" (DESIGN.md). Mode: Operate. Escopo desta rodada: só o painel "Avisos por e-mail" acima da lista de destinatários; o resto da tela segue como estava (restyle completo entra com as demais telas herdadas).
Job: decidir quais e-mails o MesadApp manda e saber para quem vão.
Proof: GET/PUT /api/notificacoes/email (dois eventos, ligados por padrão). O texto diz o que dispara cada aviso, inclusive a regra de "uma vez por fila" da aprovação; diz que telefones não recebem nada ainda.
Forms: lista de duas linhas com Switch, dentro de um único Panel; sem cartão aninhado, sem eyebrow.
A11y: Switch com aria-label que diz a ação e o aviso.
