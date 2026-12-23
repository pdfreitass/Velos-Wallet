# Spec 015 — Importação de extrato (OFX e CSV)

> **O QUE** fazer e **como saber que está pronto.** O como está no [plan.md](plan.md).

- **Etapa do roadmap:** pós-MVP (ideia nova de 2026-12-10, fora do [caderno](../../IDEIAS.md))
- **Status:** Em implementação (fase 1)
- **Data:** 2026-12-10

## Problema

O maior risco do produto é a pessoa esquecer de lançar e abandonar o hábito (princípio **"Registro em
segundos"** da [VISAO](../../VISAO.md)). Lançar um mês inteiro à mão, depois de dias sem abrir o app, é
exatamente o trabalho que faz desistir. O banco já tem essa lista: a pessoa exporta o extrato do
internet banking e o Velos lança tudo de uma vez, com revisão antes de gravar.

## Fases

| Fase | O que | IA | Depende de |
|---|---|---|---|
| **1 (esta spec)** | Ler OFX e CSV por código, revisar e importar | **Não** | nada novo |
| 2 | Sugerir a categoria pela descrição com o Claude (Haiku) | Sim, só texto | spec 014 (LGPD): o extrato traz nomes de terceiros |
| 3 | Ler extrato em PDF | Sim, com conferência de saldo | fase 2 |

A fase 1 não envia nada para fora do Velos. **Os valores nunca saem de um modelo de linguagem**: são lidos
do arquivo por código (regra "a IA explica, o backend calcula").

## Histórias de usuário

- Como **usuário**, quero enviar o extrato do mês que baixei do banco, para não lançar 80 transações à mão.
- Como **usuário**, quero ver e corrigir tudo antes de gravar, para não sujar o meu histórico.
- Como **usuário**, quero poder importar o mesmo arquivo de novo sem duplicar nada.

## Escopo

### Dentro
- Arquivo **OFX** (o formato que os bancos brasileiros oferecem como "Money" / "OFX") de conta e de cartão.
- Arquivo **CSV** com linha de cabeçalho que tenha colunas de data, valor e descrição.
- Escolher **uma conta do Velos** de destino por importação.
- Tela de **revisão**: cada linha com data, descrição, valor, tipo, categoria e caixa de seleção.
- **Sugestão de categoria por código**: a categoria que a pessoa já usou para a mesma descrição ou o mesmo
  nome (RN6), e a escolha que vale para o arquivo todo (RN9).
- Não importar de novo o que já foi importado; avisar quando parece já ter sido lançado à mão.

### Fora (explicitamente)
- IA (fases 2 e 3), PDF, imagem/foto do extrato.
- Ligação direta ao banco (Open Finance).
- Reconhecer **transferência entre contas próprias**: na fase 1 a pessoa desmarca uma das pontas, ou
  importa como despesa/receita.
- Guardar o arquivo: ele é lido e descartado.

## Regras de negócio

- **RN1 — Formatos:** OFX (SGML 1.x e XML 2.x) e CSV (`,` ou `;`, decimal `,` ou `.`, datas
  `dd/mm/aaaa` ou `aaaa-mm-dd`). Arquivo até **1 MB** e até **500 movimentos**. Fora disso, ou se o
  formato não for reconhecido, a tela diz o motivo e nada é importado.
- **RN2 — Sentido do valor:** valor negativo é **despesa**, positivo é **receita**. No CSV há a opção
  "valores positivos são gastos" (faturas de cartão que vêm assim). Valor zero é ignorado.
- **RN3 — As regras de sempre:** cada linha importada passa pelas mesmas validações do lançamento manual
  (spec 004): data entre 2000 e hoje, valor até R$ 999.999.999,99, descrição até 100 caracteres
  (cortada, não recusada), categoria obrigatória e do tipo certo, conta da própria pessoa.
- **RN4 — Já importada:** cada movimento leva um identificador (o `FITID` do OFX; no CSV, um resumo da
  data, do valor e da descrição). O mesmo identificador na mesma conta **nunca entra duas vezes**: a
  linha aparece como "já importada" e não pode ser marcada.
- **RN5 — Parece lançada à mão:** se já existe na conta uma transação com a mesma data, valor e tipo, a
  linha aparece **desmarcada** com o aviso "parece já lançada". A pessoa pode marcá-la.
- **RN6 — Categoria sugerida** (revista em 2026-12-13, "Sim, aprovo"): a da transação mais recente da
  pessoa, do mesmo tipo, com a **mesma descrição** (sem diferença de maiúsculas e espaços); senão, com o
  **mesmo nome limpo**; senão nenhuma, e a linha não pode ser importada sem escolher. Antes, a loja nunca
  vista recebia a última categoria usada, sem aviso, e a pessoa gravava errado sem perceber.
  - O nome limpo é a descrição sem data, hora, código de 6 dígitos ou mais e número de parcela. Aqui a
    parcela sai, ao contrário do radar (spec 027, RN8): "PARC 01/10" e "PARC 02/10" são da mesma loja.
  - Se só sobrarem palavras de banco ("PIX ENVIADO 05/10"), vale apenas a descrição idêntica.
  - O meio de pagamento fica no nome: "COMPRA DEBITO LOJA X" e "COMPRA CREDITO LOJA X" não se reconhecem.
- **RN7 — Tudo ou nada:** a importação grava as linhas marcadas numa única transação do banco. Se uma
  falhar, nenhuma fica.
- **RN9 — Escolher uma vez por nome** (2026-12-13): a categoria escolhida numa linha vale também para as
  outras linhas do arquivo com o mesmo nome limpo e o mesmo tipo que a pessoa ainda não mudou à mão. A
  tela diz quantas mudaram. Linha sem nome (só palavras de banco) não espalha nem recebe.
- **RN8 — Privado:** o arquivo não é guardado nem registado em log; só as transações confirmadas ficam.

## Telas e estados

| Tela | Rota | Estados obrigatórios | Observações |
|---|---|---|---|
| Importar extrato | `/transacoes/importar` | escolher conta e arquivo · lendo · erro de arquivo · revisão · importando · concluído | Botão "Importar extrato" na tela de transações |

Na revisão, em 375 px, cada movimento é um cartão (data, descrição, valor colorido **e** com sinal,
categoria); no topo, o resumo "N marcadas · R$ X em despesas · R$ Y em receitas".

## Critérios de aceite

- [ ] **CA1** — Dado um OFX de conta corrente, quando envio, vejo cada movimento com data, descrição e valor iguais aos do arquivo.
- [ ] **CA2** — Débitos viram despesa e créditos viram receita; no CSV, a opção de inverter funciona.
- [ ] **CA3** — Importar o mesmo arquivo duas vezes não cria nenhuma transação nova na segunda.
- [ ] **CA4** — Uma linha com a mesma data, valor e tipo de uma transação existente vem desmarcada com aviso.
- [ ] **CA5** — Uma descrição que já categorizei antes vem com a mesma categoria.
- [ ] **CA6** — Depois de importar, os saldos e o dashboard refletem as transações novas.
- [ ] **CA7** — Arquivo inválido, grande demais ou com mais de 500 movimentos mostra o motivo e não grava nada.
- [ ] **CA8** (RN6) — Com a Academia em Saúde e a Loja V em Casa no mês anterior, "COMPRA CARTAO 03/11 09:10 ACADEMIA X" e "COMPRA CARTAO 04/11 10:00 LOJA V PARC 02/10" vêm em Saúde e em Casa.
- [ ] **CA9** (RN6) — Uma loja nunca vista vem sem categoria, e não com a última usada.
- [ ] **CA10** (RN9) — Três meses de Academia, sem histórico: escolho a categoria uma vez e as três ficam com ela; a linha que mudei à mão não é alterada.
- [ ] **CA11** (RN6, RN9) — Pix para pessoas diferentes e frases de banco sem nome não herdam a categoria umas das outras.
- [ ] **CA-seg** — Não é possível importar para a conta de outra pessoa nem usar a categoria de outra pessoa (RLS + verificação na API).
- [ ] **CA-a11y** — Funciona em 375 px, nos dois temas, e despesa/receita não dependem só da cor.
- [ ] **CA-build** — Testes, `typecheck`, `lint` e `build` passam.

## Perguntas em aberto

- [x] **P1 — Categoria obrigatória também na importação?** Sim (P2 da spec 004), com a sugestão da RN6.
- [ ] **P2 — Bancos testados:** confirmar com extratos reais (Nubank, Itaú, Inter, BB, Caixa) antes de dar por concluída.
