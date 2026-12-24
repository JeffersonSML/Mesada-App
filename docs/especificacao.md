# Especificação — App de Controle de Mesada

> Cópia versionada da especificação funcional. Fonte editável (documento vivo):
> https://claude.ai/artifact/EW6oah9zbQ9syam7WUaypL — em caso de divergência,
> atualize este arquivo a partir da fonte antes de iniciar uma nova etapa de
> desenvolvimento.

Este arquivo é a espinha dorsal da documentação funcional do produto —
visão geral, perfis de usuário, lógica de cálculo, modelo de dados e telas
que valem para todas as plataformas. Duas plataformas têm um comportamento
específico o bastante para merecer um adendo próprio, que complementa (não
substitui) o que está aqui:

- **[Adendo Web](adendo-web.md)** — Painel do Master e Painel
  Administrativo, os dois construídos e mantidos via Lovable.
- **[Adendo Mobile](adendo-mobile.md)** — apps nativos Android/iOS,
  exclusivos do usuário Comum (filho), com fluxo offline-first.

As decisões de arquitetura que não cabem numa especificação funcional
(por que Lovable em vez de Angular, por que RLS, etc.) ficam nos
[ADRs](adr/).

## Visão Geral

Aplicação para controle da mesada dos filhos. A mesada tem um valor base fixo
por filho, que pode aumentar ou diminuir conforme a conclusão (ou não) de
tarefas e atividades cadastradas.

Categorias de atividades cobertas: tarefas de casa, tarefas escolares, cursos,
esporte, artes marciais, trabalho voluntário, trabalho remunerado, apoio a
familiares, entre outras definidas pelo Master.

Modelo de negócio: SaaS multi-tenant, com intenção de comercialização para
outras famílias além da do idealizador.

## Perfis de Usuário e Multi-tenant

Arquitetura multi-tenant: cada família é um tenant isolado, com isolamento de
dados por `familia_id` via Row Level Security no PostgreSQL. Uma conta master
pode gerenciar N usuários comuns; o sistema suporta N famílias independentes.

| Papel | Escopo | Permissões-chave |
|---|---|---|
| Administrador | Sistema inteiro | Gestão de famílias e assinaturas, suporte, métricas de uso |
| Master Financeiro | Uma família | Tudo do Master + cancelar/alterar assinatura, adicionar/remover outros Masters, excluir a conta da família |
| Master | Uma família | Cadastro de filhos, categorias e tarefas customizadas, aprovação de tarefas |
| Comum (filho) | Uma família | Consulta de tarefas e indicação de conclusão |

Uma família pode ter múltiplos Masters (ex.: pai e mãe), cada um com login
independente. O primeiro Master de uma família é, por padrão, o Master
Financeiro.

## Categorias e Subcategorias de Tarefas

Modelo híbrido: o sistema traz categorias padrão pré-cadastradas (Casa,
Escola, Esporte, Cursos, Trabalho, Voluntariado, Apoio Familiar) e o Master
pode criar categorias e subcategorias próprias.

Cadastro de categorias/subcategorias é exclusivo da Web — não disponível no
app mobile.

## Cadastro e Parametrização de Tarefas

Cadastro exclusivo da Web. Cada tarefa precisa estar associada como aderente a
um usuário comum para gerar valor.

| Campo | Descrição |
|---|---|
| Nome | Nome da tarefa |
| Categoria/Subcategoria | Vínculo com o cadastro de categorias |
| Pontuação | Peso em pontos (modo Pontos) |
| Valor (R$) | Valor direto (modo Valor Direto) |
| Permite parcial | Sim/Não — habilita percentual de conclusão |
| Tipo | Recorrente ou Avulsa |
| Validade (avulsa) | Data-limite para conclusão; expira sem conclusão vira "Não feito" |
| Natureza | Bônus ou Obrigatória |
| Requer aprovação | Sim/Não, configurável por tarefa (padrão: Sim, para tarefas com evidência manual) |
| Evidência | Foto obrigatória por padrão; integração automática (Strava, Google Fit/Apple HealthKit) para tarefas de esporte |
| Valor de multa | Aplicável apenas a tarefas Obrigatórias não cumpridas; configurável, independente do valor da tarefa |

