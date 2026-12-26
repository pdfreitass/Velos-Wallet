# Spec 029 — Limite de gasto por categoria

> **O QUE** fazer e **como saber que está pronto.** O como está no [plan.md](plan.md).

- **Etapa do roadmap:** pós-MVP. É o [X1 da auditoria](../../audit/08-implementation-roadmap.md) (orçamentos por categoria), que a [spec 024](../024-alertas-metas-e-resumos/spec.md) deixou de fora.
- **Status:** Aprovada pelo Pedro em 2026-12-23 ("Sim, aprovo"), com as três decisões. Parte (a) no ar desde 2026-12-23 (PR #78). Parte (b) construída, à espera de publicação.
- **Data:** 2026-12-23

## Problema

O Velos mostra para onde o dinheiro **foi**. Na hora de gastar, não responde "ainda posso?". O alerta da
spec 024 olha o mês inteiro contra a média, e não diz qual categoria passou nem quanto resta. Objetivo da
[VISAO](../../VISAO.md): não ser surpreendido no fim do mês.

## Histórias de usuário

- Como **usuário**, quero definir quanto posso gastar por mês em Mercado, para saber quanto ainda resta.
- Como **usuário**, quero ser avisado antes de passar do limite, enquanto ainda dá para frear.
- Como **usuário**, quero partir do que já gasto, em vez de inventar um número.

## Escopo

### Dentro
- Um **limite mensal** por categoria de despesa, que se repete todo mês até mudar.
- Tela **Limites**: por categoria, quanto gastou, o limite e quanto resta ou passou; definir, mudar e tirar.
- **Sugestão** pela média dos últimos 3 meses completos; a pessoa aceita ou escreve outro valor.
- Bloco **"Limites do mês"** no Início, com as 3 categorias mais perto do limite.
- Um **aviso por notificação** ao chegar perto e outro ao passar, com interruptor próprio.

### Fora (explicitamente)
- Limite só para um mês, sobra que passa para o mês seguinte, limite por conta ou para o total do mês.
- Histórico de limites: um mês passado não mostra limite, porque o de hoje podia não valer lá.
- Impedir o lançamento: o limite avisa, nunca bloqueia.
- Ver ou mudar limites pela chave de acesso (assistente do Telegram).

## Regras de negócio

- **RN1 — O limite:** maior que zero e até o teto de valor do app, só em categoria de **despesa**, no máximo
  um por categoria. "Sem categoria" não tem limite. Excluir a categoria exclui o limite.
- **RN2 — O gasto:** a soma das despesas da categoria no mês corrente (Brasília), **igual à do Início**:
  compra no cartão e parcela contam no mês da data delas, lançamentos com data futura dentro do mês
  incluídos. Transferência não conta. Uma receita (um estorno, por exemplo) não diminui o gasto.
- **RN3 — As situações:**

  | Situação | Quando | Texto |
  |---|---|---|
  | Dentro | menos de 80% do limite | "Restam R$ X" |
  | Perto | de 80% a 100% | "Perto do limite · restam R$ X" |
  | Passou | mais de 100% | "Passou R$ X do limite" |

- **RN4 — Ordem:** do maior percentual usado para o menor; empate, por nome. No Início, só as 3 primeiras.
- **RN5 — Sugestão:** a média mensal da categoria nos últimos 3 meses completos, a mesma conta da
  [spec 012](../012-simulacao-de-corte/spec.md) (RN1). Sem histórico, não há sugestão. Nunca é gravada sozinha.
- **RN6 — Avisos:** das **18:00 às 19:59** de Brasília, **no máximo um por dia**. Cada categoria gera no
  máximo um "perto" e um "passou" por mês. Se já passou sem ter saído o "perto", só o "passou" sai. Com
  várias categorias no mesmo dia, sai uma notificação só, com o caso mais grave. Mudar o limite no meio do
  mês não repete um aviso que já saiu.
- **RN7 — Privacidade:** a notificação **não diz a categoria nem o valor** (spec 024, RN1). O toque abre a
  tela Limites, onde a pessoa vê qual é. Tem lugar próprio na tela do aparelho: o lembrete da noite não a
  substitui antes de ser lida; um aviso de limite novo substitui o anterior.
- **RN8 — Interruptor** próprio na página Notificações, ligado por padrão. Quem não tem limite não recebe nada.

## Telas e estados

| Tela | Rota | Estados obrigatórios | Observações |
|---|---|---|---|
| Limites | `/limites` | carregando · sem limites · sem categorias de despesa · erro · sucesso | Primeiro as categorias com limite; abaixo, as sem limite, com "Definir". Definir, mudar e tirar num diálogo. |
| Início | `/painel` | carregando · erro · sucesso | O bloco só aparece no mês corrente. Sem limites, só o link "Definir limites de gasto". |
| Notificações | `/notificacoes` | os de hoje | Interruptor "Limites de gasto". |

A cor da barra acompanha a situação, mas a situação está sempre **em texto**. Em 320 e 375 px, nos dois temas.

## Critérios de aceite

- [ ] **CA1** — Limite de R$ 500 em Mercado e R$ 320 gastos no mês: a tela mostra "R$ 320,00 de R$ 500,00" e "Restam R$ 180,00". Uma despesa nova de R$ 100 muda para "Perto do limite · restam R$ 80,00".
- [ ] **CA2** — Com R$ 500,00 gastos, aparece "Perto do limite · restam R$ 0,00"; com R$ 500,01, "Passou R$ 0,01 do limite".
- [ ] **CA3** — O gasto de cada categoria é igual ao de "Gastos por categoria" no Início, com compra no cartão, parcela e data futura no mês.
- [ ] **CA4** — Uma categoria com média de R$ 480 nos 3 meses anteriores sugere R$ 480,00; uma sem histórico não sugere nada; nada é gravado sem confirmar.
- [ ] **CA5** — Ao virar o mês, o gasto volta a zero e o limite continua. Num mês passado do Início, o bloco não aparece.
- [ ] **CA6** — Com 80% gastos, chega um aviso entre 18h e 20h; ao passar, chega outro num dia seguinte; nenhum dos dois se repete no mês. Duas categorias no mesmo dia geram uma notificação só.
- [ ] **CA7** — Desligar "Limites de gasto" corta só esse aviso.
- [ ] **CA8** — Limite zero, negativo, acima do teto ou em categoria de receita é recusado com o motivo.
- [ ] **CA9** — Editar o nome ou a cor da categoria não apaga o limite.
- [ ] **CA-seg** — Ninguém lê nem muda o limite de outra pessoa (RLS e verificação na API); a chave de acesso recebe 403; nenhum texto de notificação tem valor nem categoria.
- [ ] **CA-lgpd** — O limite e os avisos enviados saem na exportação de dados e somem ao encerrar a conta; a política de privacidade os menciona.
- [ ] **CA-a11y** — Funciona em 320 e 375 px, nos dois temas, e nada depende só da cor.
- [ ] **CA-build** — `dotnet build` e `dotnet test` da API; `typecheck`, `lint`, `test` e `build` do `web`.

## Decisões aprovadas pelo Pedro (2026-12-23)

- [x] **1. "Perto" começa em 80%** do limite, igual para todas as categorias.
- [x] **2. Os avisos saem entre 18h e 20h**: o dia já tem lançamentos, e é uma janela que nenhum outro aviso fixo usa.
- [x] **3. A notificação não diz a categoria** (RN7), como os avisos que já existem.
