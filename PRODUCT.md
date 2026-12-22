# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users
Responsáveis (perfil "Master": pai/mãe) de uma família, que usam o painel Web.
Situação confirmada: configuração (cadastrar filhos, tarefas, categorias, valores
e convidar o outro responsável). Revisão diária e fechamento de ciclo também
existem no produto, mas o uso predominante no Web não foi confirmado. Os filhos
(perfil "Comum") usam apenas os apps nativos Android/iOS, não este painel.
Idioma: português do Brasil.

## Product Purpose
Controlar a mesada dos filhos: cada filho tem um valor base que sobe ou desce
conforme tarefas e atividades concluídas e aprovadas. SaaS multi-tenant (cada
família é um tenant isolado), com intenção de ser vendido a outras famílias além
da do idealizador. Sucesso agora: validar com a família do idealizador antes de
abrir para outras.

## Positioning
Três coisas juntas, que um app comum de lista de tarefas não faz:
- mesada variável: o valor final é calculado a partir das tarefas aprovadas;
- ciclo e saldo: cada filho tem saldo, extrato, dívida e fechamento de ciclo;
- aprovação pelos pais: o filho cumpre e envia, o responsável aprova.

## Operating Context
Painel Web aberto por responsáveis no navegador (computador e celular). O app
nativo do filho é offline-first. O Master gerencia filhos, tarefas, categorias,
aprovações, extrato, gráficos, notificações, assinatura e acessos. Existe ainda
um Módulo Administrador (equipe interna) na mesma aplicação, em `/admin`.

## Capabilities and Constraints
- Frontend: React + TanStack Start + Tailwind v4 + shadcn/ui, em `/web`; API
  .NET própria já publicada.
- Telas do Master: Dashboard, Aprovações, Filhos, Tarefas, Categorias, Extrato,
  Gráficos, Família, Acessos, Assinatura, Notificações, Perfil.
- Só mostrar dados que a API realmente fornece; nunca inventar métricas.
- Feed de atividade e histórico de execuções ainda não têm endpoint (previsto).
- Não definido: provedor de armazenamento de evidências e chaves de pagamento.

## Brand Commitments
Apenas o nome: MesadApp. Logo (moeda com "M"), slogan, paleta escuro + laranja,
fonte Inter e demais traços atuais NÃO são obrigatórios; podem ser substituídos
no redesign (decisão do usuário).

## Evidence on Hand
Sem depoimentos, métricas de uso ou imagens reais de clientes; não fabricar.
Dados reais só da API (ex.: filhos, tarefas, ciclos, aprovações do próprio usuário).

## Product Principles
- Mostrar o dinheiro e o que depende do responsável (aprovar, fechar ciclo) antes de qualquer enfeite.
- Cada número na tela vem da API; estado vazio é explicado, não preenchido com dado falso.
- Linguagem de família, não de planilha corporativa, sem infantilizar quem decide o dinheiro.