## Lógica de Cálculo

Cada tarefa usa um de dois modos de parametrização.

**Modo Valor Direto:**

```
Valor_tarefa = Valor_cadastrado × (%Conclusao / 100)
```

**Modo Pontos** (converte pontos em R$ por uma taxa configurável, o "valor do ponto"):

```
Valor_tarefa = (Pontos_cadastrados × Valor_ponto) × (%Conclusao / 100)
```

**Fechamento do ciclo:**

```
Mesada_final = Mesada_base + Σ Valor_bonus − Σ Valor_multa
```

Onde `Valor_multa` é o valor de multa cadastrado nas tarefas Obrigatórias não
cumpridas — configurável, independente do valor que a tarefa geraria se
concluída. Se `Mesada_final` for negativa, o saldo zera e o débito é
acumulado para o próximo ciclo.

### Sugestão Automática de Valor

Ao cadastrar uma tarefa, o sistema sugere um valor ou pontuação inicial,
dividindo a base disponível pela quantidade de tarefas já aderentes ao filho.
A sugestão recalcula sempre que uma tarefa é adicionada ou removida da
aderência — o Master pode sobrescrever o valor sugerido a qualquer momento.

```
Valor_sugerido = Mesada_base / N_tarefas_aderentes         (Modo Valor Direto)

Pontos_totais = Mesada_base / Valor_ponto
Pontos_sugeridos = Pontos_totais / N_tarefas_aderentes      (Modo Pontos)
```

`N_tarefas_aderentes` = quantidade de tarefas vinculadas ao filho no momento
do cálculo, em cada modo.

## Ciclo de Mesada

Periodicidade de fechamento configurável por usuário comum: semanal,
quinzenal, mensal ou personalizada.

O sistema mantém histórico de todos os fechamentos por ciclo, com o
detalhamento de tarefas concluídas, bônus e multas aplicadas — base para o
extrato e os relatórios.

## Fluxo de Aprovação de Tarefas

```mermaid
flowchart LR
  A[Filho marca tarefa] --> B{Requer evidência?}
  B -->|Sim| C[Envia foto ou<br/>integração automática]
  B -->|Não| D{Requer aprovação?}
  C --> D
  D -->|Sim| E[Master aprova<br/>ou rejeita]
  D -->|Não| F[Valor aplicado<br/>automaticamente]
  E -->|Aprovado| F
  E -->|Rejeitado| G[Marca como<br/>Não feito]
```

Padrão de fábrica: toda tarefa nova com evidência manual exige aprovação do
Master. O Master pode liberar aprovação automática por tarefa depois de
cadastrada.

## Notificações

Canais: push (Firebase Cloud Messaging) e e-mail (SendGrid ou Resend). Master
pode configurar, por família, quais eventos geram notificação em cada canal.

| Evento | Destinatário |
|---|---|
| Tarefa pendente | Comum — pendente (precisa de agendador) |
| Aprovação necessária | Master(es) — e-mail e push implementados (um aviso por fila) |
| Tarefa aprovada/rejeitada | Comum — push implementado |
| Mesada fechada (ciclo) | Master(es) e Comum — e-mail ao Master e push a ambos implementados (texto do push sem valores) |
| Tarefa avulsa expirando | Comum e Master(es) — pendente (precisa de agendador) |

