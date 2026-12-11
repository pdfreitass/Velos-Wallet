# Arquitetura

> Leia este arquivo antes de criar código novo, mexer no banco ou adicionar dependência.
> As regras obrigatórias resumidas ficam no [CLAUDE.md](../CLAUDE.md); aqui está o **porquê** e o **mapa**.
> Decisões individuais têm o seu registro em [adr/](adr/).

## Stack

Desde o [ADR 0013](adr/0013-api-aspnet-e-front-react-vite.md) (2026-10-12). Estado real (2026-10-17): **ativa**, com autenticação (spec 001) e contas e categorias (spec 002).

| Camada | Tecnologia | Estado | ADR |
|---|---|---|---|
| API | ASP.NET Core **.NET 10**, Clean Architecture, Controllers | ativo | [0013](adr/0013-api-aspnet-e-front-react-vite.md) |
| Acesso a dados | EF Core + Npgsql, **sem migrations** (só mapeia); SQL interpolado (parametrizado) com `UserDbSession` | ativo | [0013](adr/0013-api-aspnet-e-front-react-vite.md) |
| Validação (API) | FluentValidation na `Application` | ativo | [0013](adr/0013-api-aspnet-e-front-react-vite.md) |
| Testes | xUnit: Domain, Application e integração num **Postgres local** (`scripts/test-db.ps1`), nunca em produção | ativo | [0027](adr/0027-postgres-local-para-testes-de-banco.md) |
| Front | React 19 + **Vite** + TypeScript strict, React Router, TanStack Query | ativo | [0013](adr/0013-api-aspnet-e-front-react-vite.md) |
| Estilo | Tailwind CSS **v4** (CSS-first) | ativo | [0005](adr/0005-tailwind-v4-shadcn-base-ui.md) |
| Componentes | shadcn/ui (`base-nova`) sobre **`@base-ui/react`** + lucide-react | ativo | [0005](adr/0005-tailwind-v4-shadcn-base-ui.md) |
| Validação (front) | Zod + React Hook Form (só experiência do usuário) | ativo | — |
| Datas | date-fns 4 com `ptBR` (front) · `DateOnly` (C#) | — | — |
| Gráficos | Recharts | planejado (Etapa 6) | — |
| Banco e Auth | Supabase (Postgres 17, Auth, RLS), **chamado só pela API** | ativo | [0002](adr/0002-supabase-ssr-rls.md), [0013](adr/0013-api-aspnet-e-front-react-vite.md) |
| CLI do banco | `supabase` (devDependency do `package.json` da raiz) | instalado | [0012](adr/0012-migrations-via-supabase-cli.md) |
| Deploy | Um app só (API serve o SPA), em Docker atrás do Caddy, numa VPS da Hostinger em Campinas (SP) | ativo desde 2026-12-10 | [0013](adr/0013-api-aspnet-e-front-react-vite.md) |

## Estrutura de pastas

Alvo da Revisão 2 (detalhes por arquivo no [plano da spec 001](specs/001-autenticacao/plan.md#estrutura)).

```
api/
  Velos.slnx
  Directory.Build.props      # net10.0, Nullable, TreatWarningsAsErrors
  src/
    Velos.Domain/            # regras puras; não referencia nenhum outro projeto
    Velos.Application/       # casos de uso, interfaces (Abstractions/), validators, Result
    Velos.Infrastructure/    # Supabase (GoTrue REST), Persistence (EF Core, UserDbSession)
    Velos.Api/               # Controllers, cookies de sessão, Program.cs; serve o SPA (wwwroot)
  tests/                     # Velos.Domain.Tests, Velos.Application.Tests, Velos.Infrastructure.IntegrationTests
web/src/
  pages/                     # uma por rota, carregadas em lazy() pelo router.tsx
  features/                  # auth, app-shell (AppLayout/AppNav), accounts, categories (api.ts, types.ts, telas), landing, showcase
  components/ui/             # shadcn sobre @base-ui/react
  components/shared/         # MoneyInput, CategoryBadge, FormField, FormAlert, FormPageShell, LoadError…
  lib/                       # api (client, errors), auth (rotas), utils (currency, date), validations (Zod)
web/e2e/                     # E2E com Playwright ([ADR 0022](adr/0022-testes-e2e-com-playwright.md)): projeto `readonly` (PWA, roda no CI) e `probe` (entra numa conta fixa de sonda na produção, com `E2E_EMAIL`/`E2E_PASSWORD`; sob demanda)
  playwright.config.ts       # base = https://veloswallet.com.br (E2E_BASE_URL para outra origem)
supabase/
  migrations/                # 0001–0010 aplicadas
  templates/                 # modelos de email (T18)
public/brand/ → web/public/brand/
docs/                        # esta documentação (SDD)
```

Dependências entre projetos **só para dentro**: `Api → Application, Infrastructure`; `Infrastructure → Application`; `Application → Domain`.

## Fluxo de dados

### Leitura

```
Página React (web/src/pages) ── useQuery ──► GET /api/<recurso>  (cookie httpOnly)
  └─ Controller ([Authorize] implícito pela FallbackPolicy)
       └─ handler da Application (filtra pelo usuário do IUserContext)
            └─ Infrastructure: UserDbSession abre transação
                 set role authenticated + request.jwt.claims  ← a RLS vale
                 └─ SELECT em tabela ou VIEW (somas no SQL)
                      └─ long (centavos) / DateOnly → JSON
  └─ formatCurrency() só na hora de exibir
```

- Somas e agregações **sempre no SQL** (views). As views já fazem cast para `bigint`.

### Escrita

```
Formulário React (RHF + zodResolver)  ── useMutation ──► POST/PUT/DELETE /api/<recurso>
  (header X-Velos-Csrf: 1)
  └─ Controller → handler da Application
       └─ FluentValidation DE NOVO (o front não é confiável)
            └─ UserDbSession → insert/update sob RLS + constraints do banco
  └─ ProblemDetails com `code` em caso de erro; o front invalida as queries afetadas
```

### Sessão

1. Login, cadastro, Google e links de email passam **pela API**, que chama o Supabase Auth (REST) com a chave publicável guardada só no servidor.
2. A API grava `__Host-velos_at` (access token) e `__Secure-velos_rt` (refresh token, Path `/api`) em cookies `httpOnly; Secure; SameSite=Lax`. Os cookies de fluxo também têm prefixo (`__Host-velos_pkce`, `__Host-velos_oauth`, `__Host-velos_signup`, `__Secure-velos_pw_reset`). Na transição, a API ainda lê o refresh token sem prefixo (até 2027-01-11; o access token antigo nunca) e apaga os nomes antigos ([ADR 0029](adr/0029-captcha-opcional-e-cookies-com-prefixo.md)). Pedidos simultâneos com o mesmo refresh token partilham uma só renovação (`RefreshCoalescer`). **Sair** revoga a sessão mesmo com o access token vencido: renova e revoga com o novo. Acima de 20 por minuto por IP, só não revoga no Supabase; os cookies saem sempre.
3. Em toda request, o `TokenRefreshMiddleware` renova o token perto de vencer, e o `JwtBearer` valida o access token pela **chave pública ES256** do projeto (OpenID Discovery).
4. Toda rota da API é privada por padrão (`FallbackPolicy`, [ADR 0015](adr/0015-rotas-privadas-por-padrao.md)). No front, `RequireAuth` só melhora a experiência (redireciona para `/entrar?next=`).
5. Login por senha passa pelo bloqueio de tentativas ([ADR 0014](adr/0014-bloqueio-de-tentativas-de-login.md)): a tentativa é **reservada** no banco (`reserve_login_attempt`) antes de chamar o Supabase.
6. As rotas de autenticação têm **limite por IP** na própria API (`RateLimitingSetup`): o Supabase, chamado servidor a servidor, só enxerga o IP da API. As **tentativas de renovar a sessão** também (30/min por IP, dentro do `TokenRefreshMiddleware`), e um refresh recusado com 4xx apaga os cookies ([LICOES L27](LICOES.md)). Toda rota `/api` tem ainda um **teto geral de 300/min** por pessoa (ou por IP, sem sessão); o `UseRateLimiter` fica entre a autenticação e a autorização para contar também as requests anônimas.
7. Os endereços de volta do Google e do email vêm de `App:PublicOrigin`, **nunca** do `Host` da request. Toda resposta, **inclusive os erros 4xx e 500**, leva:
   - `X-Frame-Options: DENY` e `frame-ancestors 'none'`;
   - `nosniff`, `Referrer-Policy`, `Permissions-Policy`, `Cross-Origin-Opener-Policy` e `Cross-Origin-Resource-Policy`;
   - HSTS de 1 ano com `includeSubDomains`, fora de Development.

   O Kestrel não manda `Server` e recusa corpo acima de 64 KB.
8. **CAPTCHA (opcional):** com `Captcha:TurnstileSiteKey`, o front mostra o Turnstile, e a API repassa o token ao GoTrue, que o confere com o segredo guardado no Supabase. Sem a chave, fica desligado. A ordem para ligar está na [spec 021](specs/021-endurecimento-seguranca/spec.md) (RN6). CAPTCHA recusado não conta como tentativa do bloqueio (RN8).

### Banco: privilégios e limites ([ADR 0028](adr/0028-privilegios-minimos-e-regras-no-banco.md))

- **Toda tabela nova precisa de `grant` explícito na própria migration:** a `0021` revogou os *default privileges* do Supabase. `anon` não tem acesso a nada; `authenticated` não tem TRUNCATE, REFERENCES nem TRIGGER.
- O bloqueio de login corre como o papel `velos_lockout` (`UserDbSession.AsLockoutAsync`); o agendador, como `velos_jobs`; encerrar a conta, como `velos_account_closer` com o `session_id` da sessão (`AsAccountCloserAsync`); o resto, como `authenticated` com o `sub` da sessão.
- **Regras no banco** (`0022`): faixas e tamanhos por CHECK, tipo da conta imutável, parcela só em cartão, host do push numa lista.
- **Cotas por pessoa** (`0023`): 50 contas, 200 categorias e 100 metas; 5 000 lançamentos e 1 000 aportes por 24 h. Excedeu, a API responde 409 `limit_reached`.
- **Erros do Postgres na API** (`StoreGuard`): classe 22 → 400, `23505` → 409, `54000` → 409, conexão → 503.
- `POST /api/transactions` aceita `Idempotency-Key` (UUID): repetir o envio devolve o mesmo lançamento; a mesma chave com outro conteúdo dá 409 `idempotency_mismatch`.

## Supabase

| | |
|---|---|
| Projeto | `veloswallet` — ref `khvottmyspapwsdeqqnm` |
| Região | **sa-east-1 (São Paulo)** — [ADR 0003](adr/0003-regiao-sa-east-1.md) |
| Postgres | 17 |
| Plano | Free (limite de 2 projetos ativos por organização) |
| Vínculo local | `npx supabase link --project-ref khvottmyspapwsdeqqnm` (grava em `supabase/.temp/`, fora do git) |
| Data API (PostgREST, `/rest/v1`) | **Desligada** desde 2026-10-15: desde o [ADR 0013](adr/0013-api-aspnet-e-front-react-vite.md) só a API acessa o banco, direto no Postgres. **A conferir no painel (P1 da spec 021):** em 2026-12-11 o `/rest/v1` respondia `503 PGRST002` (cache do esquema), que parece PostgREST ligado e quebrado, não desligado. Mesmo ligada, nenhuma função de risco está em `authenticated`/`anon` (0020, 0024) |

### Enums

- `account_type`: `checking` · `savings` · `cash` · `credit_card`
- `transaction_type`: `income` · `expense` · `transfer` (um só enum para categorias e transações, para a FK composta funcionar)

### Tabelas

Todas em `public`, todas com RLS ligada. Valores de dinheiro em `bigint` de **centavos**.

| Tabela | Colunas principais | Regras no banco |
|---|---|---|
| `profiles` | `id` (= `auth.users.id`), `name`, `currency` (default `BRL`) | Criada pelo trigger `handle_new_user`. Sem policy de DELETE: morre em cascata com o usuário. |
| `accounts` | `user_id`, `name`, `type`, `initial_balance_cents` | Saldo inicial com sinal: cartão ≤ 0 (dívida), conta corrente qualquer sinal (cheque especial, `0009`), poupança e dinheiro ≥ 0. Nome de 1 a 40 caracteres (check no banco). `UNIQUE (id, user_id)` para FKs compostas. |
| `categories` | `user_id`, `name`, `type`, `color` (`#RRGGBB`), `icon` (nome lucide) | `type <> 'transfer'`. `UNIQUE (id, type)` e `UNIQUE (user_id, name, type)`. |
| `transactions` | `user_id`, `account_id`, `category_id?`, `type`, `amount_cents`, `description?`, `date`, `transfer_account_id?` | `amount_cents > 0`. Descrição até 100 caracteres (`0011`). FK `(category_id, type)` impede despesa em categoria de receita. FKs `(account_id, user_id)` impedem usar conta alheia. CHECK de forma da transferência. |
| `goals` | `user_id`, `name`, `target_cents`, `deadline?` | `target_cents > 0`. Não guarda progresso. |
| `goal_contributions` | `user_id`, `goal_id`, `amount_cents`, `date` | `amount_cents > 0`. ⚠️ **Sem `updated_at`** (ver [ROADMAP](ROADMAP.md#pendências-técnicas)). |

Índices: `user_id` em todas, `(user_id, date desc)` em `transactions`, e índices nas FKs de conta/categoria/meta.

### Views

Todas com **`security_invoker = on`**: sem isso a view rodaria com as permissões do dono e **ignoraria a RLS**, devolvendo dados de todos os usuários.

| View | Devolve |
|---|---|
| `account_balances` | `balance_cents` = saldo inicial + receitas − despesas − transferências de saída + transferências de entrada |
| `monthly_summary` | `income_cents` e `expense_cents` por `user_id` e `month`, **excluindo transferências** |
| `category_spending` | `expense_cents` por `user_id`, `month` e `category_id` (nulo = "Sem categoria"); só despesas (`0012`, dashboard) |
| `goal_progress` | `current_cents` = soma dos aportes de cada meta |

O "saldo total" do app soma apenas contas `checking`/`savings`/`cash`. O cartão de crédito aparece em card separado ([ADR 0007](adr/0007-transferencia-registro-unico-e-cartao.md)).

### RLS

- 23 policies: 3 em `profiles` (select/insert/update) + 4 × 5 nas demais (select/insert/update/delete).
- Sempre **por comando** e com `(select auth.uid())` em subquery, para o planner avaliar uma vez por statement.
- Policies de UPDATE têm `USING` **e** `WITH CHECK`, o que impede "doar" uma linha a outro usuário.
- Todas `to authenticated`: o papel `anon` não lê nada (verificado: a chave publicável sem sessão recebe `[]`).

### Triggers e funções

| Função | Quando | O que faz |
|---|---|---|
| `set_updated_at()` | `BEFORE UPDATE` em profiles, accounts, categories, transactions, goals | `updated_at = now()` |
| `handle_new_user()` | `AFTER INSERT` em `auth.users` | Cria o `profile` (nome vindo de `full_name` → `name` → parte do email → "Você") e as **10 categorias padrão** |
| `reserve_login_attempt(email)` | Antes de todo login por senha (como `velos_lockout`, 0020) | Conta a tentativa com a linha travada e diz se está liberada (0008). Guarda só o sha256 do email em `login_attempts` |
| `release_login_attempt(email)` | Quando o GoTrue recusa o CAPTCHA (como `velos_lockout`) | Devolve a tentativa: nenhuma senha foi testada (0020, RN8 da spec 021) |
| `clear_my_login_failures()` | Depois de login certo ou senha redefinida (como `authenticated`) | Zera só o registro do email do próprio JWT (0005) |
| `delete_my_account()` | `DELETE /api/me`, depois de a senha ser reconferida (como `velos_account_closer`) | Exige o `session_id` de uma sessão viva do mesmo usuário. Apaga `auth.users`, os refresh tokens, o `flow_state` e o registro de tentativas de `auth.uid()`; o resto cai em cascata. Sem parâmetro: só alcança quem chama (0024, [ADR 0030](adr/0030-excluir-conta-de-usuario.md)) |

Categorias padrão — despesa: Alimentação, Moradia, Transporte, Saúde, Lazer, Educação, Outros · receita: Salário, Freelance, Outros.

Todas as funções usam `set search_path = ''` e nomes totalmente qualificados (proteção contra sequestro de `search_path` em `SECURITY DEFINER`).

### Auth

- Email/senha (**sem confirmação por enquanto**, Revisão 1 da spec 001; a opção *Confirm email* estava ligada por engano e foi desligada em 2026-10-15) + **Google OAuth** (PKCE feito pela API).
- Assinatura dos JWT: **ES256** (chave assimétrica), validada pela API sem segredo.
- *Site URL* e *Redirect URLs*: `http://localhost:3000` / `http://localhost:3000/**`. O domínio de produção entra antes do deploy.
- Role de login da API: `velos_api` (`noinherit`, sem `bypassrls`), migration `0007`. Assume só `authenticated`, `velos_jobs` (0017), `velos_lockout` (0020) e `velos_account_closer` (0024); o `anon` saiu na `0021`.

## Dinheiro, datas e tema

| Assunto | Onde | Regra |
|---|---|---|
| Dinheiro no C# | `long` em centavos | Nunca `decimal`/`double` para guardar; sinal vem do `type` |
| Formatar valor | `web/src/lib/utils/currency.ts#formatCurrency` | `123456` → `R$ 1.234,56` |
| Valor com sinal | `formatSignedCurrency(cents, "in" \| "out")` | O sinal vem do tipo, nunca do número |
| Ler input | `parseCurrencyInput` | Usa só os dígitos, sem float |
| Data no C# | `DateOnly` ↔ `"yyyy-MM-dd"` no JSON | — |
| Data no front | `web/src/lib/utils/date.ts#parseDbDate` / `toDbDate` | `parseISO` (hora local), **nunca** `new Date("yyyy-MM-dd")` |
| Tema | `web/index.html` (script inline) + `ThemeToggle` | Classe `.dark` no `<html>`, escolha em `localStorage["theme"]` ([ADR 0009](adr/0009-tema-sem-biblioteca.md)) |

## Identidade visual (tokens)

Definidos em `web/src/styles/globals.css` (vindos do antigo `src/app/globals.css`), com o contraste medido em comentário ao lado de cada token. **O arquivo é a fonte de verdade**: os valores da tabela abaixo são da Etapa 1 e alguns já mudaram (fundo claro `#ECF1EA`, receita `#197A50`, despesa `#C1393E` / `#F08084`).

As **12 cores das categorias** (`--category-*`) têm um tom por tema, com o ícone ≥ 3:1 contra o card, o fundo e o círculo de 15% do `CategoryBadge`. O banco guarda o hex canônico; o front traduz com `categoryColorVar` (`features/categories/catalog.ts`), espelho do `CategoryCatalog` do C#.

| Token | Claro | Escuro |
|---|---|---|
| `--background` | `#F4F7F2` | `#0A2E24` |
| `--foreground` | `#0A2E24` (13,60:1) | `#F4F7F2` (13,60:1) |
| `--income` | `#1C7F54` (4,61:1) | `#2ED38C` (7,57:1) |
| `--expense` | `#CA3F44` (4,51:1) | `#E96368` (4,51:1) |

## Integrações

| Serviço | Uso | Estado |
|---|---|---|
| Supabase | Banco, Auth, RLS | ✅ ativo (sa-east-1) |
| GitHub | `pdfreitass/Velos-Wallet`, PRs para `main` | ✅ ativo |
| Host do app | API + SPA num processo só | ✅ VPS Hostinger (Campinas, SP), contêiner só leitura, sem capacidades |
| Google Cloud | OAuth client para login com Google | ✅ ativo (C4/C5 em 2026-10-15; app em modo *Teste*, só usuários de teste) |

## Configuração e segredos

O front **não tem variáveis de ambiente com chaves**: ele só fala com a API, na mesma origem.

| Chave (API) | Onde | Observação |
|---|---|---|
| `Supabase:Url` | `appsettings.json` | `https://khvottmyspapwsdeqqnm.supabase.co` |
| `Supabase:PublishableKey` | `appsettings.json` | Chave **publicável** (`sb_publishable_…`): não é secreta, mas também não vai para o navegador |
| `App:PublicOrigin` | `appsettings.Development.json` (dev) / variável `App__PublicOrigin` (prod) | `http://localhost:3000`; base dos endereços de volta do Google e do email. A API não sobe sem ela |
| `ConnectionStrings:Velos` | **`dotnet user-secrets`** (dev) / variável de ambiente do host (prod) | Usuário `velos_api`, pooler de sessão. **Nunca** em arquivo versionado |

A **secret key** (`sb_secret_…`) e o `service_role` **não são usados** e nunca podem aparecer em código, commit, chat ou issue.
