# Roteiro de teste do app Android (APK de debug)

Objetivo: confirmar, num celular de verdade, o que até agora só foi **compilado** (o app nunca foi executado).
Tempo estimado: 40 a 60 minutos. Anote o que falhar com a **etapa** (ex.: "C3") e, se der, um print — isso basta para eu corrigir.

## Antes de começar

### 1. Backend de produção pronto
Sem isto, o app não consegue falar com o servidor.

- [ ] As migrations `026`, `027` e `028` (`infra/db/migrations/`) foram aplicadas no banco de produção.
- [ ] O backend foi republicado no Railway com o código desta branch (ou o PR foi mesclado e o Railway repontado).
- [ ] `https://positive-peace-production-1c64.up.railway.app/health/ready` abre e responde "Healthy".
- [ ] (Se rotacionou segredos) a senha/URL novas estão nas variáveis do Railway.

### 2. Gerar o APK apontando para o backend certo
**Atenção:** o APK que o GitHub gera a cada push (debug) aponta para `http://10.0.2.2:5080`, que só existe
dentro de um emulador. **No celular real ele nunca vai conectar.** Gere assim:

1. GitHub → **Actions** → workflow **mobile-android** → **Run workflow**.
2. Branch: `claude/mesada-app-backend-dqni17`.
3. Campo `api_base_url`: `https://positive-peace-production-1c64.up.railway.app`
4. Quando terminar (verde), abra o run → **Artifacts** → baixe **mesada-android-debug** → descompacte o `.zip`.

### 3. Instalar no celular
1. Passe o `.apk` para o celular (cabo, Drive, e-mail para você mesmo).
2. Abra o arquivo; o Android pede para permitir **instalar apps desconhecidos** para aquele app (Arquivos/Chrome). Permita.
3. Instale e abra "MesadApp".

Se o celular bloquear por segurança (Play Protect), escolha "Instalar mesmo assim" — o APK é de debug, sem assinatura de loja.

### 4. Dados de teste (no painel web)
Use uma **família de teste**, não a real, até terminar este roteiro.

- [ ] Um filho cadastrado, com mesada base (ex.: R$ 100).
- [ ] **Tarefa A** — sem foto, sem parcial (ex.: "Arrumar a cama"), atribuída ao filho.
- [ ] **Tarefa B** — com **evidência em foto** (ex.: "Lavar a louça"), atribuída ao filho.
- [ ] **Tarefa C** — **permite parcial** (ex.: "Estudar 1 hora"), atribuída ao filho.
- [ ] Em **Controle de Acessos → Convites**, gere um convite para o filho e anote o **código**.

---

## Bloco A — Vincular o aparelho (login por convite)

| # | Passo | Esperado |
|---|---|---|
| A1 | Abrir o app pela primeira vez | Tela de código do convite |
| A2 | Digitar um código errado | Mensagem "Código inválido ou expirado…", sem travar |
| A3 | Digitar o código correto | Entra em "Minhas tarefas" |
| A4 | Android 13+: aparece pedido de notificações | Aceitar (necessário para o push) |
| A5 | Fechar o app e abrir de novo | Continua logado, sem pedir código |
| A6 | No painel web, o convite aparece como **Utilizado** | Sim |
| A7 | Tentar usar o mesmo código de novo (outro aparelho/emulador, se tiver) | Recusado |

## Bloco B — Tarefas e marcação com internet

| # | Passo | Esperado |
|---|---|---|
| B1 | Ver a lista | As 3 tarefas aparecem; a B mostra "Pede uma foto" |
| B2 | Abrir a **Tarefa A** → "Concluí a tarefa" | Volta à lista; (se online) a marcação some da fila em segundos |
| B3 | No painel web, abrir a fila de **Aprovações** | A marcação da Tarefa A aparece para aprovar |
| B4 | Abrir a **Tarefa C** → arrastar para 40% → "Registrar parte feita" | Marcação enviada; no web aparece como **Parcial 40%** |
| B5 | Tarefa A **não** mostra o controle de parcial; C mostra | Sim |
| B6 | Puxar "Atualizar" depois de criar uma 4ª tarefa no web | A nova tarefa aparece |
| B7 | Desativar/excluir uma tarefa no web e atualizar | Ela some da lista do app |

## Bloco C — Foto de evidência

