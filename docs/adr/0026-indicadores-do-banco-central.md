# ADR 0026 — Indicadores do Banco Central, com memória na API

- **Status:** Aceita
- **Data:** 2026-12-11
- **Etapa:** Depois do MVP ([spec 019](../specs/019-indicadores-financeiros/spec.md), usada pela [spec 020](../specs/020-tres-avisos/spec.md))

## Contexto

O Início e o aviso das 10h precisam de dólar, Selic, CDI e inflação. Era preciso escolher **a fonte**,
**quem a consulta** (navegador ou API) e **o que fazer quando ela falha**.

## Decisão

1. **Fonte: o SGS do Banco Central** (`api.bcb.gov.br`), oficial, grátis e sem chave. Séries 432 (meta
   Selic), 4389 (CDI anualizado base 252), 13522 (IPCA 12 meses, IBGE) e 1 (dólar venda, PTAX). Os
   códigos foram conferidos nos metadados de cada série em 2026-12-11.
2. **Quem consulta é a API**, não o navegador: o agendador precisa dos mesmos números, o navegador não
   fala com mais um domínio, e a memória fica num só lugar.
3. **Sempre com filtro de datas** e só o último valor com data até hoje: o BCB exige filtro nas séries
   diárias, e sem filtro a série 432 devolve uma data futura.
4. **Memória por processo** (`IndicatorsCache`, singleton): 1 hora para um valor bom; 5 minutos de
   espera depois de uma falha, servindo o último valor bom. Sem Redis nem tabela: os números são públicos
   e baratos de pedir de novo depois de um reinício.
5. **Falha não é erro.** O provedor nunca lança: o indicador que falta só some, e o aviso das 10h não
   sai se não houver nenhum (RN3 da spec 020).
6. **Cliente HTTP fechado:** só `https://api.bcb.gov.br/`, sem redirecionamentos, timeout de 5 s,
   resposta até 256 KB.

## Alternativas consideradas

- **Navegador chamando o BCB:** mais um domínio na CSP, sem memória partilhada, e o agendador teria de
  consultar à parte. Rejeitada.
- **APIs de terceiros (cotações em tempo real):** exigem chave e contrato, e o dólar comercial ao vivo
  não é necessário para um aviso diário. Rejeitada por agora.
- **Guardar os indicadores no Postgres:** mais uma migração e um job para dados públicos que se pedem
  de novo em milissegundos. Rejeitada.

## Consequências

- O horário em que a PTAX do dia é publicada **não está confirmado** na documentação: o texto mostra a
  data do dólar e nunca "hoje" ou "ontem".
- Se o BCB mudar o formato, os indicadores somem (e um aviso fica no log por série); o resto do app segue.
- Notícias continuam fora: exigem uma fonte com licença.
