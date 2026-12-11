# Spec 017 — Painel: "Disponível" separado do "Guardado"

> **O QUE** fazer e **como saber que está pronto.** O como vai no [plan.md](plan.md).

- **Etapa do roadmap:** pós-MVP (ideia do Pedro em 2026-12-10, durante o uso real)
- **Status:** Rascunho
- **Data:** 2026-12-10
- **Ordem:** depois da [spec 016](../016-fatura-e-parcelas/spec.md), para não misturar entregas

## Problema

O cartão "Saldo total" do painel soma todas as contas que não são cartão: conta corrente, dinheiro **e
poupança**. Dinheiro guardado para um objetivo (ex.: a caixinha de uma viagem) aparece como se
estivesse livre para gastar, e a pessoa acha que tem mais folga do que tem.

Exemplo (valores fictícios): o painel mostra R$ 900,00, mas R$ 500,00 são a caixinha da viagem. O que dá
para gastar é R$ 400,00 (conta corrente + vale-refeição).

Objetivo da VISAO: **saber para onde vai o dinheiro** e **não ser surpreendido no fim do mês**.

## Histórias de usuário

- Como **usuário**, quero ver em destaque só o dinheiro que posso gastar hoje, para não contar com o que
  está guardado.
- Como **usuário**, quero ver, discreto, quanto tenho guardado e chegar às minhas poupanças com um toque.

## Escopo

### Dentro
- No painel, o número grande passa a ser **"Disponível"**: soma das contas **corrente** e **dinheiro**.
- Logo abaixo, pequeno: **"Guardado: R$ X ›"**, a soma das contas **poupança**. Ao tocar, abre a lista
  de contas na secção de poupanças.
- Sem poupança cadastrada, a linha "Guardado" não aparece.
- A dívida dos cartões continua no cartão de dívida, como hoje.

### Fora (explicitamente)
- Investimentos com rendimento, cotação ou aplicação (o Velos só tem o tipo Poupança). Por isso o nome é
  "Guardado", não "Investido".
- Um tipo de conta "Benefício" (vale-refeição) separado do disponível: fica como ideia.
- Mudar os tipos de conta ou o cálculo de saldo de cada conta.

## Regras de negócio

- **RN1 — Disponível:** soma dos saldos das contas do tipo **conta corrente** e **dinheiro** (incluindo
  as negativas). Pode ser negativo, e aí aparece como "Saldo negativo de −R$ X", como hoje.
- **RN2 — Guardado:** soma dos saldos das contas do tipo **poupança**.
- **RN3 — Cartão de crédito:** continua fora dos dois números (é dívida).
- **RN4 — Texto de apoio:** abaixo do disponível, "Somando N contas, sem poupança e cartão" (N = contas
  corrente + dinheiro).

## Telas e estados

| Tela | Rota | Estados obrigatórios | Observações |
|---|---|---|---|
| Painel | `/painel` | loading (skeleton) · sem contas · erro · sucesso | "Disponível" grande; "Guardado: R$ X ›" pequeno, link para `/contas` na secção Poupanças. |

Em 375 px a linha "Guardado" cabe numa linha só. Textos em português do Brasil, com acento.

## Critérios de aceite

- [ ] **CA1** — Com a conta corrente R$ 350,00, o vale-refeição R$ 50,00, outra conta R$ 0,00 e a caixinha
  R$ 500,00, o painel mostra "Disponível R$ 400,00" e "Guardado: R$ 500,00".
- [ ] **CA2** — Tocar em "Guardado" abre a lista de contas na secção de poupanças.
- [ ] **CA3** — Sem nenhuma poupança, a linha "Guardado" não aparece.
- [ ] **CA4** — Disponível negativo aparece com sinal e o texto "Saldo negativo", não só em vermelho.
- [ ] **CA-seg** — Os valores só somam contas do próprio usuário (RLS).
- [ ] **CA-a11y** — Funciona em 375 px, nos dois temas; o link "Guardado" tem nome acessível e área de
  toque de pelo menos 44 px.
- [ ] **CA-build** — `dotnet build api`, `dotnet test api`, e `typecheck`, `lint` e `build` do `web` passam.

## Perguntas em aberto

- [ ] **1.** O vale-refeição (benefício) entra no disponível? Proposta: sim, por agora; um tipo "Benefício" fica
  para depois.
- [ ] **2.** O nome: "Disponível" ou manter "Saldo total"?
