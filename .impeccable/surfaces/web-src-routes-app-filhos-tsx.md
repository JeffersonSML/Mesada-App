---
version: 1
slug: "web-src-routes-app-filhos-tsx"
primary_target: "web/src/routes/_app.filhos.tsx"
related_targets: []
---

# Surface brief: Gestão de Filhos (web/src/routes/_app.filhos.tsx)

Scope: extensão do mundo "painel financeiro claro" (DESIGN.md).
Mode: Operate. Job: cadastrar/editar/remover filhos e ver mesada base, ciclo e situação de dívida.
Proof: só campos de /api/filhos (nome, apelido, cicloFechamento, mesadaBase, valorPonto, saldoDevedorAcumulado).
Constraints: sem faixas laterais/superiores em cartão, sem rótulos em caixa alta; ações com nome acessível por filho; diálogo de cadastro mantido.
Direction: lista única em painel (mesmo vocabulário do Dashboard); no celular, nome + ações em cima e dados em pares.
Open decisions: convidar o filho (código de convite) fica para quando a tela de convites for redesenhada.
