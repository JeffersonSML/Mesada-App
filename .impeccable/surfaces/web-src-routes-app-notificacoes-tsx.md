---
version: 1
slug: "web-src-routes-app-notificacoes-tsx"
primary_target: "web/src/routes/_app.notificacoes.tsx"
related_targets: []
---

# Notificações

Tela do Master para escolher quais avisos chegam por e-mail e por push, e quem mais recebe e-mails.

- Dois `Panel` com o mesmo componente (`AvisosPorCanal`): uma linha por evento, texto curto e `Switch`; rodapé explica quem recebe.
- Lista de destinatários extras abaixo, sem cartão dentro de cartão.
- Mobile: o selo "Ativo" some; a linha mantém título, descrição e interruptor.
