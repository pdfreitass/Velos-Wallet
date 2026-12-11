# Tasks — Spec 021: endurecimento de segurança

> Marque `[x]` ao concluir. **Branch:** `devpedro`.

- [x] **T1** — Decisões do que não tem volta (ver a [spec](spec.md))
- [x] **T2** — Migrations 0020–0023 + testes no Postgres local
- [x] **T3** — API: erros, sair, renovação, cookies, CAPTCHA, cabeçalhos, limites, idempotência
- [x] **T4** — Front: CAPTCHA opcional, `Idempotency-Key`, mensagens, `security.txt`
- [x] **T5** — Revisões `security` e `qa`; bateria completa (os achados das duas foram corrigidos)
- [x] **T6** — `db push`, commit, push, deploy e conferência em produção (CA2) — 2026-12-11, `7ef8c9f`
- [x] **T7** — VPS: porta, atualizações, SSH, container, Caddy, `.env` antigos — 2026-12-11 (reinício às 04:00 de 12/12)
- [ ] **T8** — Backup em repositório privado: `pdfreitass/velos-backups` e o workflow prontos; falta a chave GPG do Pedro (P7)
- [x] **T9** — GitHub: Actions por SHA, alertas, regra no `main` (ruleset `main protegido`), `SECURITY.md`, auditoria de dependências no CI — 2026-12-11
- [x] **T10** — LGPD: exportar e excluir a conta ([spec 014](../014-lgpd-privacidade-e-termos/tasks.md)) — 2026-12-11; falta a caixa `privacidade@` (P14)
- [ ] **T11** — Em **2027-01-11**: tirar a leitura do `velos_rt` antigo (`SessionCookies.ReadRefreshToken`
  e o `DeleteLegacy`). Quem não abriu o app em 30 dias entra de novo.

## O que só o Pedro pode fazer

Cada item exige uma senha, uma conta ou o painel de um serviço.

| # | O quê | Onde | Achado |
|---|---|---|---|
| P1 | Conferir se o **Data API** (PostgREST) está desligado e desligar | Supabase → Settings → API | T-A1 |
| P2 | Ligar **proteção de senha vazada**, tamanho mínimo e caracteres exigidos | Supabase → Auth → Providers → Email | VW-02 |
| P3 | Rever os **limites do Auth** (e-mails, cadastros e logins por hora) | Supabase → Auth → Rate Limits | VW-06 |
| P4 | **CAPTCHA**, na ordem da RN6: (1) criar o widget no Cloudflare Turnstile para `veloswallet.com.br`; (2) `Captcha__TurnstileSiteKey=<chave pública>` no `.env` da VPS e reiniciar; (3) ligar o CAPTCHA no Supabase com a chave secreta | Cloudflare, VPS, Supabase → Auth → Bot Protection | VW-02, VW-06 |
| P5 | **Prazo máximo de sessão** (*time-box*), se o plano permitir | Supabase → Auth → Sessions | VW-05 |
| P6 | **DMARC, SPF e CAA** | Registro.br → DNS | VW-12 |
| P7 | **Trocar a senha do postgres**, pôr o novo segredo no repositório privado de backup e rodar `select pg_stat_statements_reset();` | Supabase → Database; GitHub | VW-01, VW-42 |
| P8 | Decidir: **apagar os artefatos públicos** de backup | GitHub → Actions | VW-01 |
| P9 | Decidir: **tirar a chave da Anthropic** do `.env` do Velos e revogá-la | VPS, Console da Anthropic | VW-27 |
| P10 | Decidir: **encerrar todas as sessões** (todo mundo entra de novo) | Supabase | VW-01 |
| P11 | Conferir o **2FA** no GitHub, na Hostinger, no Registro.br e no Supabase | Cada painel | VW-29 |
| P12 | Escolher o serviço de **logs por 30 dias** | — | VW-30 |
| P13 | Medir a **enumeração por tempo** quando houver staging | — | VW-36 |
| P14 | Criar a caixa **`privacidade@veloswallet.com.br`** (o domínio não tem MX: hoje o email volta). A política e os termos publicam esse endereço | Registro.br → DNS; provedor de email | VW-40 |
| P15 | Testar o caminho da conta **só-Google**: "Esqueci minha senha" cria a senha e o encerramento funciona (T4-bis da spec 014) | Uma conta Google de sonda | VW-40 |
| P16 | Decidir: apagar as **14 linhas órfãs de `auth.flow_state`** (de usuários já apagados, provavelmente sondas). Daqui para a frente a `0024` apaga junto | Uma migration, com autorização | VW-40 |

## Registro

| Task | Commit | Nota |
|---|---|---|
