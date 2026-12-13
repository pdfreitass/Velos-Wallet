# Plano — Spec 025, marcar a fatura como paga

> O **como** da [spec](spec.md). Sem migration, sem biblioteca nova.
>
> **Status:** aprovado pelo Pedro em 2026-12-12 ("Aprovo").

## A ideia em uma frase

Os pagamentos de uma fatura *F* são as transferências para o cartão **no período da fatura seguinte**
(do dia depois do fechamento de *F* até o fechamento seguinte, inclusive). É a RN1 escrita em datas, e é
exatamente o que o Início já soma (spec 023: os pagamentos do período da aberta abatem a fechada). Por
isso tela e Início dizem o mesmo valor (CA5) sem código novo de soma.

Pagamento no próprio dia do fechamento paga a fatura **anterior**: o dia do fechamento ainda pertence ao
período (spec 016, RN3), e a fatura só fecha no fim dele.

## Banco

Nada muda, sem migration. A consulta das linhas do `InvoiceStore.GetPeriodAsync` passa a ler os
pagamentos numa janela própria (`date > fechamento de F and date <= fechamento seguinte`), e as somas
saem do mesmo `SumAsync` de hoje, pedido com dois períodos de uma vez: o total de *F* e os pagamentos
do período seguinte. Continua uma sessão do usuário (RLS e `user_id` em todos os joins).

## Domínio (`Velos.Domain/Cards`)

- `InvoicePaymentRules.Status(totalCents, paidCents, previousDebtCents)`: a regra pura da RN2 a RN4 e da
  RN9. Devolve a situação (`Paid`, `Partial`, `Unpaid`, `NothingDue`), o que falta (nunca abaixo de
  zero), o que cobriu a dívida anterior e o que sobrou.

## Aplicação (`Velos.Application/Cards/GetInvoice.cs`)

- **Qual fatura (RN8):** sem `month`, calcula a fechada e a aberta e aplica o `NextInvoiceRules.Pick`
  que o Início já usa (uma soma de dois períodos). Com `month`, como hoje.
- **Pagamentos (RN1):** pede ao store a janela do período seguinte.
- **Situação (RN2, RN3):** só na fechada (`month < openMonth`). Na aberta e nas futuras vem `null`.
- `InvoiceView` ganha `PaymentStatus` (`paid`, `partial`, `unpaid`, `nothingDue` ou `null`),
  `RemainingCents` e `OverpaidCents` (acrescentado na T3: o "pagou R$ X a mais" da RN2 vem pronto da
  API, sem conta no front; `null` na aberta e nas futuras, como os outros dois). O `PaymentsCents` muda de sentido: de "pagamentos no período" para "pagamentos
  desta fatura". A chave de acesso (spec 022) lê esta rota: fica escrito no CHANGELOG.

- **Dívida anterior (RN9, 2026-12-12):** `IInvoiceStore.GetPreviousDebtAsync` soma no banco, com a mesma
  conta do saldo (`account_balances`), o que o cartão devia antes da fatura. Lê o histórico do cartão, por
  isso só é pedida quando os pagamentos passam do total (`InvoicePaymentRules.Exceeds`), depois da
  escolha da fatura e nos dois caminhos (com e sem mês). `InvoiceView` ganha `PreviousDebtPaidCents`.

## API

Nada novo: `GET /api/accounts/{id}/invoice` devolve os campos novos. Continua aberta à chave de acesso,
como hoje.

## Front

- `features/cards/invoice-status.ts` (puro, com teste): os textos "Paga", "Paga em parte · falta R$ X",
  "Já pagou R$ Y de R$ Z", "Sem pagamento lançado", "Nada a pagar" e "pagou R$ X a mais".
- `InvoiceSummary`: a situação com ícone e texto debaixo do total; "Pagar fatura" só quando a fatura é
  fechada e falta pagar (RN5, RN7). Sai a linha "Pago neste período".
- `InvoiceItems`: a seção passa a se chamar "Pagamentos desta fatura".
- `payInvoicePath` usa o `remainingCents` que vem da API.
- `types.ts` e o mock do `e2e/layout.spec.ts` ganham os campos novos (L67).

## Testes

- Domínio: paga, paga a mais, em parte, sem pagamento, total zero e total negativo (só estornos).
- Aplicação: a janela dos pagamentos é o período seguinte; sem mês, abre a fechada enquanto falta
  pagar e não venceu, depois a aberta (RN8); a aberta e a futura vêm sem situação.
- Integração: pagamento em 3/12 aparece na fatura de dezembro (fechada em 27/11) e não na de janeiro;
  pagamento no dia 27/11 fica na de novembro; o pagamento ao cartão de outra pessoa não conta; a soma
  da tela bate com a do Início.
- Front: os textos da situação e o `payInvoicePath`.
- RN9: a regra pura (só dívida, dívida e sobra, sem dívida, só estornos); o handler só lê a dívida quando
  o pago passa do total; a soma do banco com saldo inicial, compras, estornos, pagamentos e saques dos
  dois lados de cada data, e o isolamento cruzado; os três textos.

## Riscos

- **Quem paga antes do fechamento** vê o pagamento na fatura anterior, como "pagou a mais". Assumido
  na decisão 1 da spec; a correção (o excedente segue para a seguinte) é pequena e fica para quando
  aparecer.
- **Pagamentos antigos mudam de fatura** na tela: é a correção que a spec pede, não migra nada.
- **Quem não lança os pagamentos no Velos** vê "Sem pagamento lançado" nas faturas fechadas: texto
  neutro de propósito (decisão 2).
