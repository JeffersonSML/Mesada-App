# Deploy — Mesada App

Artefatos de deploy do backend (`backend/Dockerfile`) e desta pasta
(`docker-compose.yml`). **Nada aqui foi publicado** — por decisão explícita,
esta etapa só prepara o caminho; publicar de verdade fica para quando você
escolher a plataforma/conta.

## Opção A — VPS própria via Docker Compose

```bash
cd infra/deploy
cp .env.example .env   # preencha as senhas/chaves
set -a && source .env && set +a

docker compose up -d db
# rode as migrações uma vez, do host, contra o Postgres do compose:
PGHOST=127.0.0.1 PGSUPERUSER_PASSWORD="$PGSUPERUSER_PASSWORD" \
  MESADA_APP_DB_PASSWORD="$MESADA_APP_DB_PASSWORD" MESADA_ADMIN_DB_PASSWORD="$MESADA_ADMIN_DB_PASSWORD" \
  ../db/scripts/provisionar.sh

# crie o bucket no MinIO (uma vez, via console web em :9001 ou via `mc mb`)
# coloque a service account do Firebase em infra/deploy/fcm-service-account.json

docker compose up -d
```

A API sobe em `:8080`. Ponha um reverse proxy com TLS na frente (Caddy,
Traefik, Nginx) — a stack acima não expõe HTTPS por si só.

## Opção B — plataforma gerenciada (Railway, Fly.io, Azure App Service, etc.)

Nessas plataformas, o `backend/Dockerfile` já é suficiente para o build —
aponte a plataforma para ele. Você não precisa dos serviços `db`/`minio`
deste `docker-compose.yml`: use o Postgres gerenciado da própria plataforma
(ou Neon/Supabase) e um bucket S3 real (AWS) ou um storage compatível
oferecido por ela, configurando as mesmas variáveis de ambiente da tabela
abaixo.

Passos que dependem da sua conta na plataforma escolhida (não automatizáveis
por mim sem acesso a ela):
1. Criar o Postgres gerenciado e rodar `infra/db/scripts/provisionar.sh` contra ele.
2. Criar o bucket S3 (ou usar o storage da plataforma).
3. Configurar as variáveis de ambiente da tabela abaixo no painel da plataforma.
4. Apontar o build para `backend/Dockerfile`.

## Variáveis de ambiente

| Variável | Obrigatória | Descrição |
|---|---|---|
| `ConnectionStrings__MesadaApp` | sim | Connection string da role `mesada_app` (RLS ativo) — sempre com `Pooling=false`, ver docs/adr/0003 |
| `ConnectionStrings__MesadaAdmin` | sim | Connection string da role `mesada_admin` (BYPASSRLS) |
| `Jwt__Chave` | sim | 32+ bytes aleatórios — `openssl rand -base64 48` |
| `PagarMe__SecretKey` | não* | Chave secreta Stone/Pagar.me (`sk_test_...` em sandbox). Vazio = contratar plano responde "pagamento não configurado", resto do sistema funciona |
| `PagarMe__WebhookUser` / `PagarMe__WebhookPassword` | sim, se cobrar | Usuário e senha (inventados por você, senha longa e aleatória) do Basic Auth dos webhooks. Sem os dois o endpoint recusa tudo (503) |
| `VITE_PAGARME_PUBLIC_KEY` | sim, se cobrar (**build da Web**) | Chave **pública** do Pagar.me (`pk_test_...`/`pk_...`). Variável de *build* do serviço Web, não do backend. Sem ela o botão de pagar fica desabilitado |
| `Email__ResendApiKey` | não* | Chave da API do Resend. Vazio = e-mails não são enviados (viram aviso no log, sem o corpo); nada quebra |
| `Email__RemetenteEmail` / `Email__RemetenteNome` | não | Remetente exibido nos e-mails. **O domínio do remetente precisa estar verificado no Resend**, senão o envio é recusado |
| `WebApp__UrlBaseWeb` | sim, se enviar e-mails | URL pública da Web — usada nos links dos e-mails (redefinição de senha, botões de aprovação/extrato). O padrão aponta para `localhost` |
| `S3__AccessKey` / `S3__SecretKey` / `S3__BucketName` | sim, se usar evidências | Credenciais do storage de evidências |
| `S3__ServiceUrl` | não | Vazio = AWS S3 real (usa `S3__Region`); preenchido = qualquer S3-compatível (MinIO, R2, Spaces) |
| `Fcm__CaminhoServiceAccount` | não* | Caminho do JSON da service account do Firebase. Vazio = push vira aviso no log, nada quebra |

