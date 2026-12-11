# Plano técnico — Spec 018: Lembrete diário por notificação (Web Push)

> **COMO** fazer o que a [spec](spec.md) pede. Decisões de arquitetura em
> [ADR 0025](../../adr/0025-agendador-na-api-e-web-push-sem-biblioteca.md).

## Resumo da abordagem

1. O navegador cria uma **inscrição de push** (endereço do serviço + duas chaves) e a API guarda-a.
2. Um **agendador dentro da API** (BackgroundService) acorda a cada minuto e pede ao banco os lembretes
   devidos. O banco **marca o dia como enviado e devolve** quem deve receber, numa única instrução
   (`update … returning`), então dois ciclos nunca pegam a mesma pessoa (RN1).
3. A API cifra a mensagem (RFC 8291), assina o pedido (VAPID, RFC 8292) e faz `POST` no serviço de push
   do aparelho (Apple, Google, Mozilla ou Microsoft). O service worker do app mostra a notificação.

Nada de biblioteca nova: a criptografia usa `ECDiffieHellman`, `ECDsa`, `HMACSHA256` e `AesGcm` do .NET.

## Banco de dados — `supabase/migrations/0017_lembretes_push.sql`

- **Papel `velos_jobs`** (`nologin noinherit nobypassrls`), que o `velos_api` pode assumir (`set true`,
  `inherit false`), como já faz com `anon` e `authenticated` (0007). Só ele executa as funções do agendador.
- **`push_subscriptions`**: `id`, `user_id`, `endpoint` (único, `https://`, até 2048), `p256dh`, `auth`,
  `created_at`, `updated_at`. RLS: `select` e `delete` do próprio dono. **Sem** policy de insert/update:
  gravar passa por `save_push_subscription`, que muda o dono quando o mesmo navegador troca de conta (RN7).
- **`reminder_settings`**: `user_id` (PK), `enabled` (padrão `true`), `remind_at` (`time`, padrão 21:00,
  check 08:00–21:30 de 30 em 30), `last_sent_on` (`date`), `created_at`, `updated_at`. RLS: select,
  insert, update e delete do próprio dono.
- **Funções** (`security definer`, `set search_path = ''`, `revoke` de `public`, `anon`, `authenticated`):
  - `save_push_subscription(endpoint, p256dh, auth)` → `authenticated`; usa `auth.uid()`.
  - `claim_due_reminders(p_now, p_user_id default null)` → `velos_jobs`. Devolve `user_id`, o dia local e o
    número de lançamentos criados no dia (grupos de parcelas contam um). Só quem tem lembrete ligado, hora
    já passada, antes das 22:00, ainda sem envio no dia e com pelo menos um aparelho. `for update skip locked`.
    `p_user_id` restringe a uma pessoa (testes de integração, que rodam no banco real).
  - `reminder_push_targets(p_user_ids uuid[])` → `velos_jobs`.
  - `forget_push_subscription(p_endpoint)` → `velos_jobs` (RN8).

## Domain (puro, com testes)

- `Reminders/ReminderRules`: horas válidas (RN3), padrão 21:00, início do silêncio 22:00.
- `Reminders/ReminderMessages`: escolhe título, texto e destino a partir do dia e do número de lançamentos
  (RN4–RN6). Variação determinística pelo dia do ano. Teste: nenhuma frase contém `R$` ou dígitos de valor.
- `Reminders/PushEndpoints`: aceita só `https`, porta padrão, nome (não IP) dentro de
  `fcm.googleapis.com`, `updates.push.services.mozilla.com`, `*.push.apple.com`, `*.notify.windows.com` (RN9).

## Application

- `IReminderStore` (sessão do usuário): ler e salvar preferências, salvar e apagar aparelho, listar aparelhos.
- `IReminderJobStore` (sessão `velos_jobs`): `ClaimDueAsync`, `TargetsAsync`, `ForgetAsync`.
- `IPushSender`: `IsConfigured`, `PublicKey`, `SendAsync(target, message)` → `Delivered | Gone | Failed`.
- Handlers: `GetReminderSettings`, `SaveReminderSettings`, `SavePushDevice`, `RemovePushDevice`,
  `SendTestPush`. Validadores com as mesmas mensagens do Zod do front.
- `DailyReminderJob.RunOnceAsync(now)`: claim → aparelhos → mensagem → envio → apaga os `Gone`. Falha de um
  aparelho não para os outros.

