# ADR 0032 — O limite de gasto é um campo da categoria, com rota própria

- **Status:** Aceita
- **Data:** 2026-12-23
- **Etapa:** Depois do MVP ([spec 029](../specs/029-limite-por-categoria/spec.md))

## Contexto

Cada categoria de despesa passa a poder ter um limite mensal, que se repete até a pessoa mudar. Não há
limite para um mês só nem histórico de limites.

## Decisão

1. **O limite é a coluna `categories.monthly_limit_cents`** (nulo = sem limite), com `check` de valor e tipo.
2. **Grava-se em `PUT` e `DELETE /api/categories/{id}/limit`**, e não no `PUT` da categoria.
3. **A regra dos 80% existe em dois lugares:** `LimitRules` (a tela) e `claim_due_limit_alerts` (os avisos),
   sempre em inteiros. Um teste de integração compara os dois nas bordas.
4. **Os avisos enviados ficam em `category_limit_notices`**, um de cada tipo por categoria e mês, no desenho
   da `goal_notices` (0027).

## Alternativas consideradas

- **Tabela `category_limits`:** traria uma junção, mais uma política de RLS e mais uma linha na exportação,
  para guardar um número por categoria. Passa a valer a pena se um dia houver limite por mês.
- **O limite no `PUT /api/categories/{id}`:** o app instalado pode ficar aberto numa versão antiga, que não
  conhece o campo. Editar o nome apagaria o limite sem aviso.

## Consequências

- RLS, exportação e exclusão em cascata já cobrem o limite, sem código novo.
- Um mês passado não mostra limite: o de hoje podia não valer lá.
- Mudar os 80% exige mudar o C# e uma migration nova; o teste falha se só um mudar.
