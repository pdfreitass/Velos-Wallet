# Spec 030 — Contas fixas

> **O QUE** fazer e **como saber que está pronto.** O como está no [plan.md](plan.md).

- **Etapa do roadmap:** pós-MVP. Traz a recorrência, que a [VISAO](../../VISAO.md) deixou fora do MVP (X6), a pedido do Pedro.
- **Status:** Aprovada pelo Pedro em 2026-12-26 ("Sim, aprovo"), com as três decisões recomendadas. Parte (a) construída, à espera de publicação.
- **Data:** 2026-12-26
- **Depende de:** nada novo. Prepara a previsão do fim do mês, que é a melhoria seguinte.

## Problema

O Velos mostra o que já aconteceu. Não responde "o que ainda falta pagar este mês?" nem "o salário já
entrou?". A tela Assinaturas descobre o que se repetiu, mas não deixa cadastrar nem diz o que falta.

## Histórias de usuário

- Como **usuário**, quero cadastrar uma vez o que se repete todo mês (academia, aluguel, salário), para não depender da memória.
- Como **usuário**, quero ver o que já foi pago e quanto ainda falta no mês.
- Como **usuário**, quero marcar "Paguei" e ter a despesa lançada, sem digitar tudo de novo.
- Como **usuário**, quero ser lembrado antes do vencimento.

## Escopo

### Dentro
- **Cadastro:** nome, tipo (pagar ou receber), valor, dia do mês, conta ou cartão e categoria (opcional). Editar, pausar e excluir.
- Tela **Contas fixas**, com o mês atual: a pagar, a receber e quanto falta de cada um.
- **"Paguei" / "Recebi"**, que faz o lançamento; e **"Já lancei"**, que liga a um lançamento que existe.
- **"Pular este mês"**, para quando não houve cobrança.
- Bloco no Início e atalho "Cadastrar como conta fixa" na tela Assinaturas.
- Lembrete por notificação, com interruptor próprio.

### Fora (explicitamente)
- Repetição que não seja mensal (semanal, anual) e data de término.
- Transferência fixa entre contas, como guardar dinheiro todo mês.
- Lançamento ou pagamento automático: o app nunca lança sozinho nem paga nada.
- Previsão do saldo no fim do mês: vem na spec seguinte.
- Ver ou mudar contas fixas pela chave de acesso (assistente do Telegram).

## Regras de negócio

- **RN1 — Conta fixa não é lançamento.** Ela não muda saldo, total do mês, categoria nem limite. Só o
  lançamento conta. É isso que impede o dinheiro de entrar duas vezes.
- **RN2 — Vencimento:** dias 29, 30 e 31 viram o último dia nos meses mais curtos.
- **RN3 — Começo:** vale desde o mês atual; se o dia já passou, a partir do mês seguinte. A pessoa pode trocar ao cadastrar.
- **RN4 — Situações no mês:**

  | Situação | Quando | Texto (a pagar · a receber) |
  |---|---|---|
  | A vencer | antes do dia | "Vence dia 10" · "Previsto para dia 5" |
  | Hoje | no dia | "Vence hoje" · "Previsto para hoje" |
  | Atrasada | passou o dia sem confirmação | "Venceu dia 10" · "Era para dia 5" |
  | Feita | há lançamento ligado | "Paga em 10/01" · "Recebido em 05/01" |
  | Pulada | a pessoa pulou o mês | "Pulada este mês" |

- **RN5 — "Paguei" / "Recebi":** mostra valor e data já preenchidos, que a pessoa pode mudar (a conta de luz
  varia). Ao confirmar, cria um lançamento normal ligado à conta fixa. No cartão, entra como compra na fatura.
- **RN6 — "Já lancei":** mostra os lançamentos do mês do mesmo tipo, com os mais parecidos em nome e valor
  primeiro. Havendo um bem parecido, a tela pergunta "É este?". A ligação só acontece com o toque da pessoa.
- **RN7 — Uma vez por mês:** cada conta fixa tem no máximo um lançamento ligado por mês, e um lançamento só
  serve a uma conta fixa. Tocar duas vezes em "Paguei" não lança duas vezes. Excluir o lançamento, ou desfazer
  a ligação, faz a conta voltar a "falta".
