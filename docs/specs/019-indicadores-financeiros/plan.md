# Plano — Spec 019: indicadores financeiros

> **COMO** fazer a [spec](spec.md). Decisão de fonte e memória na [ADR 0026](../../adr/0026-indicadores-do-banco-central.md).

## Camadas

| Camada | O quê |
|---|---|
| Domínio | `IndicatorKind` e `Indicator(Kind, Value, ReferenceDate)` |
| Aplicação | `IIndicatorsProvider` (nunca lança por falha da fonte) e `GetIndicatorsHandler` → `IndicatorsView` com nomes estáveis (`selic`, `cdi`, `ipca12m`, `dollar`) |
| Infra | `BcbSgsClient` (HTTP tipado), `IndicatorsCache` (singleton, por processo), `BcbIndicatorsProvider` (scoped) |
| API | `IndicatorsController` → `GET /api/indicators` |
| Web | `features/indicators`: `useIndicators` (staleTime 30 min), `formatIndicator`, `IndicatorsHomeBlock` no Início |

## Pedido ao BCB

`https://api.bcb.gov.br/dados/serie/bcdata.sgs.{código}/dados?formato=json&dataInicial=dd/MM/aaaa&dataFinal=dd/MM/aaaa`

- **Sempre com filtro de datas** (o BCB exige nas séries diárias desde 2025; o máximo é 10 anos).
- Janela: 15 dias nas diárias (cobre feriados emendados); 180 dias no IPCA (sai com ~2 meses de atraso).
- Resposta: `[{"data":"10/12/2026","valor":"5.7344"}]`. `valor` é texto com **ponto** decimal; lê-se
  com `InvariantCulture` e sem separador de milhar (uma vírgula invalida a linha em vez de virar 57344).
- Fica o ponto mais recente com data ≤ hoje (São Paulo).

## Memória

`ConcurrentDictionary<IndicatorKind, Entry(Last, NextCheck)>` com `TimeProvider`: sucesso → próxima
consulta em 1 h; falha → em 5 min, guardando o último valor bom. O singleton não depende do cliente HTTP
(o `HttpClient` tipado é transitório e não pode viver num singleton).

## Testes

- Infra (sem rede): leitura das quatro séries com a URL e o filtro certos, data futura ignorada, falha
  por status, exceção e HTML; memória de 1 h e último valor bom depois de uma falha; linhas inválidas.
- Aplicação: ordem e nomes da resposta; lista vazia sem erro.
- Web: formatação pt-BR, arredondamento do dólar, inflação negativa.
- Prova manual: as quatro URLs reais responderam no formato esperado em 2026-12-11.
