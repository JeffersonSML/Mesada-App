---
version: 1
slug: "web-src-routes-admin-painel-assinaturas-tsx"
primary_target: "web/src/routes/admin._painel.assinaturas.tsx"
related_targets: []
---

# Surface brief: Assinaturas no painel admin (web/src/routes/admin._painel.assinaturas.tsx)

Mundo: "financeiro claro", operacional. Mode: Operate/Read.
Job: ver quem paga o quê, quem está inadimplente ou cancelou, e como são os planos.
Proof: GET /api/admin/assinaturas(?status) e /api/admin/planos. Somente leitura: o provedor de cobrança ainda não está ligado (Fase 5), então a tela não oferece trocar plano nem cobrar.
Forms: planos = linha de resumo compacta (nome, preço, limites) acima; assinaturas = tabela (família que linka para o detalhe, plano, situação, início, próxima cobrança, última cobrança) com filtro de situação; no mobile vira lista.
Color: pílulas: Ativa ok, Trial info, Inadimplente warn, Cancelada neutral; cobrança Pago ok, Falhou danger, Pendente warn, Estornado neutral.
A11y: filtro com label; datas por extenso em pt-BR; "—" quando não há valor.
Constraints: sem cartões aninhados nem hero-metric; estados vazio/erro/carregando.
