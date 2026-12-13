# Spec 028 — Velos Score

> **O QUE** fazer e **como saber que está pronto.** O como vai no plan.md, depois da aprovação.

- **Etapa do roadmap:** pós-MVP ([ideia I4](../../IDEIAS.md#i4--velos-score))
- **Status:** Rascunho, **adiada para fevereiro de 2027** (decisão do Pedro, 2026-12-12). As outras decisões marcadas com ⚑ ficam para essa altura, com dados reais.
- **Data:** 2026-12-12
- **Depende de:** [spec 025](../025-fatura-paga/spec.md) (a situação da fatura fechada) no ar

## Problema

O app mostra receitas, despesas, faturas e metas, cada uma na sua tela. Falta uma resposta curta para
"estou indo bem?", que explique o porquê e o que fazer para melhorar.

## Histórias de usuário

- Como **usuário**, quero uma nota de 0 a 100 dos meus últimos meses, com o motivo de cada parte, para
  saber onde mexer primeiro.
- Como **usuário com pouco histórico**, quero saber quanto falta para ter a nota, em vez de receber um
  número que não quer dizer nada.

## Escopo

### Dentro
- Uma tela **"Velos Score"** (`/score`): a nota, a palavra que a resume, as partes que a formam (com o
  motivo em texto) e a comparação com o mês anterior.
- Um link no Início. ⚑ A nota em si **não** aparece no Início.

### Fora (explicitamente)
- **IA:** a conta é feita por regra fixa, na API e no banco. Mesmos dados, mesma nota.
- **Medir o uso do app** (quantos dias a pessoa lançou): ver RN1.
- **Reserva de emergência:** o app não sabe qual conta é reserva (IDEIAS I4, ponto 4).
- Comparar com outras pessoas, ranking, medalhas, aviso push da nota.
- Análise de crédito. A tela diz isso.

## Regras de negócio

- ⚑ **RN1 — O que mede:** a saúde do dinheiro, nunca o uso do app. Quem lança uma vez por mês não perde
  ponto por isso.
- **RN2 — Renda baixa não tira ponto:** toda conta é proporção ou sim/não, nunca um valor em reais.
- ⚑ **RN3 — Quando aparece:** só com **3 meses fechados** seguidos com receita e despesa. Antes, a tela
  diz quantos faltam e não mostra número nenhum. O mês atual nunca entra.
- ⚑ **RN4 — As partes** (sobre os 3 últimos meses fechados):

  | Parte | Peso | Como se calcula |
  |---|---|---|
  | **Sobra** | 40 | (receitas − despesas) ÷ receitas. 20 % ou mais vale tudo; 0 % ou menos vale zero; entre os dois, proporcional |
  | **Meses no azul** | 20 | quantos dos 3 meses fecharam com despesas até o valor das receitas |
  | **Faturas em dia** | 20 | das faturas vencidas nos 3 meses, quantas foram pagas por inteiro até o vencimento |
  | **Metas** | 20 | das metas ativas com prazo, quantas estão no ritmo de chegar |

- **RN5 — O que não se aplica não conta:** quem não tem cartão ou meta com prazo não perde os pontos; a
  nota é a soma das partes que se aplicam, levada para a escala de 0 a 100, arredondada para inteiro.
- ⚑ **RN6 — A palavra:** 0 a 39 "Apertado", 40 a 69 "Equilibrado", 70 a 100 "Com folga". Sempre em texto
  e ícone, nunca só em cor.
- **RN7 — Sempre com saída:** abaixo da nota vem **uma** sugestão, da parte com mais pontos a ganhar
  ("Duas faturas ficaram sem pagamento lançado. Se já pagou, lance o pagamento."). Sem bronca, e nunca
  recomenda investimento ou crédito.
- **RN8 — Nada é guardado:** a nota é calculada na hora, também a do mês anterior. Corrigir um lançamento
  antigo muda as notas antigas.
- **RN9 — Privacidade:** só os dados da própria pessoa (RLS + filtro pelo usuário); rota fechada à chave
  de acesso. A política de privacidade passa a dizer que a nota existe, como é feita, e que não é vendida,
  compartilhada nem usada para crédito.

## Telas e estados

| Tela | Rota | Estados obrigatórios | Observações |
|---|---|---|---|
| Velos Score | `/score` | carregando · faltam meses · erro · sucesso | nota grande com a palavra; partes em lista com "X de Y pontos" e o motivo |

## Critérios de aceite

- [ ] **CA1 — A conta:** receitas de R$ 3.000 e despesas de R$ 2.700 em cada um dos 3 meses, sem cartão e
  sem meta, dá 20 de 40 em Sobra e 20 de 20 em Meses no azul: nota **67**, "Equilibrado".
- [ ] **CA2 — Renda não pesa:** as mesmas proporções com R$ 1.500 e com R$ 15.000 dão a mesma nota.
- [ ] **CA3 — Pouco histórico:** com 2 meses fechados, a tela diz que falta 1 mês e não mostra número.
- [ ] **CA4 — Fatura atrasada:** uma de três faturas sem pagamento até o vencimento tira um terço dos
  pontos dessa parte, e a tela diz qual foi.
- [ ] **CA5 — Sem cartão e sem meta:** as partes aparecem como "Não se aplica" e não baixam a nota.
- [ ] **CA-seg** — Um usuário não recebe nada calculado com dados de outro; a chave de acesso recebe 403.
- [ ] **CA-a11y** — Funciona em 375 e 320 px, nos dois temas, e nada depende só da cor.
- [ ] **CA-build** — `npm run typecheck`, `npm run lint` e `npm run build` passam.

## Dados que existem hoje

Ainda não há histórico de três meses fechados para conferir a nota. Com a RN3, ela só começaria a aparecer
em **fevereiro de 2027**. Os pesos da RN4 são um ponto de partida: não há com que calibrá-los.

## Perguntas em aberto (do Pedro)

- [x] **1. Construir agora ou esperar?** **Esperar até fevereiro de 2027** (2026-12-12, "Sim, em
  fevereiro"), quando houver três meses fechados para conferir a nota com dados reais.
- [ ] **2. O que medir (RN1)?** Recomendado: só a saúde do dinheiro.
- [ ] **3. Número ou só diagnóstico (RN3, RN6)?** Recomendado: número com a palavra e o motivo, depois de 3
  meses fechados, fora do Início.
- [ ] **4. Os pesos (RN4)?** Recomendado: 40, 20, 20 e 20, a rever com dados reais.
