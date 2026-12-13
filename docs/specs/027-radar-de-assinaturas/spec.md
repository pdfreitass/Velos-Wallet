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
  o atual, agrupadas pela **descrição** (sem diferença de maiúscula, minúscula e espaços, e sem o que o
  banco muda a cada mês, RN8).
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

- **RN8 — O que sai da descrição, só para comparar** (ajuste de 2026-12-12, "Sim, aprovo"): para o extrato
  importado, em que o banco escreve data, hora ou código no nome. A descrição guardada e a mostrada são
  sempre as originais.
  - **Data com ano** (`03/10/2026`, `03/10/26`) e **hora** (`14:22`, `14h22`): sempre saem.
  - **Código:** 6 dígitos ou mais seguidos, com as letras coladas neles. Números menores ficam.
  - **`dd/mm` sem ano:** só sai se bater com a data da própria despesa, de 7 dias antes até 1 dia depois.
    Havendo mais de um, só o primeiro é avaliado.
  - **Parcela fica** (`PARC 03/10`, `3 DE 10`): pode coincidir com a data num mês, nunca em três, porque o
    "de 10" só bate em outubro.
  - **Precisa sobrar um nome:** se só restarem palavras de banco (compra, cartão, Pix, débito…), a despesa
    não é agrupada por esta regra.
  - **O nome idêntico vale primeiro**, como antes; a comparação limpa só serve para o que sobrou. Duas
    mensalidades iguais com matrículas diferentes continuam duas linhas.

  Não pega: data escrita de outro jeito (`0310`, `03-10`, `03OUT`, `3/10/2026`) e código de até 5 dígitos
  que muda. Se o banco trocar a escrita da descrição depois de 3 meses iguais, a cobrança nova fica de fora
  e a tela mostra a anterior como a última, até a escrita nova ter 3 meses.

## Telas e estados

- **"Assinaturas"** (`/assinaturas`): título; uma frase ("O Velos procura despesas que se repetem todo
  mês com o mesmo nome e quase o mesmo valor. É só uma sugestão: nada é cadastrado."); um cartão com
  **"R$ X por mês · R$ Y por ano"**; a lista: nome, categoria e conta, o valor com o sinal "−" em
  `text-expense`, "Em N dos últimos 6 meses" e a próxima cobrança.
- Estados: carregando (esqueleto), vazio ("Nenhuma despesa se repetiu nos últimos 6 meses"), erro
  (com "Tentar de novo").
- **Início:** link "Ver assinaturas que se repetem", ao lado de "Ver resumo da semana".
- **Conclusão da importação** (spec 015): o mesmo link, quando entrou pelo menos um movimento.

## Critérios de aceite

- [ ] **CA1 — Repetida entra:** "Spotify" de R$ 21,90 em 4 dos últimos 6 meses aparece, com
  R$ 21,90 por mês e R$ 262,80 por ano.
- [ ] **CA2 — O mercado não entra:** "Mercado" toda semana (várias por mês) não aparece; "Farmácia"
  em 3 meses com valores de R$ 30 a R$ 120 também não.
- [ ] **CA3 — A cancelada sai:** cobrada de julho a setembro e nunca mais, não aparece em dezembro.
- [ ] **CA4 — Parcela não é assinatura:** uma compra em 10 parcelas não aparece.
- [ ] **CA5 — Totais:** a soma por mês e por ano bate com as linhas.
- [ ] **CA6 (RN8):** "COMPRA CARTAO 03/10 14:22 ACADEMIA X", "03/11 09:10" e "03/12 18:41" viram uma
  assinatura; a tela mostra a descrição original da última.
- [ ] **CA7 (RN8):** parcela importada não aparece, nem quando coincide com a data da despesa, nem quando a
  descrição traz também a data da compra.
- [ ] **CA8 (RN8):** lojas parecidas, Pix para pessoas diferentes e descrições sem nome continuam fora.
- [ ] **CA9:** três meses de extrato em OFX, ou os mesmos em CSV, com Academia 99,90, Streaming 44,90,
  Música 21,90, Nuvem 9,90 e um Mercado que varia: só as quatro, R$ 176,60 por mês e R$ 2.119,20 por ano.
- [ ] **CA-seg:** a despesa de outra pessoa nunca entra; a chave de acesso recebe 403.
- [ ] **CA-a11y:** 375 px, tema claro e escuro, valor com sinal e não só cor; estados de carregando,
  vazio e erro.

## Decisões (2026-12-12)

1. ⚑ **Só leitura, sem cadastro** (I6, decisão 2): evita o dinheiro entrar duas vezes e não
   reintroduz recorrência.
2. ⚑ **Detecção só do caso óbvio** (I6, decisão 3): nome igual e valor estável. Nome que muda a cada
   mês não é pego, e isso está certo para uma primeira versão. **Revista em 2026-12-12 (RN8):** o que o
   banco muda (data, hora, código) deixa de separar; o resto do nome continua tendo de ser igual.
