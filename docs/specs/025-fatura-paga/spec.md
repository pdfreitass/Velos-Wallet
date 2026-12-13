# Spec 025 — Marcar a fatura como paga

> **O QUE** fazer e **como saber que está pronto.** O como vai no [plan.md](plan.md), depois da aprovação.

- **Etapa do roadmap:** pós-MVP ([ideia I9](../../IDEIAS.md#i9--marcar-a-fatura-como-paga))
- **Status:** Aprovada (2026-12-11, "Aprovo"); RN7 e RN8 entram com o [plano](plan.md), aprovado em 2026-12-12 ("Aprovo")
- **Data:** 2026-12-11
- **Depende de:** [spec 016](../016-fatura-e-parcelas/spec.md) (fatura e "Pagar fatura") e
  [spec 023](../023-proxima-fatura-no-inicio/spec.md) (que já abate os pagamentos no Início)

## Problema

Hoje (spec 016, RN10) um pagamento ao cartão aparece na fatura do **período da data dele**. Quem paga
a fatura de dezembro no dia 3 de dezembro vê esse pagamento na fatura de janeiro, e a de dezembro
continua sem nenhum sinal de que foi paga. O botão "Pagar fatura" de dezembro segue sugerindo o
valor cheio, mesmo depois de pago.

O bloco "Faturas" do Início (spec 023, RN3) já resolve isso para a fatura que fechou por último:
abate os pagamentos feitos depois do fechamento. A tela da fatura ainda não.

## Histórias de usuário

- Como **usuário**, quero ver na fatura se ela está **paga**, paga em parte ou sem pagamento, para não
  pagar duas vezes nem esquecer.
- Como **usuário**, quero que "Pagar fatura" sugira **só o que falta**.

## Escopo

### Dentro
- A situação da fatura fechada, escrita na tela da fatura: **"Paga"**, **"Paga em parte · falta R$ X"**
  ou **"Sem pagamento lançado"**.
- Os pagamentos aparecem **na fatura que pagaram** (RN1), e não mais na do período da data deles.
- "Pagar fatura" sugere o valor que falta; numa fatura paga, o botão dá lugar a "Paga".

### Fora (explicitamente)
- Juros, multa e rotativo: o banco cobra; o Velos só mostra quanto falta (RN4).
- Escolher à mão, no formulário, qual fatura um pagamento paga: só se a regra RN1 não bastar.
- Aviso por push de fatura que vence sem pagamento: pode virar um aviso novo depois (ideia I1).
- O bloco "Faturas" do Início continua como está (já segue a mesma regra).
- Mostrar como fatura a dívida que o cartão já tinha ao ser cadastrado: ela aparece no saldo e no
  disponível, e a fatura só explica o pagamento dela (RN9).

## Regras de negócio

- **RN1 — Que fatura um pagamento paga:** um pagamento ao cartão (a transferência para o cartão, spec
  016 RN11) paga a fatura que **fechou por último antes da data dele**. Exemplo, com fechamento no dia
  27 e vencimento no dia 7: um pagamento em 3 de dezembro paga a fatura que fechou em 27 de novembro
  (a "fatura de dezembro"). É a mesma regra do Início (spec 023, RN3). Ver a pergunta 1.
- **RN2 — Situação da fatura fechada:** pago = soma dos pagamentos dela (RN1).
  - pago ≥ total: **"Paga"** (e, se passou, o que a RN9 diz);
  - 0 < pago < total: **"Paga em parte · falta R$ X"**, com "Já pagou R$ Y de R$ Z";
  - pago = 0: **"Sem pagamento lançado"** (ver a pergunta 2).
- **RN3 — Fatura aberta e futuras:** não têm situação de pagamento; continuam "Aberta" e "Prevista".
  Fatura com total zero ou negativo (só estornos): "Nada a pagar".
- **RN4 — O que falta:** total − pago, nunca abaixo de zero. O Velos não soma juros nem leva o resto
  para a fatura seguinte.
- **RN5 — Pagar fatura:** sugere o que falta (RN4). Na fatura paga, o botão some e fica o selo "Paga".
- **RN6 — Somas no banco:** total e pago vêm somados do banco, como hoje (ADR 0006).
- **RN7 — Onde fica o botão:** "Pagar fatura" só aparece na fatura fechada com valor a pagar. Na
  aberta e nas futuras some: um pagamento feito hoje paga a fechada (RN1), não a aberta. Entre as
  fechadas, só na **última** (revisão `qa`, 2026-12-12): um pagamento de hoje não alcança uma fatura
  mais antiga, que continua com a situação escrita, mas sem o botão.
- **RN8 — Que fatura a tela abre:** sem mês escolhido, a tela abre a mesma fatura que o Início mostra
  (spec 023, RN2): a fechada enquanto não vence e falta pagar; depois, a aberta.
- **RN9 — O que passou do total** (2026-12-12, "Sim, corrige"): paga primeiro o que o cartão **já devia
  antes desta fatura**, e só o resto é "a mais". A dívida anterior é o saldo inicial do cartão, mais as
  compras e menos os estornos de antes do período, menos os pagamentos feitos até o fechamento. Os textos:
  - só dívida anterior: "Pagou também R$ X que o cartão já devia" (na fatura sem nada a pagar, sem o
    "também");
  - dívida anterior e sobra: "Pagou também R$ X que o cartão já devia e R$ Y a mais";
  - sem dívida anterior: "Pagou R$ Y a mais", como antes.

  A RN1 não muda: uma fatura antiga em aberto continua "Sem pagamento lançado", mesmo que o pagamento da
  seguinte a tenha coberto. Dinheiro tirado do cartão (uma transferência que sai dele) também é dívida
  anterior, porque não entra no total da fatura.

## Telas e estados

| Tela | Rota | Estados obrigatórios | Observações |
|---|---|---|---|
| Fatura do cartão | `/contas/:id/fatura` | os de hoje (spec 016) | Topo: a situação escrita (RN2) junto do total; a lista de pagamentos dessa fatura, com data e valor. |

A situação é texto (com ícone), nunca só cor. 375 px, dois temas. Português do Brasil, com acento.

## Critérios de aceite

- [ ] **CA1** — Cartão que fecha dia 27 e vence dia 7, fatura de dezembro (fechada em 27/11) de
  R$ 1.200,00 e um pagamento de R$ 1.200,00 em 3/12: a fatura de dezembro mostra "Paga", sem o botão
  "Pagar fatura"; a de janeiro não lista esse pagamento.
- [ ] **CA2** — No mesmo cenário, com R$ 500,00 pagos: "Paga em parte · falta R$ 700,00", e "Pagar
  fatura" sugere R$ 700,00.
- [ ] **CA3** — Sem pagamento: "Sem pagamento lançado", e "Pagar fatura" sugere R$ 1.200,00.
- [ ] **CA4** — Editar ou excluir o pagamento atualiza a situação sem recarregar.
- [ ] **CA5** — O Início (spec 023) e a tela da fatura dizem o mesmo valor que falta.
- [ ] **CA6** (RN9) — Cartão cadastrado já devendo R$ 900,00, sem compras na fatura fechada e com um
  pagamento de R$ 900,00: "Nada a pagar" e "Pagou R$ 900,00 que o cartão já devia", e não "a mais".
- [ ] **CA-seg** — Só os cartões e pagamentos do próprio usuário (RLS).
- [ ] **CA-a11y** — 375 px, dois temas; a situação não depende só da cor.
- [ ] **CA-build** — `dotnet build api`, `dotnet test api`, e `typecheck`, `lint` e `build` do `web` passam.

## Decisões (2026-12-11)

O Pedro aprovou as três propostas ("Aprovo"):


- [x] **1.** **Você costuma pagar a fatura antes de ela fechar?** Pela RN1, um pagamento antes do
  fechamento conta para a fatura anterior. Se você antecipa, proponho que o que passa de uma fatura
  siga para a seguinte (como o banco faz com o crédito); se não, fica a regra simples da RN1. **Fica a regra simples** (sem resposta de que antecipa); se
  antecipar, o excedente para a seguinte vira uma mudança pequena depois.
- [x] **2.** **"Sem pagamento lançado" em vez de "Vencida"?** Quem não lança os pagamentos no Velos
  veria "Vencida" em todas as faturas (o motivo de a spec 023 ter deixado isso de fora). Proposta:
  o texto neutro.
- [x] **3.** **Sem campo novo no formulário?** A regra RN1 deduz a fatura pela data, então nada muda
  no banco nem em "Pagar fatura", e vale também para os pagamentos já lançados. Proposta: sim.