## Infrastructure

- `Push/WebPushEncryption` (RFC 8291, `aes128gcm`, um registo de 4096). Teste com os valores do Apêndice A.
- `Push/VapidToken` (JWT ES256: `aud` = origem do endpoint, `exp` = agora + 12 h, `sub` = origem pública).
- `Push/WebPushSender`: `HttpClient` nomeado, **sem seguir redirecionamentos**, timeout de 10 s; cabeçalhos
  `TTL: 3600`, `Urgency: normal`, `Content-Encoding: aes128gcm`, `Authorization: vapid t=…, k=…`.
  201/200/202 = entregue; 404/410 = apagar; o resto = falha registada no log (sem o endereço completo).
- Chave privada em `Push:PrivateKey` (DER SEC1 em base64, só no `.env` da VPS); a pública é derivada dela.
  Sem chave, `IsConfigured = false`: a página mostra "indisponível" e o agendador não corre.
- `Persistence/JobDbSession` (assume `velos_jobs`), `ReminderStore`, `ReminderJobStore`.

## API

- `RemindersController` (`api/reminders`): `GET`, `PUT` (preferências), `PUT devices` (salvar aparelho),
  `DELETE devices` (corpo com o endereço), `POST test` (política de limite `push-test`: 5 a cada 15 min
  por pessoa, RN10).
- `Jobs/DailyReminderWorker` (BackgroundService): `PeriodicTimer` de 1 minuto, um escopo por ciclo,
  exceção registada e engolida (o ciclo seguinte tenta de novo). Desligado se `IsConfigured` for falso.

## Front

- `web/public/sw.js`: eventos `push` (mostra sempre a notificação: o Safari revoga a permissão de push
  invisível) e `notificationclick` (foca uma janela aberta e navega, ou abre uma nova; só caminhos `/…`).
- `features/reminders/push.ts`: deteção de suporte, iPhone e modo instalado; `subscribe` e `unsubscribe`;
  conversão base64url. Testes Vitest.
- `features/reminders/api.ts`, `ReminderDeviceCard`, `ReminderPreferencesForm`; `pages/RemindersPage`.
- Rota `/lembretes`; sino no cabeçalho do celular e item "Lembretes" no menu lateral.
- Zod em `lib/validations/reminders.ts` com as mesmas mensagens da API.

## Validação

- Hora fora da lista: "Escolha um horário entre 08:00 e 21:30".
- Endereço de push inválido ou de serviço desconhecido: "Este navegador não é suportado para lembretes".
- Chaves com tamanho errado: a mesma mensagem.

## Dependências novas

Nenhuma. Ver ADR 0025.

## Riscos e armadilhas

- **iPhone:** push só com o app instalado na tela de início (iOS 16.4+), permissão só a partir de um toque,
  e notificação sempre visível. O service worker só é registado no build de produção.
- **Testes de integração no banco real:** o agendador de produção corre a cada minuto. Os testes das funções
  do agendador correm dentro de uma transação desfeita no fim; os do usuário gravam com o lembrete
  **desligado** e limpam tudo no fim.
- **Fuso:** `America/Sao_Paulo` no SQL; o Brasil não tem horário de verão desde 2019, mas o cálculo usa a
  base de fusos do Postgres, então uma mudança futura entra sozinha.
- **Chave privada:** se vazar, troca-se a chave e todos os aparelhos precisam de ativar de novo.

## Como testar

- **Domain:** horas válidas, mensagens (CA2, RN6, CA-priv), lista de serviços (CA7).
- **Infrastructure:** criptografia contra o RFC 8291; JWT verificado com a chave pública; o sender com um
  handler falso (201, 410, 500).
- **Application:** validação, `SendTestPush` sem aparelho, o job apaga só os `Gone`.
- **Integração (Postgres real):** RLS das duas tabelas; dono muda com o mesmo endereço; `claim` respeita a
  hora, o silêncio, o "já enviado hoje" e o desligado (CA1, CA3, CA4, CA5); `anon`/`authenticated` não
  executam as funções do agendador (CA-seg).
- **Api:** rotas privadas (401 sem sessão) e CSRF nas mutações.
- **Manual no iPhone:** instalar, ativar, "Enviar teste" (CA6); lembrete às 21:00 (CA1).
