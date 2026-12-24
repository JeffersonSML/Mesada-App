# ADR 0009: Responsável (Master) também no app mobile

- Status: proposto (aguarda confirmação do responsável pelo produto sobre o
  escopo da primeira versão)
- Data: 2026-12-22
- Altera: o escopo do app em [`docs/adendo-mobile.md`](../adendo-mobile.md)
  ("atende exclusivamente o usuário Comum")

## Contexto

A especificação original definiu o app nativo (Android/Kotlin e iOS/Swift)
exclusivamente para o filho (perfil Comum). O Master usaria sempre o painel
Web, inclusive pelo navegador do celular.

O responsável pelo produto decidiu que o Master poderá ter funções no app:
em vez de abrir o navegador no celular, ele baixa o aplicativo, que por trás
acessa o mesmo backend.

Estado atual relevante:

- O backend já expõe tudo de que o Master precisa, usado hoje pelo Web:
  `POST /api/auth/master/login`, `GET /api/filhos`,
  `GET /api/execucoes/pendentes`, `POST /api/execucoes/{id}/aprovar|rejeitar`,
  `GET /api/ciclos/atual` e `GET /api/ciclos/historico`.
- Os projetos `mobile-android` e `mobile-ios` só têm telas do filho (Minhas
  Tarefas, Meu Saldo, Histórico, login por convite, biometria) e nenhum fluxo
  do Master.
- Os apps não foram compilados nem testados no ambiente de desenvolvimento
  deste repositório (ver [ADR 0005](0005-mobile-restricoes-de-ambiente.md)).
- O Web foi redesenhado em dezembro de 2026 (painel financeiro claro, ver
  `DESIGN.md`); os apps nativos ainda não adotaram esse visual.

## Decisão

Um único app por plataforma, com **dois perfis** escolhidos no login. O
Master passa a existir no app, com escopo inicial deliberadamente pequeno.

### Escopo da primeira versão do Master no app

Incluído (o que o responsável precisa resolver longe do computador):

1. Login com e-mail e senha (`/api/auth/master/login`), com recuperação de
   senha e biometria para reabrir o app, como já existe para o filho.
2. **Aprovações pendentes**: listar, aprovar e rejeitar execuções.
3. **Resumo da família**: por filho, o ciclo atual (base, bônus, multas,
   previsto) e a dívida acumulada, somente leitura.
4. **Notificação push** quando houver execução aguardando aprovação (usa o
   FCM do [ADR 0006](0006-infra-servicos-externos.md); exige registrar o
   token do dispositivo, o que o backend ainda não faz).

Fora do escopo desta versão (continuam exclusivos do Web): cadastro e edição
de filhos, categorias e tarefas, fechamento de ciclo, extrato completo,
gráficos, controle de acessos, assinatura e todo o Módulo Administrador.

### Regras

- **Perfil decide a navegação.** O token indica o perfil; Master e Comum nunca
  compartilham telas. O filho continua entrando por convite e o app do filho
  não muda de comportamento.
- **Uma só API.** Nenhum endpoint novo é necessário para as funções 1 a 3; o
  app consome o contrato do Web. Só o item 4 (push) pede backend novo
  (registro de token de dispositivo e disparo na criação de uma execução).
- **Online por padrão no Master.** Diferente do filho, aprovar exige o estado
  atual no servidor; o Master não usa a fila offline. Sem conexão, o app
  mostra o último dado em cache marcado como desatualizado e desabilita
  Aprovar e Rejeitar.
- **Mesma linguagem visual, componentes nativos.** Cores, tipografia e
  hierarquia seguem o `DESIGN.md` (painel financeiro claro, índigo para ação,
  vermelho só para dívida), mas com Material 3 no Android e SwiftUI no iOS,
  e não uma réplica das telas Web.
- **Lacuna do contrato de aprovações.** `/api/execucoes/pendentes` não
  devolve o nome do filho nem da tarefa. Isso já limita o Web e fica pior
  numa tela pequena; o endpoint deve passar a incluir esses campos antes (ou
  junto) da tela de aprovações no app.

## Alternativas consideradas

1. **Manter o Master só no Web (responsivo).** Zero trabalho nativo, mas sem
   push e sem a experiência de app; rejeitada pela decisão do produto.
2. **PWA do painel Web.** Instalável e com push, reaproveitando o Web, mas
   o responsável pediu o app baixado da loja e a decisão anterior do projeto
   foi por apps nativos. Fica como plano B se a compilação dos apps seguir
   bloqueada.
3. **App separado para o Master.** Isola os perfis, mas duplica login,
   distribuição, biometria e manutenção. Rejeitada; um app com dois perfis é
   mais barato e mais simples para a família.

## Consequências

- O `docs/adendo-mobile.md` deve ser atualizado quando este ADR for aceito
  (escopo do app e fluxo de login com dois perfis).
- Dois trabalhos de backend entram no roadmap: nomes de filho/tarefa em
  `/api/execucoes/pendentes` e registro de token de dispositivo para push.
- O app do filho e o do Master dividem o módulo de rede, autenticação e
  biometria; o código compartilhado deve ficar separado por perfil.
- A compilação e o teste dos apps continuam dependendo de uma máquina com
  acesso à internet livre (Android) e de um Mac com Xcode (iOS); nada aqui
  foi verificado em dispositivo.

## Perguntas em aberto

- O Master também deve registrar uma tarefa por conta do filho no app, ou só
  aprovar?
- O push de aprovação é requisito da primeira versão ou pode vir depois?
- Mais de um Master por família: ambos recebem a notificação?
