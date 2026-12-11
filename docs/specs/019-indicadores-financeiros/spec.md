# Spec 019 — Indicadores financeiros no Início

> **O QUE** fazer e **como saber que está pronto.** O como vai no [plan.md](plan.md).

- **Etapa do roadmap:** pós-MVP (ideia I3, primeira parte: indicadores; notícias ficam para depois)
- **Status:** Aprovada (2026-12-11, junto com a [spec 020](../020-tres-avisos/spec.md))
- **Data:** 2026-12-11
- **Decisão técnica:** [ADR 0026](../../adr/0026-indicadores-do-banco-central.md)

## Problema

O Velos mostra o dinheiro da pessoa, mas nada do mundo em volta: quanto está o dólar, a Selic, a
inflação. Esses números ajudam a ler o próprio mês e são o conteúdo do aviso das 10h (spec 020).

## Escopo

### Dentro
- Quatro indicadores **públicos**, do **Banco Central do Brasil** (API SGS, grátis, sem chave):
  | Indicador | Série SGS | Unidade | Frequência |
  |---|---|---|---|
  | Meta Selic (Copom) | 432 | % ao ano | diária |
  | CDI anualizado, base 252 | 4389 | % ao ano | diária (dias úteis) |
  | IPCA acumulado em 12 meses | 13522 | % | mensal (IBGE) |
  | Dólar (venda), PTAX | 1 | R$ | diária (dias úteis) |
- `GET /api/indicators` (privado, como o resto da API).
- Bloco **"Indicadores"** no Início, depois das metas, com a fonte.

### Fora (explicitamente)
- **Notícias**: exigem uma fonte com licença para uso num app.
- Gráficos, histórico, outras moedas, Ibovespa (o BCB não publica a bolsa no SGS).
- Qualquer **recomendação de investimento**: o app só informa.

## Regras de negócio

- **RN1 — Sempre com a data.** Cada número aparece com a data a que se refere (o CDI e o dólar do último
  dia útil publicado; o IPCA, do último mês fechado). O horário de publicação da PTAX não foi confirmado
  na documentação, então nunca se escreve "hoje" nem "ontem": mostra-se a data.
- **RN2 — Nunca uma data futura.** A série da meta Selic traz o valor vigente até à próxima reunião do
  Copom; só conta o último valor com data **até hoje** (São Paulo).
- **RN3 — Falha não derruba nada.** Se o BCB não responder, o indicador que falta só some. Sem nenhum,
  o bloco diz "Os indicadores não estão disponíveis agora" e o resto do Início segue normal.
- **RN4 — Memória.** Um valor bom vale 1 hora. Depois de uma falha, espera 5 minutos antes de tentar de
  novo e, até lá, mostra o último valor bom.
- **RN5 — Sem dados da pessoa.** O pedido ao BCB não leva nada da pessoa: as quatro séries são as mesmas
  para todos.

## Critérios de aceite

- **CA1** — O Início mostra Selic, CDI, IPCA 12 meses e dólar, com valores em pt-BR, a data de cada um
  e "Fonte: Banco Central do Brasil".
- **CA2** — Com o BCB fora do ar, o Início abre e o bloco mostra a mensagem de indisponível.
- **CA3** — Os valores conferem com o site do BCB no mesmo dia.
- **CA-seg** — `GET /api/indicators` exige sessão; o cliente HTTP só fala com `api.bcb.gov.br`, sem
  seguir redirecionamentos, com timeout de 5 s e resposta limitada a 256 KB.
- **CA-a11y** — Lista de descrição (`dl`) com rótulo e valor; carregamento anunciado.
- **CA-build** — `dotnet build api` sem avisos, `dotnet test api`; em `web`, typecheck, lint, testes e build.
