# Guia: publicar o MesadApp no Railway (backend + web)

Para quem já tem o backend e o Postgres no Railway (projeto do backend em
`positive-peace-production-1c64.up.railway.app`) e quer **colocar o painel Web no ar**.
Os nomes de botões do Railway mudam de tempos em tempos; se algo estiver com outro nome,
procure o equivalente e me avise.

Tempo estimado: 40 a 60 minutos.

## Etapa 0 — Mesclar o código na `main`

1. GitHub → repositório `Mesada-App` → **Pull requests** → PR #1 → confira que as verificações (CI) estão verdes.
2. **Merge pull request**. (Se preferir, mantenha a branch `claude/mesada-app-backend-dqni17` e pule esta etapa:
   é só apontar o Railway para ela nas etapas abaixo. Mas o normal é usar `main`.)

## Etapa 1 — Banco de produção

> Faça **antes** de publicar o backend novo: ele depende das migrations 026, 027 e 028.

### 1.1 Trocar as senhas vazadas (rotação)
As senhas das roles `mesada_app`, `mesada_admin` e do superusuário foram coladas no chat e valem como vazadas.

1. Gere 3 senhas novas (longas, aleatórias) — no computador: `openssl rand -base64 32` (rode 3 vezes).
2. Railway → serviço **Postgres** → aba **Data** (ou **Query**) e rode, trocando os valores:
   ```sql
   ALTER ROLE mesada_app   WITH PASSWORD 'SENHA_NOVA_1';
   ALTER ROLE mesada_admin WITH PASSWORD 'SENHA_NOVA_2';
   ```
   A senha do superusuário (`postgres`) é trocada pela variável `POSTGRES_PASSWORD`/`PGPASSWORD` do próprio serviço
   Postgres no Railway (aba **Variables**) — o Railway reinicia o banco.
3. Anote as senhas num gerenciador de senhas (nunca no chat nem no Git).

### 1.2 Aplicar as migrations 026, 027 e 028
Ainda na aba **Data → Query** do Postgres, do banco `mesada`:

1. Confira o que já foi aplicado:
   ```sql
   SELECT arquivo FROM _migracoes_aplicadas ORDER BY arquivo;
   ```
   Se o último for `025_...`, faltam as três.
2. Abra no GitHub os arquivos `infra/db/migrations/026_pagarme_provider.sql`, `027_dispositivos_push.sql`,
   `028_execucoes_idempotencia.sql`, copie o conteúdo de **um de cada vez**, cole e execute, **nessa ordem**.
3. Depois de cada um, registre:
   ```sql
   INSERT INTO _migracoes_aplicadas (arquivo) VALUES ('026_pagarme_provider.sql');
   ```
   (e o mesmo para 027 e 028, com o nome do arquivo).
4. Se alguma der erro, **pare** e me mande o texto do erro; não rode as seguintes.

Alternativa (se tiver `psql` no computador): `railway connect Postgres` e rode `\i` nos arquivos.

## Etapa 2 — Variáveis do backend

Railway → serviço do **backend** → **Variables**. Confirme/adicione:

| Variável | Valor |
|---|---|
| `ConnectionStrings__MesadaApp` | conexão da role `mesada_app` com a senha NOVA, **com `Pooling=false`** |
| `ConnectionStrings__MesadaAdmin` | conexão da role `mesada_admin` com a senha NOVA |
| `Jwt__Chave` | uma chave **nova**: `openssl rand -base64 48` (isso desloga todo mundo — é esperado) |
| `App__UrlBaseWeb` | (preencha depois da Etapa 3, com o endereço do Web) |
| `Cors__OrigensPermitidas__2` | (idem) |

O formato das connection strings é o mesmo que já estava funcionando; só troque a senha.
Se o banco está no mesmo projeto Railway, use o endereço **interno** (`*.railway.internal`), não o público.

## Etapa 3 — Criar o serviço Web

1. Dentro do **mesmo projeto**: **+ New** → **GitHub Repo** → `Mesada-App`.
2. No novo serviço → **Settings**:
   - **Root Directory**: `web`
   - **Branch**: `main`
   - Builder: **Dockerfile** (ele usa `web/Dockerfile`; se ele não detectar sozinho, informe `Dockerfile`).
3. Aba **Variables** (variáveis de *build*; o Railway as repassa ao Dockerfile):
   - `VITE_API_BASE_URL` = `https://positive-peace-production-1c64.up.railway.app` (sem `/` no final)
   - `VITE_PAGARME_PUBLIC_KEY` = (só quando for ligar a cobrança)
4. **Settings → Networking → Generate Domain** (porta `3000`). Anote o endereço, ex.: `https://mesadapp-web-production.up.railway.app`.
5. Espere o deploy ficar verde (aba **Deployments**). Se a variável `VITE_API_BASE_URL` for mudada depois, é preciso **redeploy**: ela é embutida na hora do build.

## Etapa 4 — Liberar o Web no backend (CORS)

Sem isto o navegador bloqueia as chamadas e o painel mostra "erro de rede".

1. Serviço do **backend** → Variables:
   - `Cors__OrigensPermitidas__2` = `https://<dominio-do-web>` (exatamente como aparece, sem `/` no final)
   - `App__UrlBaseWeb` = o mesmo endereço do Web
2. O Railway reinicia o backend sozinho. Se houver mais de um domínio (ex.: domínio próprio depois), use `__3`, `__4`…

## Etapa 5 — Conferir

1. `https://<backend>/health/ready` → deve responder "Healthy" (confirma também o banco).
2. Abra `https://<dominio-do-web>`:
   - **Criar família** (cadastro de Master) → entra no painel.
   - Cadastrar um filho, criar uma tarefa, gerar um convite em **Controle de Acessos**.
3. `https://<dominio-do-web>/admin/login` → entre com o **Admin Owner**.
   Se a senha do Owner foi trocada ou perdida: rode `infra/db/scripts/criar_administrador_owner.sh`
   (reseta senha e grupo; precisa de acesso ao banco — me peça ajuda se preferir).
4. Abra o painel no celular também (é responsivo).

## Etapa 6 — Segurança final

- [ ] Postgres → **Settings → Networking**: remova o **TCP Proxy / Public Networking**. Daí em diante só o backend alcança o banco.
- [ ] Apague qualquer anotação com as senhas antigas.
- [ ] No Railway → **Settings → Danger/Deploy**: ative *Wait for CI* (se disponível), para não publicar código com testes quebrados.

## Se algo der errado

| Sintoma | Provável causa |
|---|---|
| Painel abre mas todo clique dá "erro de rede" | CORS (Etapa 4) ou `VITE_API_BASE_URL` errada → corrigir e **redeploy** do Web |
| Web não builda | Root Directory não é `web`; ou variável de build ausente |
| Backend 500 em tudo após o deploy | Migrations 026–028 faltando, ou senha de role errada nas connection strings |
| `/health/ready` falha | Connection string errada ou `Pooling=false` ausente |
| Todo mundo deslogado | Esperado após trocar `Jwt__Chave` |
| E-mails com link para `localhost` | `App__UrlBaseWeb` não definida |

Me mande o texto do log (aba **Deployments → View logs**) e o que apareceu na tela.

## Ainda não ligado nesta etapa
E-mail (Resend), fotos de evidência (bucket), cobrança (Pagar.me) e push (Firebase): cada um está em
`infra/deploy/README.md`. O painel funciona sem eles; só esses recursos ficam inoperantes.
