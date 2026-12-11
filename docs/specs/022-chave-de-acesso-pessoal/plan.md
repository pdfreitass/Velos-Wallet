# Plano técnico — Spec 022: Chave de acesso pessoal

> **COMO** implementar a [spec](spec.md). Decisão registrada no [ADR 0031](../../adr/0031-chave-de-acesso-pessoal.md).

## Resumo da abordagem

Um segundo esquema de autenticação (`VelosPat`) convive com o JWT do cookie. Um *policy scheme*
escolhe entre os dois pelo cabeçalho `Authorization`. A chave vira um `ClaimsPrincipal` com o mesmo
`sub` e o mesmo `email` do JWT, então `IUserContext`, `UserDbSession` e a RLS funcionam sem mudança.

Duas barreiras fecham o resto:
- **Na API**, um portão (`PersonalAccessTokenGate`) depois da autenticação: pedido com chave ou é
  válido e cai numa ação marcada com `[AllowPersonalAccessToken]`, ou é recusado.
- **No banco**, criar e resolver chaves só por funções `security definer`, em dois papéis próprios,
  no molde do `velos_lockout` (0020) e do `velos_account_closer` (0024).

## Banco de dados — migration `0025_chaves_de_acesso.sql`

**Tabela `public.personal_access_tokens`:**

| Coluna | Tipo | Regras |
|---|---|---|
| `id` | `uuid` PK | `gen_random_uuid()` |
| `user_id` | `uuid` | FK `auth.users`, `on delete cascade` (encerrar a conta apaga as chaves) |
| `name` | `text` | `length(trim(name)) > 0 and length(name) <= 40` (L55) |
| `token_hash` | `bytea` unique | `octet_length = 32` (SHA-256) |
| `last_four` | `text` | `length = 4` |
| `expires_at` | `timestamptz` not null | validade obrigatória (RN3) |
| `revoked_at`, `last_used_at` | `timestamptz` | nulos até acontecer |
| `created_at`, `updated_at` | `timestamptz` | trigger `set_updated_at` |

Índice em `user_id`. RLS ligada.

**O que `authenticated` pode:**
- `SELECT` só nas colunas sem o hash (grant por coluna), com policy `user_id = (select auth.uid())`.
- `UPDATE` só da coluna `revoked_at`, com a policy:
  - `using`: a linha é minha e `revoked_at is null`;
  - `with check`: `revoked_at is not null`.

  Revogar funciona; "desrevogar" não.
- Nada de `INSERT` nem `DELETE`. Pelo Data API, um access token roubado não cria chave.

**Funções** (`security definer`, `search_path = ''`, EXECUTE só para o papel delas):

- **`resolve_personal_access_token(p_token_hash bytea)`** → `(user_id, email, token_id)`, papel
  `velos_pat_resolver` (nologin, noinherit, assumido antes de haver usuário).
  - Procura a chave ativa pelo hash.
  - Atualiza o `last_used_at` só se ele for nulo ou tiver mais de 1 minuto (RN11).
- **`create_personal_access_token(p_name, p_token_hash, p_last_four, p_expires_at)`** → `uuid`, papel
  `velos_pat_issuer`.
  1. Exige `auth.uid()` e a sessão viva do claim `session_id` em `auth.sessions`, como a 0024.
  2. Confere se a validade está entre 1 e 366 dias.
  3. Trava o usuário com `pg_advisory_xact_lock`.
  4. Apaga as revogadas e vencidas há mais de 30 dias.
  5. Recusa a 6ª ativa (`54000`, hint `personal_access_tokens`) e a 51ª guardada (`54000`, hint
     `personal_access_tokens_stored`). O `StoreGuard` já traduz `54000` + hint em 409 `limit_reached`.

Os dois papéis são concedidos ao `velos_api` com `inherit false, set true`. Nada para `PUBLIC`,
`anon`, `authenticated` nem `service_role`.

## Arquivos

### Domain — `Velos.Domain/AccessKeys/`
- **`AccessKeyFormat`:** gera (`RandomNumberGenerator`, base64url), reconhece o formato (`vw_pat_`
  + 43 caracteres de base64url), calcula o SHA-256 e os 4 últimos caracteres.
- **`AccessKeyRules`:** nome até 40 caracteres, validades 30/90/365, 5 ativas, 50 guardadas.

### Application — `Velos.Application/AccessKeys/`
- **`IAccessKeyStore`:** listar, criar e revogar, como o usuário da sessão.
- **`IAccessKeyResolver`:** resolve o hash e devolve o dono, antes de haver usuário.
- **Handlers e validação:**
  - `CreateAccessKeyHandler` + `CreateAccessKeyValidator` (FluentValidation);
  - `ListAccessKeysHandler`;
  - `RevokeAccessKeyHandler`;
  - `AccessKeyErrors`.
- **`Auth/PasswordProof`:** a conferência de senha do encerramento (spec 014), extraída para ser
  usada nos dois lugares.
  - O `DeleteMyAccountHandler` passa a usá-la, sem mudar o construtor.
  - Ao gerar uma chave, a sessão de prova é **sempre** encerrada (escopo local).

