# Spec 020 — Três avisos por dia e ativação ao abrir o app

> **O QUE** fazer e **como saber que está pronto.** O como vai no [plan.md](plan.md).

- **Etapa do roadmap:** pós-MVP. Continua a [spec 018](../018-lembretes-push/spec.md) (I1) e usa os
  indicadores da [spec 019](../019-indicadores-financeiros/spec.md).
- **Status:** Aprovada (2026-12-11: "Perfeito, pode ser dessa forma assim")
- **Data:** 2026-12-11

## Problema

A spec 018 funcionou no iPhone, mas ativar exige achar uma aba "Lembretes", e o app avisa uma vez só,
à noite. O Pedro quer que o pedido de notificação apareça **quando a pessoa instala o app**, sem aba
própria, e três avisos por dia: o mercado de manhã, os gastos do mês à tarde e o lançamento do dia à noite.

## Limite técnico (não escondido)

O iOS **só mostra** o pedido "Velos deseja enviar notificações" **depois de um toque** da pessoa, e não
avisa o site de que foi instalado. Por isso o pedido não pode abrir sozinho: o mais perto é um **cartão
na primeira abertura pelo ícone**, com um botão que dispara o pedido do sistema.

## Escopo

### Dentro
- **Cartão de ativação** no topo do Início do app instalado (onde ele abre), até a pessoa ativar ou
  dizer "Agora não".
- **Três avisos**, todos no horário de Brasília:
  | Aviso | Quando | Texto | Toque abre |
  |---|---|---|---|
  | Mercado | 10:00, segunda a sexta | dólar, Selic e IPCA 12 meses (spec 019) | Início |
  | Gastos do mês | 15:00, todos os dias | "Já viu como estão seus gastos de dezembro?" | Início |
  | Lançar o dia | hora escolhida (padrão 21:00) | o da spec 018 | Nova transação |
- **Página "Notificações"** (`/notificacoes`), sem item no menu nem sino: chega-se por um link discreto
  na tela de Contas. Tem o aparelho (ativar, testar, desativar) e um interruptor por aviso.
- Sai o sino do cabeçalho e o item "Lembretes" do menu lateral.

### Fora (explicitamente)
- **Notícias** de verdade: exigem uma fonte com licença para uso num app (decidir depois, ideia I3).
- Hora escolhida para os avisos das 10h e das 15h (fixas).
- Mostrar o cartão no navegador comum (fora do app instalado): ali, ativa-se pela página Notificações.

## Regras de negócio

- **RN1 — Cada aviso sai no máximo uma vez por dia**, como na spec 018: marcar e enviar.
- **RN2 — Janelas.** O aviso só sai dentro da sua janela; fora dela, perde-se o do dia (não chega
  atrasado com o texto errado):
  - Mercado: 10:00 a 11:59, só de segunda a sexta ("Bom dia" depois do meio-dia não faz sentido; sem
    pregão no fim de semana).
  - Gastos do mês: 15:00 a 17:59.
  - Lançar o dia: da hora escolhida até 21:59 (spec 018).
- **RN3 — Sem dados do mercado, sem aviso.** Se nenhum indicador estiver disponível, o aviso das 10h não
  sai (nem é marcado). Um indicador que falte só some da frase.
- **RN4 — Valores.** O aviso do mercado mostra números **públicos** (dólar, Selic, IPCA). Os outros dois
  continuam **sem valores da pessoa** (regra RN4 da spec 018). Nenhum aviso recomenda investimento.
- **RN5 — Padrão ligado.** Quem ativa recebe os três; cada um desliga-se à parte na página Notificações.
- **RN6 — Cartão de ativação.** Aparece no Início quando: o app está **instalado** (aberto pelo ícone), o aparelho
  suporta push, a permissão **não foi negada**, este aparelho **ainda não recebe** e a pessoa não tocou
  em "Agora não" **neste aparelho**. "Agora não" não volta a perguntar; ativar depois é pela página.
- **RN7 — Aparelho segue a conta aberta.** Ao abrir o app, um aparelho já inscrito é regravado em nome
  de quem está logado (spec 018, RN7): quem entra depois de outra pessoa não recebe os avisos dela.
- **RN8 — O dólar vem com a data.** O aviso usa a última PTAX publicada pelo Banco Central e mostra a
  data dela ("Dólar R$ 5,73 (10/12)"). O horário de publicação da PTAX não está confirmado na
  documentação, então o texto nunca diz "hoje" nem "ontem".

## Critérios de aceite

- **CA1** — Abrir o app instalado pela primeira vez mostra o cartão; "Ativar notificações" abre o pedido
  do iPhone; aceitar faz o cartão sumir e o aparelho passa a receber.
- **CA2** — "Agora não" esconde o cartão para sempre neste aparelho.
- **CA3** — Num dia útil às 10:00, quem tem o aviso do mercado ligado recebe "Bom dia! Dólar R$ … (dd/mm) · Selic …";
  no sábado, não recebe.
- **CA4** — Às 15:00 chega "Já viu como estão seus gastos de <mês>?" e o toque abre o Início.
- **CA5** — Desligar um aviso na página Notificações corta só esse aviso.
- **CA6** — O sino e o item "Lembretes" sumiram; o link "Notificações" na tela de Contas abre a página;
  o endereço antigo `/lembretes` leva a `/notificacoes`.
- **CA-seg** — A pessoa só escreve os interruptores (`market_enabled`, `month_enabled`) e nunca as datas
  de envio; as funções novas só correm como `velos_jobs`.
- **CA-a11y** — Cartão com título e botões de 44 px com nome; interruptores com `role="switch"` e rótulo.
- **CA-build** — `dotnet build api` sem avisos, `dotnet test api`; em `web`, typecheck, lint, testes e build.
