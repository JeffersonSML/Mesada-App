---
version: 1
slug: "web-src-routes-app-assinatura-tsx"
primary_target: "web/src/routes/_app.assinatura.tsx"
related_targets: []
---

# Assinatura

Tela do Master para ver o plano da família, contratar um plano pago com cartão e acompanhar cobranças.

- Mundo "Financeiro claro": três `Panel` em coluna única (Plano atual, Planos, Cobranças), sem cartões aninhados.
- Estado em `StatusPill` (Em dia / Aguardando pagamento / Pagamento pendente / Cancelada); sem métricas de destaque.
- Contratação em diálogo: o cartão é tokenizado direto no Pagar.me (chave pública), só o token vai ao backend.
- Quem não é o Master financeiro vê tudo, sem botões de ação, com uma frase explicando.
- Mobile: linhas empilham; botões ocupam a linha própria.
