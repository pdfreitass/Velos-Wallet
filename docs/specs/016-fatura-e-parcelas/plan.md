# Plano técnico — Spec 016: Cartão de crédito, fatura e compras parceladas

> **COMO** implementar a [spec.md](spec.md) (aprovada em 2026-12-10). **Plano aprovado em 2026-12-10.** Conferido contra
> [ARQUITETURA.md](../../ARQUITETURA.md), [LICOES.md](../../LICOES.md) e as [ADRs](../../adr/).

## Resumo da abordagem

1. **Parcela é uma transação normal** (despesa no cartão) com três colunas a mais: o grupo da compra, o
   número da parcela e o total de parcelas. Nada de tabela nova: saldo, resumo do mês, rosca de
   categorias e lista de transações já funcionam por data, e cada parcela cai no mês certo sozinha (RN6,
   RN12). O usado do cartão já sai da view `account_balances`, que soma todas as datas (RN9).
2. **A fatura não é guardada: é calculada pelas datas.** O cartão ganha `closing_day` e `due_day`; um
   calendário puro no `Domain` diz o período de cada fatura (RN2–RN4), e o total é somado no SQL só
   desse período (RN10).
3. Editar ou excluir uma parcela mexe no **grupo inteiro**, numa só transação do banco (RN8).

## Banco de dados

**Migration nova:** `supabase/migrations/0015_fatura_e_parcelas.sql`

```sql
-- accounts: dados do cartão (RN1). Tudo opcional; um dia não existe sem o outro; só em cartão.
alter table public.accounts
  add column credit_limit_cents bigint,
  add column closing_day smallint,
  add column due_day smallint,
  add constraint accounts_credit_limit_range
    check (credit_limit_cents is null or credit_limit_cents between 1 and 99999999999),
  add constraint accounts_card_days_range
    check ((closing_day is null or closing_day between 1 and 31) and (due_day is null or due_day between 1 and 31)),
  add constraint accounts_card_days_together check ((closing_day is null) = (due_day is null)),
  add constraint accounts_card_fields_only_on_card
    check (type = 'credit_card' or (credit_limit_cents is null and closing_day is null and due_day is null));

-- transactions: parcela k de N de uma compra (RN5).
alter table public.transactions
  add column installment_group_id uuid,
  add column installment_number smallint,
  add column installment_count smallint,
  add constraint transactions_installment_shape check (
    (installment_group_id is null and installment_number is null and installment_count is null)
    or (installment_group_id is not null and type = 'expense'
        and installment_count between 2 and 24 and installment_number between 1 and installment_count));

create unique index transactions_installment_uq
  on public.transactions (user_id, installment_group_id, installment_number)
  where installment_group_id is not null;
```

- **Sem tabela nova** → RLS, policies e trigger de `updated_at` já valem (as colunas entram nas
  tabelas que já têm tudo).
- "Parcela só em cartão" não cabe numa check (precisa de olhar a conta); fica na `Application` (o
  `GetReferencesAsync` passa a devolver o tipo da conta).
- **Views:** nenhuma muda. `account_balances`, `monthly_summary` e `category_spending` somam por
  data, e é isso que a spec pede.
- Depois: `npx supabase db push --dry-run` → `npx supabase db push` (**o Pedro roda**).

## Domain (puro, com testes)

| Arquivo | O quê |
|---|---|
| `Velos.Domain/Cards/InvoiceCalendar.cs` | `ClosingDate(year, month, closingDay)` com o dia limitado ao fim do mês (RN2); `InvoiceFor(date, closingDay, dueDay)` → `Invoice(PeriodStart, PeriodEnd, ClosingDate, DueDate, Month)` (RN3, RN4); `InvoiceByMonth(yyyy-MM, …)` para as abas. |
| `Velos.Domain/Transactions/Installments.cs` | `Split(totalCents, count)` (sobra na 1ª, RN5); `Dates(purchaseDate, count)` = `purchaseDate.AddMonths(k-1)`, **sempre a partir da data original** (31/01 → 28/02 → 31/03, RN6; o `AddMonths` do .NET já limita ao fim do mês); `MinCount = 2`, `MaxCount = 24`. |
| `Velos.Domain/Accounts/AccountRules.cs` | regras de limite e dias (RN1). |

