# Tasks — Spec 018: Lembrete diário por notificação (Web Push)

> Passos **pequenos e verificáveis**, derivados do [plan.md](plan.md). Marque `[x]` ao concluir.

**Branch:** `devpedro` · **Spec e plano:** aprovados em 2026-12-11 ("Aprovo tudo. Só faz e bora.")

## Banco
- [ ] **T1** — `supabase/migrations/0017_lembretes_push.sql` (papel `velos_jobs`, duas tabelas, RLS, quatro funções)
  - Verificação: `npx supabase db push --dry-run` lista só a 0017.
- [ ] **T2** — Aplicar (`npx supabase db push`)
  - Verificação: `npx supabase migration list` sincronizado.

## Domínio
- [ ] **T3** — `ReminderRules`, `ReminderMessages`, `PushEndpoints` + testes
  - Verificação: RN3, RN4–RN6, RN9 e CA-priv cobertos.

## Infraestrutura de push
- [ ] **T4** — `WebPushEncryption` e `VapidToken` + testes
  - Verificação: o resultado bate byte a byte com o exemplo do RFC 8291; o JWT verifica com a chave pública.
- [ ] **T5** — `WebPushSender` + testes com handler falso
  - Verificação: 201 → entregue, 410 → apagar, 500 → falha; sem seguir redirecionamento.

## Aplicação e API
- [ ] **T6** — Stores, handlers, validadores, `DailyReminderJob` + testes
  - Verificação: testes de Application; integração prova RLS, troca de dono e o `claim` (CA1, CA3–CA5, CA-seg).
- [ ] **T7** — `RemindersController`, limite `push-test`, `DailyReminderWorker`
  - Verificação: testes de Api (401 e CSRF); `dotnet build api` sem avisos.

## Front
- [ ] **T8** — `sw.js` (push e clique), `push.ts` + testes
- [ ] **T9** — Página Lembretes, rota, sino e item de menu
  - Verificação: 375 px, dois temas; typecheck, lint, testes e build.

## Entrega
- [ ] **T10** — Chave VAPID gerada na VPS (nunca no chat nem no git), deploy, "Enviar teste" no iPhone (CA6)
- [ ] **T11** — Docs: ADR 0025, CHANGELOG, ROADMAP, IDEIAS (I1 e D-A parcialmente feitas)

## Registro

| Task | Commit | Nota |
|---|---|---|
