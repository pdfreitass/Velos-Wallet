# Spec 026 — Fatura que fecha N dias antes do vencimento

> **O QUE** fazer e **como saber que está pronto.** O como vai no [plan.md](plan.md).

- **Etapa do roadmap:** pós-MVP (limitação achada na [spec 025](../025-fatura-paga/spec.md), cartão da Cresol)
- **Status:** Aprovada (2026-12-12): o Pedro pediu para realizar as ideias, "da mais fácil à mais complicada". As decisões que eram dele estão marcadas com ⚑.
- **Data:** 2026-12-12
- **Depende de:** [spec 016](../016-fatura-e-parcelas/spec.md) (fatura calculada, [ADR 0024](../../adr/0024-parcelas-agrupadas-e-fatura-calculada.md))

## Problema

O Velos fecha a fatura num **dia fixo do mês** (spec 016, RN2). Muitos bancos, como a Cresol, fecham
um **número fixo de dias antes do vencimento**. A Cresol vence no dia 7 e fecha 11 dias antes: em
27/12, 27/01 e 27/03, mas em **26/11** e **24/02**. Com dia fixo 27, uma compra em 27/11 cai em
dezembro no Velos e em janeiro no banco, e a fatura dos dois não bate.

## Histórias de usuário

- Como **usuário**, quero dizer que o meu cartão fecha "11 dias antes do vencimento", para que as
  faturas do Velos fechem no mesmo dia que as do banco, em todos os meses.

## Escopo

### Dentro
- Escolher, no cartão, **como a fatura fecha**: num dia do mês (como hoje) ou alguns dias antes do
  vencimento.
- A tela da fatura, o bloco "Faturas" do Início e a situação de pagamento (spec 025) seguem a escolha.

### Fora (explicitamente)
- Fechamento em dia útil (quando cai no fim de semana): o Velos não tem calendário de feriados.
- Descobrir o modo sozinho a partir das faturas: a pessoa escolhe.

## Regras de negócio

- **RN1 — Dois modos:** o cartão com fatura tem o **dia do vencimento** e **um** destes: o dia do
  fechamento (1 a 31) **ou** os dias antes do vencimento (**1 a 25**). Nunca os dois.
- **RN2 — Antes do vencimento:** o vencimento de cada mês é o dia escolhido (29 a 31 viram o último
  dia dos meses curtos, como na spec 016); o fechamento é o vencimento **menos N dias**. A fatura vai
  do dia seguinte ao fechamento anterior até o fechamento, e tem o nome do mês do vencimento.
- **RN3 — Nada é guardado:** as faturas são calculadas (ADR 0024). Trocar o modo muda as faturas de
  todos os meses, como já acontece ao trocar o dia do fechamento.
- **RN4 — Cartões de hoje não mudam:** quem tem dia do fechamento continua igual; o modo novo só vale
  para quem o escolher.
- ⚑ **RN5 — O limite de 25 dias:** os bancos brasileiros fecham de 5 a 15 dias antes; 25 deixa folga
  e mantém o fechamento depois do vencimento anterior.

## Telas e estados

- **Formulário do cartão:** no grupo "Fatura do cartão (opcional)", uma escolha **"Como a fatura
  fecha"**: "Num dia do mês" (padrão) ou "Dias antes do vencimento". O campo ao lado muda:
  "Dia do fechamento" ou "Dias antes do vencimento". Dica: "Alguns bancos fecham sempre o mesmo número
  de dias antes do vencimento; aí o dia do fechamento muda nos meses curtos."
- Erros com as mesmas mensagens no front e na API. Sem o fechamento, nos dois modos: "Informe também
  o fechamento da fatura" (a API não sabe qual modo está na tela).
- Trocar de modo não apaga o que foi digitado no outro campo (volta se a pessoa trocar de novo); só o
  campo do modo escolhido é conferido e enviado (revisão `qa`).

## Critérios de aceite

- [ ] **CA1 — Cresol:** vence dia 7, fecha 11 dias antes. A fatura de março/2027 vai de 28/01 a
  24/02 e vence em 07/03; a de dezembro/2026 fecha em 26/11/2026; uma compra em 27/11/2026 cai em
  janeiro/2027.
- [ ] **CA2 — Formulário:** escolher "Alguns dias antes do vencimento", salvar e reabrir: a escolha e
  o número voltam; a tela da fatura segue o modo novo.
- [ ] **CA3 — Cartão antigo:** um cartão com dia do fechamento continua com as mesmas faturas.
- [ ] **CA4 — Validação:** 0, 26 e vazio são recusados ("Escolha de 1 a 25 dias"); os dois modos
  juntos são recusados pela API e pelo banco.
- [ ] **CA-seg:** o modo de fechar segue a RLS de `accounts`: ninguém lê nem muda o de outra pessoa;
  a chave de acesso pessoal só lê (GET); os dois modos juntos são recusados pela API e pelo banco.
- [ ] **CA-a11y:** a escolha é um grupo de rádio com nome ("Como a fatura fecha"), navegável pelas
  setas; 375 px, tema claro e escuro.

## Decisões (2026-12-12)

1. ⚑ **Uma coluna nova** (`closing_days_before_due`), e não "dia do fechamento negativo" nem um texto
   com o modo: cada coluna tem um sentido só, e a check do banco garante RN1.
2. ⚑ **Padrão "Num dia do mês"** no cartão novo: é o que a maioria dos apps de banco mostra ("fecha
   dia 27").