**Push (FCM)**: o app (Master ou Comum) registra o token do aparelho em
`POST /api/dispositivos` depois do login e quando o FCM o renova, e chama
`POST /api/dispositivos/remover` no logout. A identidade vem do JWT. O token é
único no sistema: se outra pessoa entra no mesmo aparelho, ele passa para ela
(mesmo entre famílias); cada usuário guarda no máximo 10 aparelhos. Token que o
FCM declara inexistente é apagado na hora. O Master liga/desliga cada evento em
`/api/notificacoes/push` (ligado por padrão). Falha de push nunca derruba a
ação que o gerou. Ainda não há deep link nem contador de não lidas no app: o
payload `data` traz `evento` (e `execucaoId` quando existe) para o app usar.

## Planos e Assinatura

Cobrança por família (assinatura), com gestão exclusiva do Master Financeiro.
Gateway de pagamento (Stone/Pagar.me — ver ADR 0006) abstraído por uma interface própria
(`IPaymentProvider`), para permitir troca ou adição de gateways sem impacto no
restante do sistema — incluindo integração futura com plataformas de
terceiros.

| Recurso | Free | Básico | Premium |
|---|---|---|---|
| Filhos (usuários comuns) | 1 | Até 3 | Ilimitado |
| Masters adicionais | Não | 1 adicional | Ilimitado |
| Categorias/tarefas customizadas | Não | Sim | Sim |
| Integrações externas (Strava, Health) | Não | Não | Sim |
| Relatórios/dashboards | Extrato básico | Completo | Completo + comparativos |
| App mobile offline | Sim | Sim | Sim |
| Suporte | Self-service | Padrão | Prioritário |

Preços dos planos Básico e Premium: parametrizáveis pelo Administrador, sem
necessidade de deploy para alterar valores.

### Como a cobrança funciona (v1)

- **Quem mexe**: só o Master Financeiro contrata ou cancela (conferido no
  banco a cada chamada, não pelo token). Qualquer Master vê plano, status e
  faturas em `/assinatura`.
- **Contratar**: cartão de crédito, mensal. O navegador envia o cartão
  direto ao Pagar.me (chave pública) e recebe um token de uso único; só o
  token chega ao nosso backend (`POST /api/assinatura/contratar`). Número e
  CVV nunca passam por nós.
- **Estados**: `Ativa` (em dia), `Trial` + id do provedor = "aguardando
  confirmação" (pedido aceito, pagamento ainda não confirmado),
  `Inadimplente` (cobrança recusada), `Cancelada` (a família volta ao Free).
- **Troca de plano**: cancelar e contratar de novo. Evita duas cobranças
  simultâneas se uma das duas chamadas ao gateway falhar.
- **Cancelamento**: vale na hora (não há "pago até o fim do ciclo" na v1).
- **Webhooks** (`POST /api/webhooks/pagarme`, Basic Auth): `charge.paid`,
  `charge.payment_failed`, `charge.refunded` e `subscription.canceled`
  atualizam assinatura e histórico. São idempotentes (índice único no
  `provider_charge_id`) e um estorno é final.
- **Ainda não faz**: aplicar os limites do plano (nº de filhos/Masters) ao
  cadastrar — o plano hoje é informativo; PIX/boleto; troca de cartão sem
  cancelar; nota fiscal.

### Troca de Master Financeiro

- O Master Financeiro atual indica o novo Master Financeiro, dentre os
  demais Masters da família, antes de sair
- O novo Master Financeiro cadastra suas próprias opções de pagamento
- Papel e permissões de Master Financeiro são transferidos após a
  confirmação da nova forma de pagamento

## Requisitos Não-Funcionais

- **LGPD — dados de menores (art. 14):** cadastro do filho coleta só
  nome/apelido, sem documento. Termo de consentimento específico aceito pelo
  Master no cadastro, cobrindo nome, fotos de evidência e dados de
  tarefas/pontuação. Vedado uso dos dados para publicidade direcionada à
  criança.
- **Retenção de dados:** ao excluir a família, dados retidos pelo período
  legal mínimo e depois anonimizados/excluídos.
- **Segurança de API:** autenticação OAuth2/JWT; isolamento multi-tenant
  garantido por Row Level Security no PostgreSQL.
