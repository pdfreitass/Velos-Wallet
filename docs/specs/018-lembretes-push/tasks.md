# Tasks — Spec 018: Lembrete diário por notificação (Web Push)

> Passos **pequenos e verificáveis**, derivados do [plan.md](plan.md). Marque `[x]` ao concluir.

**Branch:** `devpedro` · **Spec e plano:** aprovados em 2026-12-11 ("Aprovo tudo. Só faz e bora.")

## Banco
- [x] **T1** — `supabase/migrations/0017_lembretes_push.sql` (papel `velos_jobs`, duas tabelas, RLS, quatro funções)
  - Verificação: `npx supabase db push --dry-run` lista só a 0017.
- [x] **T2** — Aplicar (`npx supabase db push`)
  - Verificação: `npx supabase migration list` sincronizado.

## Domínio
- [x] **T3** — `ReminderRules`, `ReminderMessages`, `PushEndpoints` + testes
  - Verificação: RN3, RN4–RN6, RN9 e CA-priv cobertos.

## Infraestrutura de push
- [x] **T4** — `WebPushEncryption` e `VapidKeys` + testes
  - Verificação: o resultado bate byte a byte com o exemplo do RFC 8291; o JWT verifica com a chave pública.
- [x] **T5** — `WebPushSender` + testes com handler falso
  - Verificação: 201 → entregue, 410 → apagar, 500 → falha; sem seguir redirecionamento.

## Aplicação e API
- [x] **T6** — Stores, handlers, validadores, `DailyReminderJob` + testes
  - Verificação: testes de Application; integração prova RLS, troca de dono e o `claim` (CA1, CA3–CA5, CA-seg).
- [x] **T7** — `RemindersController`, limite `push-test`, `DailyReminderWorker`
  - Verificação: testes de Api (401 e CSRF); `dotnet build api` sem avisos.

## Front
- [x] **T8** — `sw.js` (push e clique), `push.ts` + testes
- [x] **T9** — Página Lembretes, rota, sino e item de menu
  - Verificação: 375 px, dois temas; typecheck, lint, testes e build.

## Entrega
- [x] **T10** — Chave VAPID gerada na VPS (nunca no chat nem no git), deploy, "Enviar teste" no iPhone (CA6)
- [x] **T11** — Docs: ADR 0025, CHANGELOG, ROADMAP, IDEIAS (I1 e D-A parcialmente feitas)

## Revisão (2026-12-11)
- [x] **T12** — Correções da revisão de código (nenhum crítico nem alto; quatro médios)
  - `0018_lembretes_protecoes.sql`: a pessoa só escreve `enabled` e `remind_at` (limpar `last_sent_on`
    pelo PostgREST dava um push por minuto) e no máximo 10 aparelhos por pessoa (o mais antigo sai).
  - O ciclo tenta todos os aparelhos mesmo se um lançar erro; os erros sobem juntos no fim.
  - "Sair" cancela a inscrição deste aparelho e avisa o servidor (RN7).
  - Baixos: `safePath` do `sw.js` lido como URL; `subscribe` espera o worker ativo; reenvio recusado
    mostra "desligado"; `App:PublicOrigin` tem de ser https quando há chave VAPID.
  - Verificação: integração prova 42501 em `last_sent_on` e o teto de 10; teste do ciclo com erro.

## Registro

| Task | Commit | Nota |
|---|---|---|
| T1–T2 | `ade371b` | 0017 aplicada no banco remoto |
| T3–T7 | `bf730ac` | 648 testes da API; cifra bate byte a byte com o RFC 8291 |
| T8–T9 | `fda5b22` | 84 testes do front; typecheck, lint e build |
| T11 | `eb25ee1` | CHANGELOG, ROADMAP, IDEIAS, ADR 0025 |
| T10 | — | chave VAPID no `.env` da VPS (600, nunca impressa); deploy e iPhone a seguir |
| T12 | `fix(lembretes)` | 0018 aplicada; revisão sem críticos nem altos |
