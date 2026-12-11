# Plan — Spec 021: endurecimento de segurança

> O **como** da [spec](spec.md). As decisões grandes estão nos ADRs
> [0027](../../adr/0027-postgres-local-para-testes-de-banco.md),
> [0028](../../adr/0028-privilegios-minimos-e-regras-no-banco.md) e
> [0029](../../adr/0029-captcha-opcional-e-cookies-com-prefixo.md).

## Banco (migrations novas; nenhuma aplicada foi editada)

| Migration | O quê |
|---|---|
| `0020_bloqueio_sem_anon.sql` | Papel `velos_lockout` (NOLOGIN, concedido ao `velos_api`). Só ele executa `reserve_login_attempt` e `release_login_attempt` (devolve a tentativa quando o CAPTCHA é recusado). E-mail com mais de 320 caracteres é recusado (`22023`) |
| `0021_privilegios_minimos.sql` | Revoga os *default privileges* do Supabase para `anon`/`authenticated`, inclusive o EXECUTE global de `PUBLIC` em funções novas; todos os grants de `anon`; TRUNCATE/REFERENCES/TRIGGER; o EXECUTE de funções que a API não chama; e o papel `anon` do `velos_api` |
| `0022_limites_e_regras_no_banco.sql` | CHECKs de faixa (valores, datas, textos, cores, ícones, nomes pelo tamanho bruto); tipo da conta imutável; parcela só em despesa no cartão; `reminder_settings` sem DELETE; host do push conferido; `save_push_subscription` não toma o endpoint de outra pessoa; índices nas FKs compostas |
| `0023_cotas_por_usuario.sql` | `enforce_user_quota()` em `before insert`, com *advisory lock* por pessoa e tabela. Totais: 50 contas, 200 categorias, 100 metas. Por 24 h: 5 000 lançamentos e 1 000 aportes. Erro `54000` com a tabela no HINT. `created_at` não muda num UPDATE (senão a janela de 24 h seria contornada) |

### Ordem de deploy (corrigida pela revisão de segurança)

A versão anterior deste plano dizia que a API antiga continuava funcionando depois das migrations.
**Não continua.** Ela chama `reserve_login_attempt` como `anon`, e a `0020` e a `0021` tiram esse
EXECUTE (e a `0021` tira o próprio `anon` do `velos_api`). O código novo, por sua vez, precisa do
`velos_lockout`, que só existe depois da `0020`. Não há ordem em que as duas versões funcionem juntas;
o que dá para fazer é deixar a janela em segundos:

1. Na VPS, `git pull` e `docker compose build` (a API antiga continua no ar).
2. `npx supabase db push` (0020–0023). A partir daqui, o login por senha da API antiga responde 503
   `lockout_unavailable` (falha fechada). O Google e as sessões abertas não são afetados.
3. Logo em seguida, `docker compose up -d`: só troca o contêiner, que já está construído.
4. Conferir `/api/health/ready` = 200, um login por senha e `/api/accounts` sem sessão = 401.

**Voltar a API antiga** depois das migrations exige uma migration nova com:

```sql
grant anon to velos_api with inherit false, set true;
grant execute on function public.reserve_login_attempt(text) to anon;
```

## API

- **Erros** (`StoreGuard`):
  - classe 22 → 400 `validation_failed`;
  - `23505` → 409 `conflict`;
  - `54000` → 409 `limit_reached`, com uma mensagem por tabela.
- **Sair** (`SignOutHandler`): tenta revogar com o token de acesso. Se ele faltar ou o GoTrue
  responder 401 ou 403 (`bad_jwt`, o JWT vencido), renova com o token de renovação e revoga com o
  novo. O limite de 20 por minuto por IP (`SignOutLimiter`) vale só para essas chamadas: acima dele
  não revoga, mas os cookies são apagados sempre.
- **Login** (`SignInHandler`): se o GoTrue responder `captcha_failed`, a tentativa reservada volta
  (`release_login_attempt`). Ele confere o CAPTCHA antes da senha, então nenhuma senha foi testada.
- **Idempotência** (`CreateOnceAsync`): a mesma chave com outra conta, tipo, valor ou data dá 409
  `idempotency_mismatch`, em vez de devolver o lançamento antigo como se fosse este.
- **Renovação** (`RefreshCoalescer`): pedidos simultâneos com o mesmo token de renovação partilham
  uma só chamada ao GoTrue por 10 s. A chave é o SHA-256 do token. Uma falha não fica na memória.