| # | Passo | Esperado |
|---|---|---|
| C1 | Abrir a **Tarefa B** | Botão "Concluí" **desabilitado** até tirar a foto |
| C2 | "Tirar foto" → fotografar → confirmar | Botão muda para "Foto registrada — tirar outra"; "Concluí" habilitado |
| C3 | "Concluí a tarefa" | Volta à lista |
| C4 | No painel web, abrir a marcação da Tarefa B | **A foto aparece** e é a que você tirou (tamanho normal, não miniatura) |
| C5 | Cancelar a câmera sem tirar foto | "Concluí" continua desabilitado |

## Bloco D — Offline (o mais importante)

Ative o **modo avião** antes de cada passo marcado.

| # | Passo | Esperado |
|---|---|---|
| D1 | Com internet, abrir o app e deixar a lista carregar. Depois ligar o modo avião e reabrir o app | Lista continua visível (cache local) |
| D2 | Marcar uma tarefa sem foto | Aceita; aparece "1 marcação aguardando envio" |
| D3 | Marcar uma tarefa **com foto** (B) | Aceita; contador sobe para 2 |
| D4 | Fechar o app por completo (arrastar da lista de recentes) | — |
| D5 | Desligar o modo avião; **não** abrir o app; esperar até 2 min | O WorkManager envia sozinho; no web as 2 marcações aparecem (a da foto com a foto) |
| D6 | Abrir o app | Contador de pendentes sumiu |
| D7 | Repetir D2 e, com o avião ainda ligado, abrir/fechar o app 3 vezes | A marcação continua uma só na fila (sem duplicar) |
| D8 | Conferir no web o horário da marcação feita offline | É o horário em que você **marcou**, não o do envio |
| D9 | Conferir no web que **cada** marcação aparece **uma única vez**, mesmo após vários envios | Sim — sem duplicatas, bônus não dobra |

## Bloco E — Saldo e histórico

| # | Passo | Esperado |
|---|---|---|
| E1 | Aprovar as marcações no web | — |
| E2 | No app: **Saldo** | Valor do ciclo igual ao do painel web (mesada base, bônus, multas) |
| E3 | No app: **Histórico** | Lista as marcações com situação ("Feita · aprovada", "Parcial (40%)" etc.) e valores em R$ |
| E4 | Rejeitar uma marcação no web e abrir o Histórico | Aparece "não aprovada" |
| E5 | Saldo/Histórico com modo avião | Mensagem "Sem conexão…" + botão "Tentar de novo" (nada de números inventados) |

## Bloco F — Push (só se o Firebase estiver ligado)

Pré-requisitos: `google-services.json` embutido no APK **e** service account no backend (`infra/deploy/README.md`).
O APK baixado do Actions **não** tem push se você não configurou o secret — nesse caso, pule este bloco e anote "push não configurado".

| # | Passo | Esperado |
|---|---|---|
| F1 | App aberto uma vez com internet, depois fechado | Token registrado (nada visível) |
| F2 | Filho marca tarefa; o Master (outro aparelho/web com push) | Recebe "aprovação necessária" |
| F3 | Master aprova a tarefa | O filho recebe "tarefa aprovada" no celular |
| F4 | Master rejeita outra | O filho recebe "tarefa rejeitada" |
| F5 | Fechar o mês/ciclo no web | O filho recebe aviso de mesada fechada |

## Bloco G — Situações de erro

| # | Passo | Esperado |
|---|---|---|
| G1 | No web, revogar o acesso do filho e abrir o app. Repita **com** uma marcação pendente na fila | Não pode travar. **Dúvida conhecida:** o código só volta ao login quando há marcação pendente a enviar; sem pendência, é provável que a lista apenas não atualize. Anote o que acontecer |
| G2 | Marcar uma tarefa que o Master já desativou (offline, depois ligar a rede) | Marcação recusada; o app mostra aviso e **não** fica tentando para sempre |
| G3 | Rotacionar o celular durante a foto | Não perde a foto nem fecha o app |
| G4 | Negar a permissão de câmera | App não fecha; mostra o que fazer (pode exigir ajuste — anote) |
| G5 | Fechar a Tarefa B sem concluir, voltar | A foto não "vaza" para outra tarefa |

---

## Como me reportar

Para cada item que não bater: **etapa** + o que viu + (se der) print. Exemplo:

> C4: a foto não apareceu no painel; a marcação chegou sem foto.

Se o app fechar sozinho (crash), conecte o celular ao PC com depuração USB e rode
`adb logcat -s AndroidRuntime` — ou me diga o que estava fazendo e eu procuro no código.

## Resultado esperado desta rodada

Passa quando: A, B, C, D e E estiverem corretos. F depende do Firebase; G pode ter ajustes menores.
Depois disso, o próximo passo é a **Fase 7** (validação com a família da idealizadora), ainda com APK de debug.
