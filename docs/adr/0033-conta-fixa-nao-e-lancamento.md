# ADR 0033 — A conta fixa não é um lançamento

- **Status:** Aceita
- **Data:** 2026-12-26
- **Etapa:** Depois do MVP ([spec 030](../specs/030-contas-fixas/spec.md))

## Contexto

A [VISAO](../VISAO.md) deixou a recorrência fora do MVP. O Pedro pediu contas fixas: o que se repete todo mês,
o que já foi pago e o que falta. Quem importa o extrato já tem a despesa lançada; um lançamento criado sozinho
no dia do vencimento entraria duas vezes e mostraria como pago o que não foi.

## Decisão

1. **O cadastro fica em `fixed_items` e não entra em saldo, total, categoria nem limite.** Só o lançamento conta.
2. **`fixed_item_months` guarda o que aconteceu num mês:** com `transaction_id`, feita; sem ele, pulada; sem
   linha, falta. "A vencer", "hoje" e "atrasada" são calculadas na leitura, com o dia de São Paulo.
3. **O app nunca lança sozinho.** "Paguei" cria o lançamento e a ligação na mesma transação; "Já lancei" liga um
   que existe. O app sugere, e a pessoa confirma.
4. **Uma vez por mês é regra do banco:** a chave primária é (conta fixa, pessoa, mês) e o lançamento é único. A gravação
   prende a linha da conta fixa antes de olhar o mês; repetir o mesmo pedido responde que está feito.
5. **Excluir o lançamento, ou trocar o tipo dele, apaga a ligação no banco** (cascata e trigger), por qualquer caminho.

## Alternativas consideradas

- **Gerar os lançamentos futuros:** mudaria o saldo antes da hora e exigiria um "pago ou não" em toda soma do app.
- **Uma coluna `fixed_item_id` em `transactions`:** não guarda o mês (a de novembro pode ser paga em dezembro) nem o pulo.
- **Ligar sozinho pelo nome e valor:** erra com dois valores iguais, e o erro passa despercebido.

## Consequências

- A comparação de nomes é feita no C#, com os lançamentos recentes; a soma do que falta é do banco (ADR 0006).
- A previsão do fim do mês poderá usar as que faltam, sem mudar as tabelas.
- Editar o valor não muda os meses já feitos: eles mostram o valor do lançamento.