- **RN8 — Quanto falta:** soma do valor cadastrado das que não foram feitas nem puladas, separada em a pagar e a receber.
- **RN9 — Mês anterior:** a que ficou sem confirmação no mês passado aparece no alto, até ser confirmada ou pulada. Não entra na soma do mês atual.
- **RN10 — Mudanças:** editar vale para o mês atual, se ainda não foi feita, e para os seguintes. Pausar ou
  excluir não apaga lançamento nenhum. Excluir a conta bancária ou o cartão exclui as contas fixas dele, e a tela avisa antes.
- **RN11 — Lembrete:** na véspera, às 9h, uma notificação por dia, mesmo com várias contas. Só para as que
  são a pagar e ainda não foram feitas nem puladas. Não diz nome nem valor (spec 024, RN1). O toque abre a tela.
- **RN12 — Limites:** valor e nome com os tetos do app; até 100 contas fixas por pessoa.

## Telas e estados

| Tela | Rota | Estados obrigatórios | Observações |
|---|---|---|---|
| Contas fixas | `/contas-fixas` | carregando · vazio · erro · sucesso | Primeiro as atrasadas, depois por dia; feitas e puladas no fim. |
| Cadastrar e editar | `/contas-fixas/nova`, `/contas-fixas/:id` | carregando · sem conta cadastrada · erro · salvando | A partir de Assinaturas, vem preenchido. |
| Início | `/painel` | carregando · erro · sucesso | Só no mês atual: quanto falta pagar e as 3 próximas. Sem nenhuma, um link para cadastrar. |
| Notificações | `/notificacoes` | os de hoje | Interruptor "Contas a vencer", ligado por padrão. |

A situação está sempre em texto, nunca só na cor. Em 320 e 375 px, nos dois temas.

## Critérios de aceite

- [ ] **CA1** — Academia de R$ 99,90 no dia 10 e salário de R$ 3.000,00 no dia 5: antes do dia 5, a tela mostra "Falta pagar R$ 99,90" e "Falta receber R$ 3.000,00", e o saldo não muda.
- [ ] **CA2** — "Paguei" na academia cria uma despesa de R$ 99,90, ela aparece em Transações e o que falta pagar vai a zero.
- [ ] **CA3** — Mudar o valor para R$ 110,00 em "Paguei" lança R$ 110,00; no mês seguinte o previsto continua R$ 99,90.
- [ ] **CA4** — Com a academia já importada do extrato, "Já lancei" a mostra em primeiro, e o total de despesas não muda ao ligar.
- [ ] **CA5** — Dois toques seguidos em "Paguei", ou dois aparelhos ao mesmo tempo, criam um lançamento só.
- [ ] **CA6** — Excluir o lançamento ligado devolve a conta fixa para "falta".
- [ ] **CA7** — Conta no dia 31 vence em 28 de fevereiro e volta a 31 em março.
- [ ] **CA8** — Pular tira a conta da soma só naquele mês; pausar tira dos próximos; nada é apagado de Transações.
- [ ] **CA9** — Na véspera do vencimento chega um aviso só às 9h, mesmo com três contas; se já foi paga, não chega. Desligar o interruptor corta só esse aviso.
- [ ] **CA-seg** — Ninguém lê, muda ou liga conta fixa ou lançamento de outra pessoa (RLS e API); a chave de acesso recebe 403.
- [ ] **CA-lgpd** — As contas fixas saem na exportação e somem ao encerrar a conta; a política de privacidade as menciona.
- [ ] **CA-a11y** — Funciona em 320 e 375 px, nos dois temas, e nada depende só da cor.
- [ ] **CA-build** — `dotnet build` e `dotnet test` da API; `typecheck`, `lint`, `test` e `build` do `web`.

## Entrega em duas partes

1. **(a) Cadastro e tela:** tudo, menos o lembrete.
2. **(b) Lembrete** no celular, com a parte (a) já no ar.

## Decisões para o Pedro

- [x] **1. O app não lança sozinho.** A pessoa confirma com "Paguei". Recomendado: lançar no dia, sem confirmar, mostraria como pago o que não foi e duplicaria com o extrato importado.
- [x] **2. Com extrato importado, o app sugere e a pessoa confirma com um toque.** Recomendado: ligar sozinho erraria quando há dois valores iguais.
- [x] **3. O lembrete sai na véspera, às 9h**, só para o que é a pagar. Alternativas: no próprio dia, ou três dias antes.