- **Autenticação mobile:** filhos e Masters adicionais ingressam por
  código/link de convite (sem e-mail/documento do filho); bloqueio local (PIN
  ou biometria do aparelho) recomendado após o vínculo inicial. Código de
  convite expira e pode ser reemitido (ex.: troca de aparelho).

## Stack Técnica e Arquitetura

| Camada | Tecnologia |
|---|---|
| Backend | .NET C# — API RESTful multi-tenant |
| Banco de dados | PostgreSQL com Row Level Security |
| Web | React + TypeScript, via Lovable (ver [adendo Web](adendo-web.md)) |
| Mobile Android | Kotlin nativo (ver [adendo Mobile](adendo-mobile.md)) |
| Mobile iOS | Swift nativo (ver [adendo Mobile](adendo-mobile.md)) |
| Offline (mobile) | SQLite local + fila de sincronização |
| Autenticação | OAuth2/JWT + biometria no mobile |
| Pagamentos | Asaas ou Stripe, atrás de `IPaymentProvider` |
| Notificações | Firebase Cloud Messaging (push) + SendGrid/Resend (e-mail) |
| Storage de evidências | Compatível com S3 |
| Versionamento | GitHub |

## Modelo de Dados — Entidades Principais

- **Familia** (tenant): id, plano, ciclo de fechamento padrão
- **UsuarioMaster**: vínculo com Familia; flag `is_financeiro`
- **UsuarioComum**: vínculo com Familia; nome/apelido; ciclo de fechamento
  próprio; saldo devedor acumulado
- **Categoria / Subcategoria**: padrão do sistema ou customizada por Familia
- **Tarefa**: vínculo com Categoria; pontos, valor, % permite parcial, tipo
  (recorrente/avulsa), validade, natureza (bônus/obrigatória), valor de
  multa, `requer_aprovacao`
- **TarefaUsuario** (aderência): vínculo N:N entre Tarefa e UsuarioComum
- **Execucao**: instância de uma Tarefa em um ciclo — status
  (feito/parcial/não feito), % conclusão, evidência (foto ou integração),
  status de aprovação
- **CicloMesada**: fechamento por UsuarioComum — mesada base, soma de bônus,
  soma de multas, valor final, saldo devedor transportado
- **Assinatura**: vínculo com Familia; plano; status; histórico de cobrança
- **ConviteAcesso**: código/link, papel-alvo (Master ou Comum), status,
  expiração

## Módulo Administrador

- Gestão de famílias: listar, auditar, suspender contas
- Gestão de assinaturas: planos, cobranças, cancelamentos em nível de sistema
- Suporte: visualização e tratamento de tickets/ocorrências reportados por
  Masters
- Métricas e uso: dashboards internos de adoção, retenção e receita
- Gestão de categorias/tarefas padrão do sistema (as que vêm pré-cadastradas
  para todas as famílias)

### Grupos de administrador (controle de acesso interno)

O acesso ao painel administrativo é sempre por convite de outro
Administrador e sempre vinculado a um **grupo de administrador**, que define
o que aquele administrador pode fazer:

- **Owner** — grupo fixo (`sistema = true`), criado no bootstrap do
  sistema, com acesso irrestrito a tudo do Módulo Administrador. Não pode
  ser editado, renomeado nem excluído, e o sistema nunca fica sem nenhum
  Owner ativo (bloqueado ao tentar desativar o último).
- **Grupos customizados** (ex.: "Tecnologia") — criados, editados e
  excluídos livremente por qualquer Owner, com um conjunto de permissões
  (`permissoes`, um mapa chave→booleano) livre para representar as áreas do
  painel que aquele grupo pode acessar. Só um Owner convida administradores,
  cria/edita/exclui grupos ou reatribui o grupo de um administrador
  existente.
