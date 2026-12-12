# Spec 027 — Radar de assinaturas

> **O QUE** fazer e **como saber que está pronto.** O como vai no [plan.md](plan.md).

- **Etapa do roadmap:** pós-MVP ([ideia I6](../../IDEIAS.md#i6--radar-de-assinaturas-do-usuário))
- **Status:** Aprovada (2026-12-12): o Pedro pediu para realizar as ideias, "da mais fácil à mais complicada". As decisões que eram dele estão marcadas com ⚑.
- **Data:** 2026-12-12
- **Depende de:** nada novo (lê as despesas que já existem)

## Problema

Assinatura esquecida é o gasto que mais dói quando se descobre, e some no extrato porque cada uma é
pequena. O Velos já tem as despesas de cada mês; falta juntar as que se repetem e mostrar quanto
custam **por ano**.

## Histórias de usuário

- Como **usuário**, quero ver as despesas que se repetem todo mês (streaming, música, nuvem,
  academia) e quanto elas somam por mês e por ano, para decidir o que cancelar.

## Escopo

### Dentro
- Uma tela **"Assinaturas"** que **sugere**, a partir das despesas dos últimos 6 meses, as que parecem
  assinatura, com o total por mês e por ano.
- Um link no Início: "Ver assinaturas que se repetem".

### Fora (explicitamente)
- ⚑ **Cadastrar assinatura**, status (ativa, pausada), calendário de cobranças e aviso de cobrança:
  exigiriam recorrência, que está fora do escopo do MVP (VISAO; X6). O radar **só lê**.
- ⚑ **Logotipo** do serviço (uso de marca, I6 decisão 4): só o nome que a pessoa lançou.
- ⚑ **"Não é assinatura"** (esconder uma sugestão): pediria uma tabela nova. Fica para uma versão
  seguinte, se a lista errar muito.

## Regras de negócio

- **RN1 — O que entra:** despesas (não parcelas, não transferências) dos **últimos 6 meses**, contando
  o atual, agrupadas pela **descrição** (sem diferença de maiúscula, minúscula e espaços).
- **RN2 — O que parece assinatura** (todas juntas):
  - aparece em **3 meses ou mais** dos 6;
  - **uma vez por mês** (uma cobrança a mais nos 6 meses é tolerada: um estorno, uma duplicada);
  - o maior valor é no máximo **25 % maior** que o menor (reajuste de preço passa; o mercado do mês
    não);
  - cobrada **neste mês ou no anterior** (a que parou há dois meses provavelmente foi cancelada).
- **RN3 — Valor:** o da **última** cobrança. Por ano = 12 × esse valor. Os totais somam todas as
  sugestões. Tudo somado no banco.
- **RN4 — Próxima cobrança:** a última mais um mês (dia 31 vira o último dia do mês curto). Se essa
  data já passou, a tela diz que ainda não foi lançada. Limitação: a que cobra no dia 31 e caiu em
  28/02 fica prevista para 28/03, até 3 dias antes da cobrança real.
- **RN5 — Só sugestão:** nada é cadastrado nem muda em outra tela; o texto da tela diz isso.
- **RN6 — Privacidade:** só os dados da própria pessoa (RLS + filtro pelo usuário). A rota é fechada
  para a chave de acesso (como o resumo da semana).
- **RN7 — Limite:** no máximo 50 sugestões, as de maior valor primeiro. Os totais e a contagem são os
  de todas; passando de 50, a tela diz que a lista mostra as 50 maiores.

## Telas e estados

- **"Assinaturas"** (`/assinaturas`): título; uma frase ("O Velos procura despesas que se repetem todo
  mês com o mesmo nome e quase o mesmo valor. É só uma sugestão: nada é cadastrado."); um cartão com
  **"R$ X por mês · R$ Y por ano"**; a lista: nome, categoria e conta, o valor com o sinal "−" em
  `text-expense`, "Em N dos últimos 6 meses" e a próxima cobrança.
- Estados: carregando (esqueleto), vazio ("Nenhuma despesa se repetiu nos últimos 6 meses"), erro
  (com "Tentar de novo").
- **Início:** link "Ver assinaturas que se repetem", ao lado de "Ver resumo da semana".

## Critérios de aceite

- [ ] **CA1 — Repetida entra:** "Spotify" de R$ 21,90 em 4 dos últimos 6 meses aparece, com
  R$ 21,90 por mês e R$ 262,80 por ano.
- [ ] **CA2 — O mercado não entra:** "Mercado" toda semana (várias por mês) não aparece; "Farmácia"
  em 3 meses com valores de R$ 30 a R$ 120 também não.
- [ ] **CA3 — A cancelada sai:** cobrada de julho a setembro e nunca mais, não aparece em dezembro.
- [ ] **CA4 — Parcela não é assinatura:** uma compra em 10 parcelas não aparece.
- [ ] **CA5 — Totais:** a soma por mês e por ano bate com as linhas.
- [ ] **CA-seg:** a despesa de outra pessoa nunca entra; a chave de acesso recebe 403.
- [ ] **CA-a11y:** 375 px, tema claro e escuro, valor com sinal e não só cor; estados de carregando,
  vazio e erro.

## Decisões (2026-12-12)

1. ⚑ **Só leitura, sem cadastro** (I6, decisão 2): evita o dinheiro entrar duas vezes e não
   reintroduz recorrência.
2. ⚑ **Detecção só do caso óbvio** (I6, decisão 3): nome igual e valor estável. Nome que muda a cada
   mês não é pego, e isso está certo para uma primeira versão.
