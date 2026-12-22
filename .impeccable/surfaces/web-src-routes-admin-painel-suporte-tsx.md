---
version: 1
slug: "web-src-routes-admin-painel-suporte-tsx"
primary_target: "web/src/routes/admin._painel.suporte.tsx"
related_targets: []
---

# Surface brief: Suporte no painel admin (web/src/routes/admin._painel.suporte.tsx)

Mundo: "financeiro claro", operacional. Mode: Operate.
Job: ver a fila de tickets abertos pelas famílias, priorizar (urgente primeiro, mais antigos) e mudar a situação até resolver.
Proof: GET /api/admin/suporte/tickets e PUT .../status. A API devolve abertos primeiro e depois os resolvidos; a tela agrupa em "Em aberto" e "Resolvidos". Resolver grava a data; reabrir limpa.
Forms: lista de linhas (assunto, família que linka para o detalhe, quem abriu, há quanto tempo, prioridade em pílula) com Select de situação por linha; descrição expansível em linha, sem modal. Filtro de busca por assunto/família.
Color: prioridade: urgente danger, alta warn, normal neutral, baixa neutral; situação em Select (texto), nunca só cor.
A11y: Select com aria-label citando o assunto; tempo relativo com data completa no title.
Constraints: sem cartões aninhados, sem eyebrow, sem faixa lateral; estados vazio/erro/carregando.