### Infrastructure
- **`AccessKeyStore` e `AccessKeyResolver`:**
  - SQL com parâmetros, como o `MyAccountStore`;
  - criar vai pelo `UserDbSession.AsAccessKeyIssuerAsync`;
  - resolver vai pelo `AsAccessKeyResolverAsync`.
- **`UserDbSession`:** os dois métodos acima. O encerramento e a emissão compartilham o "usuário +
  sessão".
- **`StoreGuard`:** mensagens das duas cotas novas.
- **`MyAccountStore`:** a exportação JSON ganha `chaves_de_acesso` (sem o hash) (RN13).

### Api — `Velos.Api/Auth/AccessKeys/`
- **`PersonalAccessTokenRequest`:** detecta `Authorization: Bearer vw_pat_` (esquema `Bearer` sem
  diferenciar maiúsculas).
- **`PersonalAccessTokenHandler`** (`AuthenticationHandler`). A ordem dos passos é a defesa:
  1. Limite de 120 por minuto por IP, **antes** do banco.
  2. Formato.
  3. SHA-256.
  4. Resolver.
  5. Claims `sub`, `email`, `amr=pat` e `pat_id`.
- **`PersonalAccessTokenGate`** (middleware, depois do `UseRateLimiter`). Para pedido com chave:
  - sem principal da chave → 401 `pat_invalid` (ou 429, se foi o limite por IP);
  - endpoint sem `[AllowPersonalAccessToken]` → 403 `pat_scope_denied`.
- **`AllowPersonalAccessTokenAttribute`:** nas 9 ações da RN4 (editar e excluir movimentações
  ficaram de fora em 2026-12-11).
- **Ajustes nos arquivos atuais:**
  - `AuthenticationSetup`: policy scheme `Velos` como padrão, mais o esquema `VelosPat`;
  - `CsrfHeaderMiddleware` e `TokenRefreshMiddleware`: pulam pedidos com chave;
  - `RateLimitingSetup`: teto geral encadeado com 60 por minuto por chave
    (`PartitionedRateLimiter.CreateChained`) e o limitador por IP das tentativas;
  - `Program.cs`: o portão.
- **`PersonalAccessTokensController`** (`api/personal-access-tokens`):
  - `GET` lista;
  - `POST` gera, com `[EnableRateLimiting(Auth)]`, porque confere senha;
  - `DELETE {id}` revoga.
  - Sem o atributo: a chave nunca alcança essas rotas.

### Front — `web/src/features/access-keys/`
- `api.ts`: queries e mutations.
- Componentes:
  - `AccessKeysSection` (lista e estados);
  - `AccessKeyRow`;
  - `CreateAccessKeyDialog` (formulário e chave gerada);
  - `RevokeAccessKeyDialog`.
- `lib/validations/access-key.ts` (zod) e o teste dele.
- A seção entra no `ProfilePage`.
- Duas frases na política de privacidade.

## Fluxo de dados

```
Assistente ──Authorization: Bearer vw_pat_…──▶ CsrfHeaderMiddleware (pula) ─▶ TokenRefresh (pula)
  ─▶ UseAuthentication: policy scheme → VelosPat → limite por IP → SHA-256
       → resolve_personal_access_token (papel velos_pat_resolver)
  ─▶ UseRateLimiter (300/min da pessoa + 60/min da chave)
  ─▶ PersonalAccessTokenGate (válida? ação marcada?)
  ─▶ UseAuthorization ─▶ controller ─▶ UserDbSession.AsUserAsync (authenticated + sub) ─▶ RLS
```

## Validação

- **Nome:** obrigatório, até 40 caracteres e não só espaços. A mesma regra está na API
  (FluentValidation), no banco (check) e no front (zod).
- **`expiresInDays`:** 30, 90 ou 365.
- **Senha:** obrigatória.

## Dependências novas

Nenhuma. `System.Security.Cryptography` e `System.Threading.RateLimiting` já fazem parte do .NET 10;
no front, `navigator.clipboard`.

## Decisões

Estão no [ADR 0031](../../adr/0031-chave-de-acesso-pessoal.md): o esquema próprio com policy scheme,
o escopo por atributo negado por padrão, a senha para gerar, os papéis do banco e a validade
obrigatória.

## Riscos e armadilhas

- **Deploy (L53):** a migration só **dá** privilégios novos; a API antiga continua funcionando.
  Ordem: `db push` → trocar o contêiner.
- **`[AllowAnonymous]` não abre a chave:** o portão roda antes da autorização e ignora o
  `AllowAnonymous`.
- **O `UseRateLimiter` vem depois da autenticação.** Por isso o limite por IP da chave fica dentro
  do handler; senão, chaves inventadas chegariam ao banco sem limite.
- **O teste `Catalog_has_no_open_doors`** precisa da ACL exata das duas funções novas.

## Como testar

- `scripts/test-db.ps1 -All` (Postgres local no Docker): Domain, Application, Api e integração.
- **Manual (CA1/CA2):** gerar uma chave em `/perfil`, mandar o `curl` da spec, revogar, repetir.
