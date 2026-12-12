# Plano — Spec 027, radar de assinaturas

> **Status:** aprovado junto com a spec (2026-12-12).

## A ideia em uma frase

Uma consulta que agrupa as despesas dos últimos 6 meses pela descrição normalizada, filtra pelas
regras da RN2 e devolve a última cobrança de cada grupo com os totais; uma tela que a mostra.

## Banco

- **Sem migration.** A consulta usa o índice `(user_id, date)` das transações.

## Domínio (`Velos.Domain/Subscriptions/RecurringExpenseRules.cs`)

- As constantes da RN2 e da RN7 (6 meses, 3 meses, 25 %, 50 itens), a janela (`WindowStart(today)`:
  dia 1 do mês de 5 meses atrás; `ActiveSince(today)`: dia 1 do mês anterior) e `NextCharge(last)`.

## Store (`Velos.Infrastructure/Persistence/SubscriptionRadarStore.cs`)

- Um `with charges as (...)` (despesas da janela, sem parcela, com descrição), `groups` (o `having`
  da RN2), `latest` (`distinct on` a última de cada grupo); o select final com `amount * 12`, os
  totais por `sum(...) over ()` e `limit`. Joins de categoria e conta com `user_id`.

## Aplicação (`Velos.Application/Subscriptions/GetSubscriptionRadar.cs`)

- Hoje de São Paulo (`TransactionRules.Today`), a janela, o store, e a próxima cobrança com
  `IsLate` (RN4).

## API

- `GET /api/subscriptions` (`SubscriptionsController`), sem `[AllowPersonalAccessToken]`.

## Front

- `features/subscriptions/` (tipos, `api.ts`, `recurring-text.ts` com teste, `SubscriptionList.tsx`),
  `pages/SubscriptionsPage.tsx`, a rota `/assinaturas`, o link no `PanelPage`.

## Testes

- Domínio: a janela e a próxima cobrança (dia 31, virada de ano).
- Integração: CA1 a CA5 e CA-seg contra o banco real (dados numa transação desfeita).
- Aplicação: o handler (janela pedida ao store, `IsLate`, falha do store).
- API: a chave de acesso recebe 403.
- Front: os textos de cada linha.

## Riscos

- Desempenho com a cota cheia: medir com `EXPLAIN ANALYZE` na revisão `security`.
