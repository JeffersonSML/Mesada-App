# Mobile Android — Mesada App

App nativo Kotlin, exclusivo para o usuário Comum (filho). Ver escopo
completo, fluxo offline-first e telas em
[`docs/adendo-mobile.md`](../docs/adendo-mobile.md).

## Estado de validação (leia antes de confiar)

| Parte | Situação |
|---|---|
| `:core-logic` (fila offline, conflito, **contrato JSON com o backend**, sincronizador) | **Compilado e testado de verdade** (21 testes). Os testes de contrato leem respostas **reais** do backend (`core-logic/src/test/resources/fixtures`), então um campo renomeado lá quebra aqui. |
| `:app` (telas, Room, Retrofit, WorkManager, FCM) | **Compila** (o GitHub Actions gerou o APK de debug com sucesso). **Nunca foi executado** num aparelho ou emulador: o login por convite, a fila offline, a câmera, o saldo e o push só se confirmam instalando o APK e usando. Espere ajustes de comportamento no primeiro uso real. |
| Push (FCM) | Código pronto; precisa do `google-services.json` do seu projeto Firebase (abaixo). Não testado com Firebase real. |
| Contra o backend de produção | Não testado de ponta a ponta (o sandbox também não alcança o Railway). |

## Gerar o APK sem instalar nada (GitHub Actions)

O workflow `.github/workflows/mobile-android.yml` compila e testa a cada push em `mobile-android/**`.
Para rodar na hora: GitHub → **Actions** → `mobile-android` → **Run workflow** (opcionalmente informando a URL do backend).
Quando terminar, baixe o artefato **mesada-android-debug** (um `.apk`), copie para o celular e instale
(Android pede para permitir "instalar apps desconhecidos"). Se o run falhar, o log mostra o erro de
compilação: me mande esse trecho e eu corrijo.

APK de **debug** serve para a validação com a família (Fase 7). Publicar na Play Store exige uma
chave de assinatura que **só você** deve gerar e guardar (nunca no repositório) — fica para depois.

## Build local (se tiver Android Studio / SDK)

```
cd mobile-android
gradle :core-logic:test
gradle :app:assembleDebug                      # emulador → backend em http://10.0.2.2:5080
gradle :app:assembleDebug -Pmesada.apiBaseUrl=https://meu-backend   # outro backend
```
`release` aponta, por padrão, para o backend do Railway; troque com `-Pmesada.apiBaseUrl` ou a variável
`MESADA_API_BASE_URL`. Precisa de Gradle 8.9+ e JDK 17.

## Push (FCM)

1. No Firebase Console, crie o app Android com o id `com.mesadaapp.mobile` e baixe o `google-services.json`.
2. Salve em `mobile-android/app/google-services.json` (**está no `.gitignore`**; para o Actions, guarde o
   conteúdo no secret `GOOGLE_SERVICES_JSON` — me peça para adaptar o workflow quando chegar a hora).
3. Sem esse arquivo o app compila e funciona normalmente, só sem push.
4. O backend precisa da service account do **mesmo** projeto (`infra/deploy/README.md`).

## Como o app conversa com o backend

- Vincula o aparelho com o código do convite (`POST /api/auth/convites/{codigo}/resgatar`).
- `GET /api/tarefas/minhas` alimenta a lista (cache local em Room).
- Marcar tarefa grava na fila local e o `SincronizacaoWorker` envia (`POST /api/execucoes`) assim que houver
  rede. Cada marcação leva uma **chave de idempotência** (o id local) e a **hora do aparelho**: reenviar não
  duplica, e marcar offline conta na hora em que o filho marcou (até 7 dias atrás).
- Tarefa com foto: depois da marcação, `POST /api/execucoes/{id}/evidencias` (multipart `arquivo`).
- "Meu saldo" e "Histórico": `GET /api/meu/saldo` e `/api/meu/historico` (só leitura online).
- Push: `POST /api/dispositivos` após o login e a cada abertura.

Limites conhecidos desta versão: ao expirar a sessão o app volta ao login mas não apaga o cache local de
tarefas; marcações que o servidor recusa saem da fila com um aviso (não ficam presas); itens com 5 falhas
seguidas ficam parados na fila local para intervenção.

## Estrutura

```
mobile-android/
  core-logic/    Módulo Kotlin puro (sem Android) — fila de sincronização
                 offline e resolução de conflito. VALIDADO com kotlinc local.
  app/           Módulo Android — UI (Compose), rede (Retrofit), persistência
                 (Room), autenticação (JWT + Keychain/DataStore), biometria.
```

## `core-logic`: a parte validada de verdade

```
core-logic/src/main/kotlin/com/mesadaapp/mobile/core/
  Modelos.kt              TarefaLocal, ExecucaoPendente, StatusExecucaoLocal
  FilaSincronizacao.kt     fila offline: o que enviar, quando desistir
  ResolvedorConflito.kt    "a mudança mais recente prevalece" (docs/adendo-mobile.md)
core-logic/src/test/kotlin/...  testes kotlin.test (rodam via `gradle test`
                                 quando houver acesso à internet)
```

Sem AGP/Android SDK envolvidos, dá para rodar `gradle :core-logic:test`
(ou compilar manualmente com `kotlinc`) em qualquer máquina com JDK — foi
exatamente assim que validei esta parte aqui: copiei os três arquivos de
`src/main` para um diretório temporário, escrevi um harness sem
dependências espelhando as mesmas asserções dos testes reais, compilei com
`kotlinc` (versão antiga disponível via `apt` neste sandbox — sem acesso a
repositórios Maven) e rodei. Os 8 casos passaram.

## `app`: escrito com cuidado, mas não compilado aqui

Stack: Kotlin, Jetpack Compose (Material3), Navigation-Compose, Retrofit +
OkHttp + kotlinx.serialization, Room, DataStore (token), `androidx.biometric`.

Segue a mesma disciplina do Painel Web (Lovable, ver `docs/adendo-web.md`): só a
tela **Login/Convite** fala de verdade com o backend
(`POST /api/auth/convites/{codigo}/resgatar` — o único endpoint que existe
hoje para o usuário Comum). **Minhas Tarefas** e **Detalhe da Tarefa** já
têm toda a estrutura real (Room, fila de sincronização, captura de foto),
mas exibem dados de exemplo (`TarefasRepository.carregarExemplo()`) até o
backend expor um endpoint de listagem de tarefas/execuções. **Histórico** e
**Meu Saldo** são placeholders "Em breve" — sem números inventados.

Bloqueio local após o vínculo inicial (`docs/adendo-mobile.md
#autenticação-no-app`) usa `BiometricPrompt` com
`BIOMETRIC_WEAK or DEVICE_CREDENTIAL`: biometria OU o PIN/padrão/senha que a
pessoa já configurou no aparelho — não implementamos um PIN próprio do app.

## Quando houver acesso à internet normal

```bash
cd mobile-android
./gradlew :core-logic:test   # já deve passar — é o que validei aqui
./gradlew :app:assembleDebug # primeiro build real deste módulo — revisar com atenção
```

`app/build.gradle.kts` lê a URL da API de `BuildConfig.API_BASE_URL`
(default `http://10.0.2.2:5080`, o alias do emulador Android para o
localhost da máquina host).
