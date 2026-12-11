# Plano — Spec 020: três avisos por dia

## Banco (`0019_tres_avisos.sql`)
- `reminder_settings` ganha `market_enabled` e `month_enabled` (padrão `true`) e `market_last_sent_on` e
  `month_last_sent_on`. A pessoa só ganha `insert`/`update` nos dois interruptores (como na 0018).
- Duas funções novas, no mesmo padrão "marcar e devolver" da `claim_due_reminders` (0017):
  `claim_due_market_reminders(p_now, p_user_id)` e `claim_due_month_reminders(p_now, p_user_id)`, com as
  janelas da RN2. Executáveis só por `velos_jobs`. Funções separadas em vez de uma genérica: cada uma
  lê-se de uma vez, e as diferenças (dia da semana, janela, coluna) ficam à vista.

## Domínio
- `ReminderKind { Market, Month, Day }` e as janelas em `ReminderRules`.
- `ReminderMessages.Month(day)` (nome do mês em pt-BR) e `ReminderMessages.Market(snapshot)` com os
  indicadores formatados em pt-BR.

## Aplicação
- `IReminderJobStore.ClaimDueAsync(kind, now)`.
- `DailyReminderJob`: para cada tipo, marca e envia. O mercado lê primeiro os indicadores
  (`IIndicatorsProvider`, spec 019): sem indicadores, não marca ninguém (RN3).
- `ReminderSettings` e a entrada da API ganham `MonthEnabled` e `MarketEnabled`.

## Front
- `NotificationsPrompt` no `AppLayout`: o cartão da RN6 e a regravação da RN7.
- `ReminderPreferencesForm` com os três interruptores; a hora escolhida continua no "Lançar o dia".
- Rota `/notificacoes`, título "Notificações"; link na tela de Contas; sai o sino e o item do menu.
