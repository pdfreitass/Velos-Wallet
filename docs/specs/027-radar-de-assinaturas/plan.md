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

### RN8, a comparação sem o que o banco muda (2026-12-12)

- `charges` calcula o texto normalizado e o **nome limpo** (`ChargeNameSql`: expressões fixas; o `dd/mm`
  achado é comparado com a lista de datas próximas do dia, vinda de `days`). `judged` marca, por janela,
  quem já passa na RN2 com o texto idêntico; `groups` agrupa esses pelo texto e o resto pelo nome limpo.
- A conferência de que sobrou um nome vem depois de `groups as materialized`: sem isso o banco a faz em
  todos os lançamentos, antes de agrupar (L78).
- As palavras de banco são uma lista comparada palavra por palavra, e não uma expressão só (L78).
- Medido (banco local), descrições comuns: 600 lançamentos, cerca de 20 ms; 25 mil, 0,6 s; 100 mil, 2,8 a
  3,6 s. Pior caso, com descrições feitas de propósito: 25 mil, até 2,4 s; 100 mil, até 10 s. Cresce em
  linha reta. Sem migration.
- `statement_timeout` de 10 s só nesta transação; o estouro vira o 503 de sempre.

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

- RN8 (integração, passando pela importação): CA6 a CA9, as bordas da folga e do código, a virada do ano.

## Riscos

- Desempenho com a cota cheia: medir com `EXPLAIN ANALYZE` na revisão `security`.
