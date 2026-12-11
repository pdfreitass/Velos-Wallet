# Spec 016 — Cartão de crédito: fatura e compras parceladas

> **O QUE** fazer e **como saber que está pronto.** O como vai no [plan.md](plan.md).

- **Etapa do roadmap:** pós-MVP. Tira "compras parceladas" e "fatura de cartão" do
  [fora do escopo da VISAO](../../VISAO.md#fora-do-escopo-do-mvp), por decisão do Pedro em 2026-12-10.
- **Status:** Aprovada (2026-12-10)
- **Data:** 2026-12-10

## Problema

Hoje o cartão de crédito é uma conta como outra qualquer: não tem limite, nem fechamento, nem vencimento,
e uma compra em 2x tem de entrar inteira na data da compra. Isso deixa o Velos diferente do app do banco,
justamente onde a pessoa mais precisa de clareza:

- não dá para ver **quanto vai vir na próxima fatura** nem **quanto do limite ainda está livre**;
- uma compra parcelada aparece toda no mês da compra, e os meses seguintes parecem mais folgados do que
  são (o compromisso futuro não aparece em lugar nenhum).

Caso real (2026-12-10): cirurgia de R$ 650 em 2x de R$ 325 no Cartão Cresol (limite R$ 2.500, fecha no dia
27, vence no dia 7). No banco: fatura aberta de R$ 1.527,41, vence em 07/01, disponível R$ 972,59.

Objetivo da VISAO: **saber para onde vai o dinheiro** e **não ser surpreendido no fim do mês**.

## Histórias de usuário

- Como **usuário**, quero lançar uma compra em N vezes no cartão, para que cada parcela apareça no mês em
  que vou pagá-la.
- Como **usuário**, quero ver a fatura aberta do cartão (o que entrou, o total e o vencimento), para
  conferir com o app do banco e saber quanto vou pagar.
- Como **usuário**, quero ver as próximas faturas, para saber o que já está comprometido nos meses
  seguintes.
- Como **usuário**, quero ver quanto do limite do cartão já usei e quanto ainda tenho disponível.

## Escopo

### Dentro
- No cartão de crédito: **limite** (opcional), **dia de fechamento** e **dia de vencimento** (opcionais
  no cadastro, necessários para a tela de fatura).
- **Compra parcelada**: despesa num cartão com 2 a 24 parcelas.
- **Tela da fatura** do cartão: fatura aberta, anteriores e próximas, com lançamentos, total,
  fechamento e vencimento, e o botão **"Pagar fatura"** (abre a transferência já preenchida).
- Na lista de contas, o cartão mostra **"Usado"** e, se tiver limite, **"Disponível"**.
- Na lista de transações, a parcela mostra **"Parcela k/N"**.
- Atualizar a [VISAO](../../VISAO.md) e o [CLAUDE.md](../../../CLAUDE.md): parcelamento e fatura saem do
  "fora do MVP"; recorrência continua fora.

### Fora (explicitamente)
- **Recorrência** (assinaturas, contas fixas): continua fora.
- Juros e IOF do parcelamento: o valor total é o que a pessoa informa.
- Antecipar parcelas, estornar uma parcela só, renegociar fatura.
- Situação **"paga / em aberto / atrasada"** calculada para cada fatura (ver pergunta em aberto 3).
- Parcelas na importação de extrato (spec 015): as linhas continuam a entrar como hoje.
- Parcelamento em conta corrente, receita parcelada.

## Regras de negócio

- **RN1 — Dados do cartão:** limite de R$ 0,01 a R$ 999.999.999,99 (opcional); dia de fechamento e dia de
  vencimento de 1 a 31 (opcionais, mas um não existe sem o outro). Só contas do tipo cartão de crédito.
- **RN2 — Dia que não existe no mês:** fechamento ou vencimento em 29, 30 ou 31 vale como o último dia
  dos meses mais curtos (ex.: dia 31 em fevereiro = 28 ou 29).
- **RN3 — Em que fatura cai uma compra:** a fatura que fecha no dia F de um mês recebe as compras de
  **depois do fechamento anterior até o dia F, inclusive**. Compra no dia seguinte ao fechamento já vai
  para a fatura seguinte ("melhor dia de compra").
- **RN4 — Vencimento:** se o dia de vencimento é **maior** que o de fechamento, a fatura vence no mesmo
  mês em que fecha; senão, no mês seguinte. A fatura tem o nome do **mês do vencimento**, como nos
  bancos (ex.: fecha 27/12, vence 07/01 → "Fatura de janeiro/2027").
- **RN5 — Parcelas:** compra parcelada é só **despesa** em **cartão de crédito**, com **2 a 24** parcelas.
  A pessoa informa o **valor total**; cada parcela é o total dividido pelo número de parcelas, em
  centavos, e **os centavos que sobram vão para a 1ª parcela** (R$ 100,00 em 3x = 33,34 + 33,33 + 33,33).
  A soma das parcelas é sempre exatamente o total.
- **RN6 — Data de cada parcela:** a parcela 1 tem a data da compra; a parcela k tem a data da compra
  **mais k−1 meses** (dia 31 vira o último dia do mês, como na RN2). Assim cada parcela cai numa fatura
  seguinte pela RN3, e conta como gasto no mês dela.
- **RN7 — Data futura:** só parcelas podem ter data futura. O lançamento normal continua a recusar datas
  depois de hoje (spec 004).
- **RN8 — Uma compra, N parcelas:** as parcelas de uma compra andam juntas. Editar muda a compra inteira
  (valor total, número de parcelas, data, categoria, descrição, cartão) e refaz as parcelas. Excluir
  exclui todas. Não se edita nem exclui uma parcela sozinha.
- **RN9 — Usado e disponível:** o **usado** do cartão é a dívida total, **incluindo as parcelas futuras**
  (é o que o banco desconta do limite). **Disponível = limite − usado**, e pode ficar negativo (passou do
  limite), com aviso.
- **RN10 — Total da fatura:** soma das despesas e receitas (estornos) do cartão cuja data cai no período
  da fatura (RN3). Pagamentos (transferências **para** o cartão) **não** entram no total: aparecem à
  parte, como "pagamentos no período".
- **RN11 — Pagar fatura:** é a transferência que já existe, de uma conta para o cartão. O botão "Pagar
  fatura" só a pré-preenche (cartão de destino e valor da fatura), e a pessoa confirma.
- **RN12 — Totais do app:** gasto do mês, rosca de categorias e resumo mensal contam cada parcela no mês
  da sua data (RN6). O saldo total continua a deixar o cartão de fora.
- **RN13 — Cartão sem fechamento/vencimento:** funciona como hoje, e aceita compras parceladas. A tela da
  fatura pede para preencher os dois dias.

## Telas e estados

| Tela | Rota | Estados obrigatórios | Observações |
|---|---|---|---|
| Nova / editar transação | `/transacoes/nova`, `/transacoes/:id` | — | Com cartão + despesa aparece **"Parcelas"**: "À vista" ou 2x a 24x, com a prévia "2x de R$ 325,00". Ao editar uma parcela, abre a compra inteira com o aviso "Esta compra tem N parcelas". |
| Nova / editar conta | `/contas/nova`, `/contas/:id` | — | No cartão: limite, dia de fechamento, dia de vencimento. |
| Contas | `/contas` | loading · vazio · erro | Cartão: "Usado R$ X" e, com limite, "Disponível R$ Y" (com aviso se negativo). Link para a fatura. |
| Fatura do cartão | `/contas/:id/fatura` | loading · sem dias configurados · fatura vazia · erro · sucesso | Abas de meses (anteriores, **aberta**, próximas). Topo: total, "Fecha em", "Vence em", "Disponível". Lista: data, descrição, categoria, valor com sinal, "Parcela k/N". Abaixo: pagamentos no período. Botão "Pagar fatura". |
| Transações | `/transacoes` | (os de hoje) | Parcela mostra "Parcela k/N". |

Em 375 px a fatura segue o padrão das listas de transações (cartões empilhados, total fixo no topo).
Textos em português do Brasil, com acento.

## Critérios de aceite

- [ ] **CA1** — Dado o Cartão Cresol com fechamento 27 e vencimento 7, quando lanço R$ 650,00 em 2x com data
  10/12/2026, então ficam 2 parcelas de R$ 325,00, uma em 10/12/2026 (fatura de janeiro/2027, vence 07/01) e
  outra em 10/01/2027 (fatura de fevereiro/2027, vence 07/02).
- [ ] **CA2** — R$ 100,00 em 3x gera 33,34 + 33,33 + 33,33.
- [ ] **CA3** — Compra em 31/01 em 3x gera parcelas em 31/01, 28/02 (ou 29/02 em ano bissexto) e 31/03.
- [ ] **CA4** — Compra no dia do fechamento entra na fatura que fecha nesse dia; compra no dia seguinte
  entra na fatura seguinte.
- [ ] **CA5** — Com limite R$ 2.500,00 e R$ 1.527,41 usados, a lista de contas mostra "Disponível
  R$ 972,59". As parcelas futuras contam no usado.
- [ ] **CA6** — A fatura aberta mostra o mesmo total que o app do banco para o mesmo período, quando
  todos os lançamentos estão no Velos.
- [ ] **CA7** — Editar uma compra de 2x para 3x refaz as parcelas; excluir uma parcela exclui a compra
  inteira, depois de confirmar.
- [ ] **CA8** — Uma despesa normal com data futura continua a ser recusada; uma parcela futura é aceita.
- [ ] **CA9** — O gasto de dezembro conta só a parcela de dezembro; a de janeiro aparece no resumo de
  janeiro.
- [ ] **CA10** — "Pagar fatura" abre a transferência para o cartão com o valor da fatura já preenchido.
- [ ] **CA11** — Um cartão sem fechamento e vencimento continua a funcionar como hoje, e a tela da fatura
  pede os dois dias.
- [ ] **CA-seg** — Um usuário não consegue ler nem alterar faturas, parcelas ou limites de outro (RLS).
- [ ] **CA-a11y** — Funciona em 375 px, nos dois temas, e nenhuma informação depende só da cor (valor
  com sinal; "passou do limite" com ícone e texto).
- [ ] **CA-build** — `dotnet build api`, `dotnet test api`, e `typecheck`, `lint` e `build` do `web` passam.

## Perguntas em aberto

- [x] **1.** Respondida pelo Pedro em 2026-12-10: **cada fatura cobra só a parcela** (R$ 325 em janeiro,
  R$ 325 em fevereiro). O app da Cresol mostra a compra inteira ("R$ 650,00 · Parcelado: 1/2") nos
  primeiros dias, até processar o parcelamento; as parcelas antigas já aparecem pelo valor delas
  (Odontologia R$ 280 em 2x → R$ 140,00 na 2/2; Nike R$ 99,99 na 6/6). Confirma RN5, RN6 e RN9.
- [ ] **2.** Os centavos que sobram vão para a 1ª parcela (RN5). Algum banco teu faz diferente?
- [ ] **3.** Marcar a fatura como "paga" sozinho (soma dos pagamentos depois do fechamento ≥ total) fica
  para depois? Proposta: sim, nesta versão só mostra "pagamentos no período".
- [ ] **4.** Limite de 24 parcelas basta?
- [ ] **5.** A compra da cirurgia já lançada (R$ 650 à vista, 10/12) é convertida em 2x depois da entrega,
  editando-a no próprio app (critério de teste real).
