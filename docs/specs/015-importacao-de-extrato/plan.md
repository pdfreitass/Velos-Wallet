# Plano técnico — Spec 015: Importação de extrato (fase 1)

> **COMO** implementar a [spec.md](spec.md).

## Resumo da abordagem

Dois passos, os dois na API e **sem guardar o arquivo**:

1. **Pré-visualizar** (`POST /api/imports/preview`): o front lê o arquivo, manda os bytes em base64
   com a conta escolhida; a API reconhece o formato, lê os movimentos e devolve as linhas já com tipo,
   categoria sugerida e marcas de "já importada" / "parece lançada". Não grava nada.
2. **Importar** (`POST /api/imports`): o front devolve só as linhas marcadas, já revistas; a API valida
   cada uma como um lançamento manual e grava todas numa transação do banco.

Ninguém confia no front: o passo 2 repete as validações (RN3), a verificação de conta e categoria
(RN10 da spec 004) e a regra de "já importada" no banco (índice único).

Por que base64 em JSON e não `multipart`: o cliente HTTP do front (`lib/api/client.ts`, ADR 0013) só
fala JSON, com o header CSRF. O arquivo tem no máximo 1 MB (≈1,4 MB em base64).

## Banco de dados

Migration `0014_importacao.sql`:

```sql
alter table public.transactions add column import_id text;
alter table public.transactions add constraint transactions_import_id_length
  check (import_id is null or length(import_id) between 1 and 200);
create unique index transactions_import_id_uq
  on public.transactions (account_id, import_id) where import_id is not null;
```

- Transação lançada à mão tem `import_id` nulo: nada muda para ela.
- A RLS da tabela já cobre a coluna nova; as permissões são por tabela.
- O índice único é o que garante a RN4 mesmo com duas abas a importar ao mesmo tempo
  (`on conflict do nothing`: a segunda simplesmente não insere).

## Leitura dos arquivos (Application/Imports)

Código puro, sem banco, testado com arquivos de exemplo:

- `StatementDecoder`: bytes → texto. OFX diz o charset no cabeçalho (`CHARSET:1252` ou `encoding="UTF-8"`);
  CSV tenta UTF-8 estrito e cai para Windows-1252 (o padrão dos bancos brasileiros). O provedor de
  code pages já vem com o .NET (`CodePagesEncodingProvider`), **sem pacote novo**.
- `OfxParser`: procura os blocos `<STMTTRN>` e lê `DTPOSTED`, `TRNAMT`, `FITID`, `MEMO`/`NAME`. Serve
  para SGML (OFX 1.x, tags sem fecho, o comum no Brasil) e XML (2.x). Escrito aqui, e não com uma
  biblioteca: as bibliotecas .NET de OFX estão paradas há anos, e a parte usada é pequena.
- `CsvStatementParser`: detecta o separador (`;` ou `,`) e as colunas pelo cabeçalho (data / valor /
  descrição, com variações: "Data", "Date", "Valor", "Amount", "Descrição", "Histórico", "Title"…),
  aceita aspas, decimal com vírgula ou ponto, datas `dd/mm/aaaa` e `aaaa-mm-dd`.
- Resultado comum: `StatementLine(Date, AmountCents com sinal, Description, ImportId)`. No CSV o
  `ImportId` é `csv:` + SHA-256 de data|valor|descrição|n.º de ocorrência (duas compras iguais no mesmo
  dia continuam a ser duas).

## Casos de uso (Application/Imports)

- `PreviewImportHandler`: valida tamanho e conta, decodifica, lê, aplica RN2/RN3 (linhas inválidas
  vêm marcadas com o motivo), e pede ao store: ids já importados, transações parecidas no período e o
  mapa de categorias por descrição (RN6).
- `ConfirmImportHandler`: até 500 linhas; cada uma passa pelo `TransactionInputValidator`; conta e
  categorias conferidas de uma vez no store; grava tudo numa transação (RN7). Devolve quantas entraram
  e quantas já existiam.

## Store (Infrastructure)

`IImportStore` / `ImportStore`, tudo dentro de `session.AsUserAsync` (RLS do usuário) e filtrando
pelo `userId`:

- `FindImportedAsync(userId, accountId, importIds)`
- `FindSimilarAsync(userId, accountId, from, to)` → (data, valor, tipo) existentes
- `GetCategoryHintsAsync(userId)` → descrição normalizada → categoria mais recente; última por tipo
- `ImportAsync(userId, accountId, linhas)` → `insert … on conflict (account_id, import_id) where import_id is not null do nothing`

## Categoria pelo nome limpo (RN6 e RN9, 2026-12-13)

- `BankDescription` (Domain): `Name(descrição)` devolve o nome limpo, ou nada quando só sobram palavras de
  banco. A lista dessas palavras sai do radar (`ChargeNameSql`) e fica aqui, uma só para os dois.
- `CategoryHints` recebe o histórico do mais recente para o mais antigo e guarda dois índices: a descrição
  idêntica e o nome limpo. A consulta do histórico não muda; a da "última usada por tipo" saiu.
- `POST /api/imports/preview`: cada linha ganha `nameKey` (o nome limpo, ou `null`), e o
  `suggestedCategoryId` vem `null` na loja nunca vista.
- Tela: `chooseCategory` (`review.ts`) espalha a escolha pelas linhas de mesmo `nameKey` e tipo ainda não
  mudadas à mão, e devolve quantas mudaram, para o aviso.
- Limite: o histórico lembra as 2.000 descrições diferentes mais recentes, como antes.
- Sem migration e sem pacote novo.

## Front

- Rota `/transacoes/importar` (`ImportStatementPage`), botão "Importar extrato" na tela de transações.
- `features/imports/`: `api.ts`, `ImportUpload.tsx` (conta, arquivo, opção de inverter no CSV),
  `ImportReview.tsx` (lista com caixas, categoria por linha, resumo no topo), tipos.
- Depois de importar: invalidar as queries de transações, contas e dashboard, e ir para `/transacoes`.

## Testes

- Leitores: OFX SGML e XML, cartão, charset 1252, CSV com `;` e `,`, decimal com vírgula, aspas,
  inversão de sinal, arquivo vazio, sem cabeçalho reconhecível, mais de 500 linhas.
- Handlers: RN2–RN6 com store falso; CA8 a CA11 também contra o banco, pela importação de verdade.
- API: rota exige login e CSRF (`PrivateByDefaultTests` já cobre); corpo grande demais → 400.
- Front: utilitários de resumo e o fluxo da tela com vitest.
