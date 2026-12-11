# ADR 0024 — Parcelas como transações agrupadas e fatura calculada pelas datas

- **Status:** Aceita
- **Data:** 2026-12-11
- **Etapa:** Depois do MVP ([spec 016](../specs/016-fatura-e-parcelas/spec.md))

## Contexto

Compras parceladas e fatura de cartão estavam no "fora do MVP". Na prática, o Pedro usa o cartão
para quase tudo e precisa saber quanto vem em cada fatura, e quanto do limite sobra. O cartão era
uma conta comum, sem fechamento nem vencimento.

## Decisão

1. **Uma parcela é uma transação de despesa comum** na conta do cartão, com três colunas a mais:
   `installment_group_id`, `installment_number` e `installment_count`. Uma compra de R$ 650 em 2x
   vira duas linhas de R$ 325, a primeira na data da compra e a segunda um mês depois
   (`AddMonths` a partir da compra, nunca encadeado). A sobra de centavos fica na 1ª parcela.
2. **A fatura não é guardada.** É calculada pelo `InvoiceCalendar` (Domain) a partir do dia de
   fechamento e do de vencimento do cartão: o período vai do dia seguinte ao fechamento anterior até
   o fechamento, e o mês da fatura é o do vencimento. O total é somado no SQL.
3. **Editar ou excluir uma parcela age no grupo inteiro**, numa única transação do banco; o id da
   1ª parcela é mantido.
4. **Limite, fechamento e vencimento** ficam em `accounts`, só no cartão (checks no banco). Usado =
   a dívida do cartão (com as parcelas futuras); disponível = limite − usado.

## Alternativas consideradas

- **Tabela `installment_purchases`** com a compra e as parcelas apontando para ela: mais uma tabela
  com RLS e duas fontes de verdade para o valor.
- **Fatura guardada** (tabela `invoices`): teria de ser recalculada a cada edição, importação ou
  exclusão; qualquer esquecimento deixa o total errado.
- **Parcela só na data da compra, com o total**: o saldo do mês ficaria errado e as faturas futuras
  não apareceriam.

## Consequências

- As views de saldo, resumo mensal e categorias continuam somando por data, sem mudança: cada
  parcela cai no seu mês.
- Meses futuros passam a ter dados: o seletor de mês das transações vai até 24 meses à frente.
- O saldo do cartão inclui as parcelas futuras (é a dívida total), como no app do banco.
- Recorrência continua fora do escopo.