## Application

| Ação | Arquivo | O quê |
|---|---|---|
| alterar | `Transactions/TransactionInput.cs` | campo `InstallmentCount` (nulo = à vista). Validação: 2–24; só com tipo despesa. A data continua ≤ hoje (é a data da **compra**, RN7). |
| alterar | `Transactions/TransactionPreparation.cs` | com parcelas: a conta tem de ser cartão (erro no campo `installmentCount`: "Parcelar só no cartão de crédito"). |
| alterar | `Transactions/SaveTransaction.cs` | criar: com parcelas → `CreateInstallmentsAsync` (N linhas, mesmo `installment_group_id`). Editar uma linha de um grupo → apaga o grupo e recria com os dados novos, **na mesma transação**; editar à vista para 2x+ cria um grupo; editar um grupo para "à vista" volta a uma linha só. |
| alterar | `Transactions/DeleteTransaction` | linha de um grupo → apaga o grupo. |
| alterar | `Transactions/TransactionModels.cs` | lista: `InstallmentNumber`, `InstallmentCount`. Detalhe: `Installments` = `{ GroupId, Count, TotalCents, PurchaseDate }` (o formulário abre a compra inteira). |
| alterar | `Accounts/*` | entrada e saída com `CreditLimitCents`, `ClosingDay`, `DueDay`; a lista devolve `UsedCents` e `AvailableCents` (cartão). |
| criar | `Cards/GetInvoice.cs` | `GetInvoiceQuery(accountId, month?)` → período pelo `InvoiceCalendar` (sem mês = a fatura que contém hoje); itens e totais do store. Cartão sem dias → erro `card_days_missing` (a tela pede para preencher, RN13). |

## Infrastructure

- `TransactionStore`: `CreateInstallmentsAsync` (um `insert` com `unnest`, como na importação),
  `ReplaceGroupAsync` (delete + insert dentro do mesmo `AsUserAsync`), `DeleteGroupAsync`; o
  `ListMonthAsync` e o `GetAsync` leem as colunas novas.
- `AccountStore`: grava e lê os campos do cartão.
- `InvoiceStore` (novo): itens do período (`date between start and end`, `account_id = cartão`,
  tipos despesa e receita) e, no mesmo SQL, `sum()::bigint` do total e dos pagamentos (transferências
  com `transfer_account_id = cartão` no período). Sempre `user_id = {userId}` além da RLS.

## API

| Rota | Mudança |
|---|---|
| `POST/PUT /api/transactions` | corpo aceita `installmentCount`. |
| `DELETE /api/transactions/{id}` | apaga o grupo quando é parcela. |
| `POST/PUT /api/accounts` | corpo aceita `creditLimitCents`, `closingDay`, `dueDay`. |
| `GET /api/accounts/{id}/invoice?month=yyyy-MM` | **nova**: a fatura. Privada (FallbackPolicy). |

## Front