- **Cookies:**
  - `__Host-velos_at`, `__Secure-velos_rt` (Path `/api`), `__Host-velos_pkce`,
    `__Host-velos_oauth`, `__Host-velos_signup`, `__Secure-velos_pw_reset`;
  - na transição, a API lê só o **refresh token** antigo (`velos_rt`), grava os nomes novos e apaga
    os antigos quando vieram no pedido. O access token antigo (`velos_at`) **não** é lido: sem
    prefixo, um subdomínio poderia plantá-lo e fixar uma sessão. A leitura do `velos_rt` sai em
    2027-01-11 (T11).
- **Verifiers do PKCE** (reset, Google, cadastro): só uma troca certa os apaga. Um link de outro
  site, com erro ou código falso, não interrompe o fluxo em andamento; o cookie vence sozinho.
- **CAPTCHA:**
  - `Captcha:TurnstileSiteKey` liga o CAPTCHA;
  - `GET /api/auth/captcha` devolve a chave pública;
  - o token vai ao GoTrue em `gotrue_meta_security.captcha_token`, no formato do código-fonte
    `supabase/auth`;
  - a CSP só abre `challenges.cloudflare.com` quando o CAPTCHA está ligado.
- **Cabeçalhos:**
  - aplicados em `OnStarting`, antes do `UseExceptionHandler`, por isso valem também no 500;
  - adicionados: `Permissions-Policy`, `Cross-Origin-Opener-Policy`, `Cross-Origin-Resource-Policy`;
  - HSTS de 365 dias com `includeSubDomains`;
  - Kestrel sem `Server` e com corpo máximo de 64 KB.
- **Idempotência:**
  - `Idempotency-Key` (UUID) no `POST /api/transactions`;
  - a chave vira o `id` do lançamento;
  - `CreateOnceAsync` serializa com `pg_advisory_xact_lock` e só insere se o id ainda não existe
    para a pessoa;
  - a RLS garante que o id de outra pessoa nunca é lido nem escrito.
- **Importação:**
  - para assim que passa de 500 linhas;
  - valor acima de R$ 1 trilhão é linha inválida;
  - 10 importações por minuto por pessoa.
- **Outros:**
  - ClockSkew de 30 s;
  - o ticket de troca de senha vale 5 min;
  - o verifier PKCE só é consumido com `code`;
  - `/api/health/ready` guarda o resultado por 10 s;
  - os indicadores usam *single-flight* por tipo.

## Front

- `features/auth/captcha.ts` (hook) e `components/Captcha.tsx` (widget):
  - o script do Turnstile é carregado dinamicamente, sem pacote npm novo, e só quando a API devolve
    uma chave;
  - o botão fica desabilitado até o token chegar;
  - o widget é reiniciado depois de cada envio, porque o token vale uma vez.
- `TransactionForm`: um `crypto.randomUUID()` por formulário aberto vai como `Idempotency-Key`.
- `errors.ts`: `captcha_failed`, `limit_reached` e `conflict` mostram a mensagem da API.
- `public/.well-known/security.txt` e `public/robots.txt`.

## VPS e GitHub

- **VPS:**
  - regra `DOCKER-USER` contra a porta 32768, persistida por um serviço systemd;
  - `apt upgrade`, reinício às 04:00 e `unattended-upgrades` com `Automatic-Reboot`;
  - sshd com `X11Forwarding no` e `MaxAuthTries 3`;
  - container com `cap_drop: ALL`, `no-new-privileges`, `pids_limit`, `read_only` e `tmpfs`;
  - Caddy com `-Server` e `request_body max_size`.
- **Backup:**
  - repositório privado novo;
  - `pg_dump` sem os dados das tabelas de sessão do `auth`;
  - cifrado com a chave **pública** GPG do Pedro: o job não guarda nada que decifre;
  - TLS `verify-full`;
  - Actions por SHA.
- **GitHub:**
  - Actions por SHA;
  - só ações do GitHub e as fixadas;
  - alertas e PRs do Dependabot;
  - CodeQL;
  - relato privado de vulnerabilidade;
  - regra no `main`;
  - `SECURITY.md`.

## Alertas e logs (VW-30)

- **Feito:** o `monitor.yml` já avisa quando o site cai.
- **Fica para o Pedro:** escolher onde guardar os logs por 30 dias. Exige conta num serviço externo
  (por exemplo Better Stack ou Grafana Cloud), e a escolha é dele.