- **Permissões por área (aplicadas desde a Fase 4).** O mapa `permissoes`
  usa quatro chaves, uma por área do painel: `metricas`, `familias`,
  `assinaturas` e `suporte`. Cada endpoint de `/api/admin/...` dessas áreas
  exige a chave correspondente: Owner tem todas; nos demais grupos, chave
  ausente ou `false` = acesso negado (403). A permissão é lida do banco a
  cada requisição, então mudar o grupo ou desativar o administrador vale na
  hora, mesmo com token ainda válido. Administradores, grupos e perfil
  continuam sendo só do Owner (escrita) ou de qualquer administrador
  (leitura). Chaves antigas fora dessas quatro (ex.: `gerenciarAdministradores`)
  são ignoradas.

Esse plano de autenticação/autorização é totalmente separado do login do
Master/Comum (entidade própria `Administrador`, sem `familia_id`, claims de
JWT próprias) — ver [ADR 0007](adr/0007-modulo-administrador-mesma-app.md)
para os detalhes de implementação e segregação.

### Telas do Administrador

Suspender uma família bloqueia o login do Master e invalida, em até 30 s,
os tokens de Master e Comum já emitidos; os dados são mantidos e reativar
desfaz. A tela de Assinaturas é somente leitura (a contratação é do Master
Financeiro, em `/assinatura`). O MRR soma o preço mensal das assinaturas `Ativa`
(trial e inadimplentes ficam de fora) e o churn é canceladas nos últimos 30
dias ÷ (ativas + canceladas nesse período).

| Tela | Conteúdo | Status |
|---|---|---|
| Dashboard Geral | Métricas de adoção (famílias ativas, MRR, churn), gráfico de crescimento | Implementada |
| Famílias | Lista de famílias, status da assinatura, ações de suspender/reativar | Implementada |
| Detalhe da Família | Dados da família, Masters vinculados, filhos, plano, histórico de billing | Implementada |
| Administradores | Lista de administradores, convite (com senha temporária), edição de grupo, desativação | Implementada |
| Grupos de Acesso | CRUD de grupos de administrador e suas permissões (grupo Owner protegido) | Implementada |
| Assinaturas | Lista de assinaturas, status de cobrança, planos, cancelamentos | Implementada |
| Suporte | Fila de tickets/ocorrências reportados pelos Masters | Implementada |
| Categorias Padrão | Gestão das categorias/tarefas padrão disponíveis a todas as famílias | Pendente |

## Fluxo de Convite

Mesmo mecanismo para vincular um filho (usuário Comum) ou adicionar um novo
Master (ex.: cônjuge) à família.

```mermaid
sequenceDiagram
  participant M as Master
  participant S as Sistema
  participant N as Novo usuário
  M->>S: Gera convite (código/link)
  S-->>M: Código com expiração
  M->>N: Compartilha código/link
  N->>S: Insere código no app
  S->>S: Valida e vincula à Família
  S-->>N: Acesso liberado
```

Se o código expirar antes do uso, o Master pode reemitir um novo convite para
o mesmo perfil.

## Telas e Dashboards do Master (Web)

| Tela | Conteúdo |
|---|---|
| Dashboard da Família | Saldo atual de cada filho, tarefas pendentes de aprovação, alertas |
| Controle de Acessos | Masters vinculados à família, convites pendentes, revogação de acesso |
| Gestão de Filhos | Lista de filhos, edição de dados (nome/apelido), ciclo de fechamento, tarefas aderentes |
| Extrato e Histórico | Ciclos fechados, tarefas concluídas e multas aplicadas, filtrável por filho e período |
| Gráficos de Desempenho | Desempenho por categoria de tarefa, comparação entre filhos |
| Aprovações Pendentes | Fila de tarefas aguardando aprovação, com evidência anexada |
| Assinatura (só Master Financeiro) | Plano atual, forma de pagamento, histórico de cobrança, cancelamento |

Esta tabela é a visão de spec (o que o produto deve ter). Estado real de
implementação de cada tela, com prints, em [`adendo-web.md`](adendo-web.md#estado-de-implementação).