| Ação | Arquivo | O quê |
|---|---|---|
| criar | `features/transactions/InstallmentsField.tsx` | select "À vista", 2x…24x; aparece só com despesa + cartão; prévia "2x de R$ 325,00" com o mesmo `split` do back. |
| criar | `lib/utils/installments.ts` (+ teste) | `splitInstallments(total, n)` igual ao `Installments.Split`. |
| alterar | `TransactionForm.tsx`, `form-values.ts`, `lib/validations/transactions.ts` | campo novo; ao editar parcela, mostra o total, a data da compra e o aviso "Esta compra tem N parcelas". |
| alterar | `DeleteTransactionDialog.tsx` | texto "Excluir as N parcelas desta compra?". |
| alterar | `TransactionRow.tsx` | "Parcela k/N". |
| alterar | `MonthSwitcher.tsx` | deixa avançar até 24 meses depois do atual (as parcelas futuras precisam de aparecer). |
| alterar | `features/accounts/AccountForm.tsx` (+ `CardFields.tsx` novo) | limite (MoneyInput), dia de fechamento, dia de vencimento. |
| alterar | `features/accounts/AccountList.tsx` | cartão: "Usado R$ X", "Disponível R$ Y" (ou "Passou do limite" com ícone), link "Ver fatura". |
| criar | `features/cards/*` + `pages/InvoicePage.tsx` | rota `/contas/:id/fatura?mes=yyyy-MM`: seletor de mês, resumo (total, fecha em, vence em, disponível), lista, pagamentos, botão "Pagar fatura". Estados: skeleton, sem dias configurados, vazia, erro. |
| alterar | `pages/TransactionFormPage.tsx` | lê `?tipo=transferencia&para=:id&valor=cents` para pré-preencher o pagamento (RN11). |

Componentes acima de ~150 linhas são quebrados.

## Validação

- Back (FluentValidation, mensagens iguais ao Zod): `installmentCount` 2–24 e só em despesa; limite
  1–R$ 999.999.999,99; dias 1–31 e os dois juntos.
- Banco garante: forma da parcela, faixa dos dias e do limite, campos de cartão só em cartão, parcela
  única por número no grupo.
- Só a `Application` garante: parcela só em conta de cartão; data da compra ≤ hoje.

## Dependências novas

Nenhuma.

## Decisões

**ADR 0024 — Parcelas como transações agrupadas e fatura calculada pelas datas.** Alternativas
descartadas: tabela `installment_purchases` (mais uma tabela com RLS e duas fontes de verdade para o
valor) e fatura guardada (teria de ser recalculada a cada edição). Também atualizar a VISAO e o
CLAUDE.md: parcelamento e fatura saem do "fora do MVP"; recorrência continua fora.

## Riscos e armadilhas

- **Testes de integração parados:** o usuário de teste (`Tests:UserId`) não existe mais no
  `auth.users`, e todos falham com `validation_failed`. **Task 0:** recriar o usuário de teste e
  atualizar o user-secret, senão os testes do store não provam nada.
- **Datas:** `AddMonths` sempre a partir da data da compra, nunca encadeado (31/01 → 28/02 → 28/03
  seria o erro). No front, `parseDbDate`/`toDbDate`.
- **Dinheiro:** a soma das parcelas tem de ser igual ao total (teste de propriedade com vários valores).
- **Lista do mês:** meses futuros passam a ter dados; o `MonthSwitcher` não pode travar no mês atual.
- **"Parece já lançada" da importação** compara data, valor e tipo: uma parcela futura não colide com
  nada de hoje. Sem mudança.
- **Dado real:** depois da entrega, converter a cirurgia (R$ 650 à vista em 10/12) para 2x, editando-a.

## Como testar

- **Domain (xUnit):** CA1 (Cresol: 10/12 em 2x → faturas de janeiro e fevereiro), CA2 (100/3), CA3
  (31/01), CA4 (dia do fechamento e o dia seguinte), RN2 (dia 31 em fevereiro), RN4 (vencimento
  maior e menor que o fechamento).
- **Application:** parcelar em conta corrente é recusado; receita parcelada é recusada; editar 2x → 3x
  refaz o grupo; excluir uma parcela exclui o grupo; despesa normal com data futura continua recusada
  (CA8).
- **Integração (Postgres real, depois da Task 0):** RLS das colunas novas; a fatura soma só o período;
  o usado conta as parcelas futuras (CA5).
- **Manual no site:** o Cartão Cresol com limite 2.500, fecha 27, vence 7; converter a cirurgia para 2x
  e conferir: fatura de janeiro R$ 1.202,41, fevereiro R$ 325,00, disponível R$ 972,59 (CA1, CA5, CA6).
- `dotnet build api`, `dotnet test api`, `npm run typecheck`, `lint` e `build` do `web`.
