# Spec 023 — Próxima fatura no Início

> **O QUE** fazer e **como saber que está pronto.** O como vai no [plan.md](plan.md).

- **Etapa do roadmap:** pós-MVP ([ideia I8](../../IDEIAS.md#i8--próxima-fatura-no-início), pedida pelo Pedro em 2026-12-11)
- **Status:** No ar (2026-12-11: PR #60, merge 37f39e4, deploy feito); falta a conferência no navegador (T7). CA-build verde.
- **Data:** 2026-12-11
- **Depende de:** [spec 016](../016-fatura-e-parcelas/spec.md) (fatura calculada a partir dos dias do cartão)

## Problema

O Início conta cada compra no mês da data dela (competência): a fatura de janeiro **não** aparece
como despesa de janeiro, porque essas compras já contaram em dezembro. Mas a pergunta "quanto vou
pagar no dia 7?" é real, e hoje só se responde abrindo Contas → cartão → Ver fatura.

## Histórias de usuário

- Como **usuário**, quero ver no Início quanto vou pagar de cada cartão e quando vence, para não ser
  surpreendido.
- Como **usuário**, quero chegar à fatura com um toque.

## Escopo

### Dentro
- Um bloco **"Faturas"** no Início, na coluna do "hoje" (junto dos saldos e das metas), com uma
  linha por cartão de crédito que tem dia de fechamento e de vencimento.
- Cada linha mostra o cartão, o valor e a situação; tocar abre a fatura daquele mês.
- Pagamentos feitos depois do fechamento abatem a fatura fechada **neste bloco** (RN3).

### Fora (explicitamente)
- Ligar um pagamento a uma fatura e mostrar "Paga" na tela da fatura: é a [ideia I9](../../IDEIAS.md#i9--marcar-a-fatura-como-paga).
  A tela da fatura e o botão "Pagar fatura" ficam como estão.
- Aviso de fatura vencida: sem a I9, quem não lança os pagamentos no Velos veria "vencida" sempre.
- Descontar a fatura do saldo ("Disponível"): é a [spec 017](../017-disponivel-e-guardado/spec.md), que segue em rascunho.
- Acesso pela chave de acesso (spec 022): a rota nova nasce fechada para a chave.

## Regras de negócio

- **RN1 — Que cartões entram:** só cartão de crédito **com** dia de fechamento e de vencimento (spec
  016, RN13). Sem nenhum, o bloco não aparece.
- **RN2 — Qual fatura:** seja *F* a fatura que fechou por último (a anterior à aberta, spec 016 RN3)
  e *A* a aberta (a que recebe as compras de hoje, em São Paulo).
  - Se hoje ainda não passou do vencimento de *F* **e** *F* ainda tem valor a pagar (RN3), a linha
    mostra *F*: **"Fatura de janeiro · vence em 7 de janeiro"**.
  - Senão, mostra *A*: **"Fatura de fevereiro, aberta · fecha em 27 de janeiro"**. O valor ainda pode
    crescer.
- **RN3 — Valor a pagar da fechada:** total de *F* (spec 016, RN10) menos os pagamentos ao cartão
  feitos depois do fechamento de *F* até hoje, nunca abaixo de zero. Com pagamento parcial, a linha
  diz quanto já foi pago: "Já pagou R$ 500,00 de R$ 1.200,00".
- **RN4 — Valor da aberta:** o total de *A* até agora (despesas − estornos), nunca abaixo de zero.
- **RN5 — Ordem:** vencimento mais próximo primeiro; empate, pelo nome do cartão.
- **RN6 — Destino do toque:** a tela da fatura do mês mostrado (`/contas/:id/fatura?mes=AAAA-MM`).
- **RN7 — Somas no banco:** os totais vêm somados do banco, pela mesma consulta da tela da fatura.

## Telas e estados

| Tela | Rota | Estados obrigatórios | Observações |
|---|---|---|---|
| Início | `/painel` | carregando (esqueleto) · erro (só no bloco) · sem cartão com dias (bloco some) · sucesso | Bloco "Faturas" na coluna dos saldos; não muda com o seletor de mês. |

Em 375 px cada linha cabe sem rolar de lado. Valor em destaque, situação em texto menor. A situação
é escrita, não só cor. Textos em português do Brasil, com acento.

## Critérios de aceite

- [ ] **CA1** — Cartão que fecha dia 27 e vence dia 7, em 1º de dezembro, com R$ 1.200,00 na fatura
  que fechou em 27/11 e nenhum pagamento: a linha mostra "R$ 1.200,00" e "Fatura de dezembro · vence
  em 7 de dezembro".
- [ ] **CA2** — No mesmo cenário, com um pagamento de R$ 500,00 em 30/11: "R$ 700,00" e "Já pagou
  R$ 500,00 de R$ 1.200,00".
- [ ] **CA3** — Com a fatura de dezembro paga inteira (ou depois de 7/12), a linha passa à aberta:
  "Fatura de janeiro, aberta · fecha em 27 de dezembro", com o total dela até agora.
- [ ] **CA4** — Cartão sem dias de fechamento e vencimento não aparece; sem nenhum cartão com os
  dias, o bloco não aparece.
- [ ] **CA5** — Tocar na linha abre a fatura daquele mês.
- [ ] **CA6** — Lançar, editar ou excluir uma compra no cartão atualiza o bloco sem recarregar.
- [ ] **CA-seg** — A rota só soma cartões do próprio usuário (RLS) e recusa a chave de acesso (403).
- [ ] **CA-a11y** — 375 px, dois temas; cada linha é um link com nome acessível completo e área de
  toque de pelo menos 44 px.
- [ ] **CA-build** — `dotnet build api`, `dotnet test api`, e `typecheck`, `lint` e `build` do `web` passam.

## Decisões tomadas (2026-12-11)

As duas perguntas que a ideia I8 deixou abertas:

1. **Entra na spec 017?** Não. A 017 tem perguntas próprias ainda abertas (vale-refeição, nome
   "Disponível"); juntar atrasaria as duas. A fatura no "Disponível" fica para a 017.
2. **Qual fatura mostrar?** A fechada enquanto não vence e ainda há valor a pagar; depois, a aberta
   (RN2). Os pagamentos depois do fechamento abatem a fechada (RN3), para quem paga antes do
   vencimento não continuar a ver o valor cheio.