\* Os três marcados com `*` fazem o respectivo recurso ficar inoperante sem
travar o resto da aplicação — mas o objeto `IOptions` correspondente só é
resolvido no primeiro uso real (login com Master Financeiro tentando criar
assinatura, primeira notificação, etc.), então um valor ausente só aparece
como erro quando aquele fluxo específico for exercitado, não no boot da API.

## O que NÃO foi validado nesta etapa

- **Nenhuma imagem Docker foi de fato construída ou executada** — o `docker
  build`/`docker run` não pôde ser testado neste ambiente de
  desenvolvimento (daemon Docker indisponível no sandbox, ver
  docs/adr/0006-*.md). O que FOI validado: `dotnet publish` do projeto Api
  roda limpo e o binário publicado sobe corretamente contra o Postgres real
  (mesmo teste de fumaça feito nas Etapas 3 e 6).
- **Nenhum deploy foi feito** em nenhuma plataforma — por decisão do
  responsável pelo produto nesta etapa.

### Ligando a cobrança (Pagar.me)

1. No painel da Stone/Pagar.me, começar em **modo de teste** e pegar a
   chave secreta (`sk_test_...`) e a pública (`pk_test_...`).
2. Backend (Railway): `PagarMe__SecretKey`, `PagarMe__WebhookUser`,
   `PagarMe__WebhookPassword`. Web (variável de build):
   `VITE_PAGARME_PUBLIC_KEY`. Redeploy dos dois.
3. Aplicar no banco a migration `infra/db/migrations/026_pagarme_provider.sql`
   (aceita o provedor `pagarme` e cria o índice único de cobranças).
   Vale para o banco de produção também — o backend novo depende dela.
4. No painel do Pagar.me, cadastrar o webhook:
   `https://<domínio-do-backend>/api/webhooks/pagarme`, com o mesmo usuário
   e senha do passo 2 (Basic Auth) e os eventos `charge.paid`,
   `charge.payment_failed`, `charge.refunded`, `subscription.canceled`.
5. Teste em sandbox: contratar o Básico com um cartão de teste do
   Pagar.me, conferir `/assinatura` (Em dia) e o histórico; cancelar.
   **Atenção**: este fluxo foi escrito contra o SDK real e testado com
   gateway simulado, mas nunca contra a API do Pagar.me — a primeira
   rodada em sandbox é que confirma, em especial o formato do payload dos
   webhooks (campo `subscription`/`invoice` do charge).
6. Só então trocar para as chaves de produção.

### Ligando o push (Firebase / FCM)

1. Criar um projeto no Firebase Console e, em *Configurações do projeto →
   Contas de serviço*, gerar uma chave privada (arquivo JSON).
   **Esse arquivo é segredo: nunca vai para o Git nem para o chat.**
2. No Railway o serviço só lê um *caminho de arquivo*. Duas formas:
   um **Volume** montado no backend com o JSON dentro, apontando
   `Fcm__CaminhoServiceAccount=/dados/firebase.json`; ou (mais simples) me
   pedir para adaptar o backend a ler o JSON de uma variável
   (`Fcm__ServiceAccountJson`) — hoje isso **não** existe.
3. Aplicar no banco as migrations `027_dispositivos_push.sql` e
   `028_execucoes_idempotencia.sql` (de `infra/db/migrations/`; local e
   produção — o backend novo depende das duas, a 028 é a do app mobile).
4. Os apps mobile precisam do SDK do Firebase com o `google-services.json`
   / `GoogleService-Info.plist` do **mesmo** projeto, pedir permissão de
   notificação e chamar `POST /api/dispositivos` com o token (Fase 6).
5. Teste: com um aparelho registrado, marcar uma tarefa como o filho e ver o
   aviso no aparelho do Master (e o contrário ao aprovar). Falhas aparecem no
   log como `Falha ao enviar push ...`. **Nada disto foi exercitado contra um
   projeto Firebase real** — o fluxo foi testado com um provedor simulado.

### Ligando o Resend (e-mails)

1. Criar a conta em resend.com e **verificar o domínio** que vai enviar
   (registros DNS SPF/DKIM que o próprio Resend mostra).
2. Criar uma API key com permissão de envio.
3. No serviço do backend no Railway: `Email__ResendApiKey`,
   `Email__RemetenteEmail` (um endereço do domínio verificado) e
   `WebApp__UrlBaseWeb` (endereço público da Web).
4. Reiniciar o backend. Teste: cadastrar uma família com um e-mail seu e
   conferir o e-mail de boas-vindas (e o log, se não chegar: falhas
   aparecem como `Falha ao enviar e-mail ... para o domínio ...`).
