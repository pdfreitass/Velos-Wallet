# Plano — Spec 026, fatura que fecha N dias antes do vencimento

> **Status:** aprovado junto com a spec (2026-12-12).

## A ideia em uma frase

Um segundo calendário de fatura no domínio, escolhido pelos dias do cartão; tudo o que hoje faz
`new InvoiceCalendar(...)` passa a pedir o calendário do cartão.

## Banco (`0029_fechamento_antes_do_vencimento.sql`)

- `accounts.closing_days_before_due smallint`, nula; check `between 1 and 25`.
- `accounts_card_days_together` refeita: sem vencimento, nenhum dos dois; com vencimento, **exatamente
  um** (`(closing_day is null) <> (closing_days_before_due is null)`).
- `accounts_card_fields_only_on_card` refeita com a coluna nova.
- Sem grants novos: a coluna entra nos mesmos `select`/`insert`/`update` da tabela. A exportação
  (`to_jsonb`) leva a coluna sozinha; o teste das colunas exportadas é atualizado.
- **Ordem do deploy:** `db push` **antes** do deploy da API (o `AccountStore` lê a coluna).

## Domínio (`Velos.Domain/Cards`)

- `IInvoiceCalendar` com `InvoiceFor(date)` e `ForMonth(month)`; o `InvoiceCalendar` de hoje (dia
  fixo) passa a implementá-la, sem mudar.
- `DaysBeforeDueCalendar(int DaysBeforeDue, int DueDay)`: `ForMonth` = vencimento do mês menos N;
  `InvoiceFor` começa no mês da data e avança enquanto a data passa do fechamento.
- `CardCalendar.Of(closingDay, closingDaysBeforeDue, dueDay)`: o calendário, ou nulo sem dias.
- `AccountRules`: `MinDaysBeforeDue = 1`, `MaxDaysBeforeDue = 25`; `IsValidCardDays` e
  `CardFieldsFitType` com o terceiro campo.

## Aplicação e API

- `ClosingDaysBeforeDue` em `AccountInput`, `NewAccount`, `AccountChanges`, `AccountSummary`, nos
  comandos e nos requests do `AccountsController`.
- Validador: com vencimento, exatamente um dos dois ("Escolha como a fatura fecha"); faixa 1 a 25
  ("Escolha de 1 a 25 dias"); sem vencimento, nenhum.
- `GetInvoiceHandler` e `ListNextInvoicesHandler` usam `CardCalendar.Of`.

## Front

- `Account.closingDaysBeforeDue`; `hasInvoice` aceita os dois modos.
- Zod: o modo (`closingMode: "day" | "beforeDue"`) só no formulário; o payload manda um campo e o
  outro `null`.
- `CardFields`: um grupo de rádio "Como a fatura fecha" e o campo do modo escolhido.

## Testes

- Domínio: CA1 (Cresol, fevereiro, novembro), vencimento 31 em fevereiro, ano bissexto, N = 25,
  `InvoiceFor` == `ForMonth` para todos os dias de dois anos (a mesma propriedade do calendário de dia
  fixo), e as regras de `AccountRules`.
- Aplicação: validador (os dois juntos, nenhum, faixa), o handler da fatura com o modo novo.
- Integração: a check do banco (os dois juntos, 26, sem vencimento), ida e volta pelo `AccountStore`.
- Front: o schema e o payload.

## Riscos

- **Deploy fora de ordem** quebra a lista de contas (a API nova lê a coluna; sem ela, 503): o `db push`
  vem antes do deploy, anotado na T7. O inverso é compatível: o banco novo com a API antiga grava a
  coluna nula, e as checks passam.
- **Voltar só a API** é seguro e falha fechado: nos cartões do modo novo, a fatura responde
  `card_days_missing`, o cartão sai do bloco "Faturas", e editar é recusado pela check.
- **Voltar o banco** depois que alguém usou o modo novo exige converter esses cartões antes de
  restaurar a check antiga. Se um dia for preciso, este SQL entra como **migration nova**, depois de
  voltar a API (revisão `security`):

  ```sql
  update public.accounts
     set closing_day = case when due_day - closing_days_before_due >= 1
                            then due_day - closing_days_before_due
                            else due_day - closing_days_before_due + 30 end,
         closing_days_before_due = null
   where closing_days_before_due is not null;
  alter table public.accounts drop constraint accounts_card_days_together;
  alter table public.accounts add constraint accounts_card_days_together
    check ((closing_day is null) = (due_day is null));
  alter table public.accounts drop constraint accounts_card_fields_only_on_card;
  alter table public.accounts add constraint accounts_card_fields_only_on_card
    check (type = 'credit_card' or (credit_limit_cents is null and closing_day is null and due_day is null));
  alter table public.accounts drop constraint accounts_closing_days_before_due_range;
  alter table public.accounts drop column closing_days_before_due;
  ```
