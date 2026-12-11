# ADR 0030 — Encerrar a conta por função `security definer`, com a senha como prova

- **Status:** Aceita
- **Data:** 2026-12-11
- **Etapa:** [Spec 014](../specs/014-lgpd-privacidade-e-termos/spec.md) (LGPD), achado VW-40 da
  auditoria de 2026-12-11

> O plano da spec 014 reservava o número 0024 para esta decisão; ele foi usado antes pela ADR de
> parcelas. Esta é a mesma decisão, com o número livre.

## Contexto

A LGPD dá ao titular o direito de eliminar os próprios dados (art. 18, VI), e o Marco Civil, o de
pedir a exclusão definitiva ao fim da relação (art. 7º, X). O app não tinha caminho nenhum para
isso: quem pedisse dependia de alguém apagar no banco à mão.

Apagar o usuário exige tirar a linha de `auth.users`, que não é do usuário: é do GoTrue. Os dois
caminhos possíveis:

1. a API chama o endpoint de admin do GoTrue com a `service_role`;
2. uma função no banco, `security definer`, que só alcança quem chama.

A regra do projeto proíbe a `service_role` na API: com ela, a API poderia apagar **qualquer**
usuário, e um bug ou um vazamento viraria exclusão em massa.

## Decisão

1. **Função `public.delete_my_account()`** (migration 0024):
   - sem parâmetro: não existe "apagar o usuário X", só "apagar a mim";
   - o id vem de `auth.uid()`, isto é, do JWT que a API já validou e pôs na transação
     (`UserDbSession`);
   - `security definer`, com `set search_path = ''` e nomes qualificados;
   - EXECUTE só para o papel **`velos_account_closer`** (nologin, noinherit), no molde do
     `velos_lockout` (ADR 0028). A API o assume só aqui. `authenticated` não executa: é o papel do
     Data API (PostgREST) e de todo store da API, então nem um access token pelo
     `/rest/v1/rpc`, nem uma injeção SQL num store, chegam à função. Também nada para PUBLIC,
     `anon`, `service_role` nem os outros `velos_*`.
2. **Sessão viva, ou erro 42501.** A função exige o claim `session_id` e que essa sessão exista em
   `auth.sessions` e seja do mesmo `sub`. Forjar só o `sub` nos claims não basta.
3. **`auth.refresh_tokens`, `auth.flow_state` e `login_attempts` apagados à mão.** Os três não
   têm FK para `auth.users` (conferido no catálogo de produção em 2026-12-11): o `user_id` de
   `refresh_tokens` é texto; o `flow_state` é o PKCE do login com Google e pode guardar tokens do
   provedor; `login_attempts` guarda só o hash do email e é achado pelo mesmo `login_email_hash`
   do bloqueio. O resto cai pelas FKs `on delete cascade`, conferidas em produção em
   2026-12-11: profiles, accounts, categories, transactions, goals, goal_contributions,
   push_subscriptions, reminder_settings, e no `auth` identities, sessions, one_time_tokens,
   mfa_*, oauth_* e webauthn_*.
4. **A prova de que é a pessoa é a senha**, conferida pelo **mesmo** `SignInHandler` do login. O
   bloqueio por email (ADR 0014), o CAPTCHA (ADR 0029) e a falha fechada valem aqui também. Assim,
   uma sessão roubada não vira jeito de adivinhar a senha sem limite. A sessão devolvida tem de
   ser do mesmo usuário do JWT.
5. **Depois de apagar**, a API limpa todos os cookies (sessão e fluxos), e o front limpa o cache
   e para de esperar notificações. Se o apagar falhar (ou a sessão de prova for de outra pessoa),
   a sessão aberta só para conferir a senha é revogada (escopo local).

**A garantia, na frase exata:** a função só apaga quem chama, desde que só a API escreva os
claims e tenha a sessão viva dessa pessoa. Quem tivesse a credencial do `velos_api` ainda
precisaria do id de uma sessão viva da vítima.
6. **Contas só com Google, sem senha.** O caminho é criar uma senha em "Esqueci minha senha" e
   voltar. Se não der certo, a pessoa pede pelo canal do titular, com resposta em até 15 dias
   (art. 19, II). O texto da tela e da política diz os dois. A T4-bis (provar que o GoTrue manda
   o link de recuperação para conta criada pelo Google) **ainda não foi feita**: precisa de uma
   conta Google de sonda e é tarefa do Pedro.

## O que sobra, e por quê (art. 16)

- **Cópias de segurança cifradas**, por até 90 dias: limite técnico, declarado na política.
- **`auth.audit_log_entries`**: estava vazia em produção em 2026-12-11 (o GoTrue registra nos logs
  do Supabase, não nessa tabela). Os logs técnicos ficam pelo prazo de retenção do Supabase.
- **JWT já emitido para outro aparelho**: continua válido até expirar (no máximo 1 hora). Não é
  renovado (as sessões e os refresh tokens sumiram) e não alcança dado nenhum (a RLS filtra por
  um id que não tem mais linha).

## Consequências

- É a primeira função do projeto que escreve no schema `auth`. Revisão `security` obrigatória a
  cada mudança nela.
- O teste `The_exported_columns_are_a_decision_not_an_accident` fixa as colunas que a exportação
  leva (cada tabela inteira): coluna nova obriga a decidir se ela sai para o titular.
- A exportação tem teto (50 000 movimentações) e roda uma por vez na API (`RateLimitingSetup.Export`):
  a cota da 0023 permitiria encher a memória do contêiner (512 MB).
- Se o Supabase mudar o schema `auth` (por exemplo, `refresh_tokens.user_id` virar uuid), a
  função quebra **fechada**: dá erro e não apaga nada. O teste de banco
  (`Closing_the_account_erases_only_the_caller`) pega isso antes do deploy.

## O que invalidaria a decisão

- O Supabase passar a recusar `delete` em `auth.users` vindo do `postgres`. O caminho seria uma
  Edge Function com a `service_role`, isolada da API.
- O app ganhar empresa, plano pago ou nota fiscal: aí pode existir dado com guarda obrigatória
  (fiscal), e a exclusão passa a ter exceções declaradas.

## Alternativa descartada

**A `service_role` na API**: um único segredo dá poder sobre todos os usuários, e a regra do
projeto é que a API nunca o tenha.

**O ticket de reautenticação**, no molde do `velos_pw_reset`, fica como evolução natural se o passo
a mais das contas só-Google incomodar.
