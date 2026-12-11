# Plano — Spec 023, próxima fatura no Início

> O **como** da [spec](spec.md). Sem migration, sem biblioteca nova.

## Banco

Nada muda, sem migration. `IInvoiceStore.GetTotalsAsync` soma **vários períodos numa consulta**
(`unnest … with ordinality`, um item por período na ordem pedida), numa sessão do usuário (RLS e
`user_id` no join). O `GetPeriodAsync` da tela da fatura passou a somar pelo mesmo SQL: tela e bloco
nunca divergem (RN7).

*Revisão `security` (2026-12-11):* a primeira versão chamava o `GetPeriodAsync` duas vezes por
cartão, com as linhas; pela cota de 50 contas, um GET seriam 101 transações e até 200 mil linhas
descartadas. Agora são 2 idas ao banco e no máximo 100 linhas (L65).

## Domínio (`Velos.Domain/Cards`)

- `NextInvoiceRules.Pick(today, closed, closedTotal, paidSinceClosing, open, openTotal)`: a regra pura
  da RN2 a RN4. Devolve a fatura escolhida, a situação (`Closed` ou `Open`), o valor a pagar, o total
  e o já pago.
- A fatura fechada é `calendar.ForMonth(open.Month.AddMonths(-1))`.

## Aplicação (`Velos.Application/Cards/ListNextInvoices.cs`)

- `ListNextInvoicesHandler(IUserContext, IAccountStore, IInvoiceStore, TimeProvider)`:
  1. lista as contas e fica com os cartões com os dois dias (RN1);
  2. calcula, para cada um, o período da fechada e o da aberta, e soma todos de uma vez
     (`GetTotalsAsync`, em blocos de 100); os pagamentos do período aberto são os feitos depois do
     fechamento da fechada (RN3; transferência não aceita data futura);
  3. aplica `NextInvoiceRules.Pick` e ordena por vencimento e nome (RN5).
- `NextInvoiceView(AccountId, AccountName, Month, Status, ClosingDate, DueDate, AmountCents, TotalCents, PaidCents)`.

## API

- `GET /api/dashboard/invoices` no `DashboardController`. Sem `[AllowPersonalAccessToken]`: a chave
  recebe 403 (spec 022, RN4).
- O enum `Status` sai em camelCase (`"closed"`, `"open"`), como os outros.

## Front

- `features/cards/api.ts`: `useNextInvoices()` com a chave `["dashboard", "invoices"]`. Assim o
  `invalidateMoney` (que invalida `["dashboard"]`) já atualiza o bloco depois de lançar (CA6).
- `features/cards/next-invoice.ts`: os textos da linha (pura, com teste).
- `features/cards/InvoicesHomeBlock.tsx`: o bloco, no mesmo padrão do `GoalsHomeBlock` (cada
  feature tem o seu bloco do Início): título pequeno, esqueleto, erro só no bloco, some sem cartões.
- `PanelPage`: o bloco entra depois de `BalanceCards`, antes das metas, e só monta quando o painel
  diz que há cartão (`creditCardCount > 0`), para quem não tem cartão não ver o esqueleto piscar.

## Testes

- Domínio: a escolha (antes e no dia do vencimento, depois dele, paga inteira, parcial, fatura zerada,
  aberta com estorno maior que as compras).
- Aplicação: cartões sem dias ficam de fora; os períodos lidos; a ordem; conta que não é cartão.
- Integração: a soma em lote bate com a da tela da fatura; o cartão de outra pessoa soma zero.
- API: a chave de acesso recebe 403 na rota nova; `AccessKeyScopeTests` fixa a lista das 9 ações
  abertas à chave e prova que a rota nova existe.
- Front: os textos da linha.

## Riscos

- O bloco e a tela da fatura podem mostrar valores diferentes para a fechada (o bloco desconta os
  pagamentos; a tela mostra o total e os pagamentos à parte). Fica escrito na linha ("Já pagou…") e
  some quando a I9 ligar pagamento e fatura.
