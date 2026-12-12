# Spec 024 — Alertas de gasto, avisos de meta e resumos

> **O QUE** fazer e **como saber que está pronto.** O como vai no [plan.md](plan.md), depois da aprovação.

- **Etapa do roadmap:** pós-MVP. Fecha a [ideia I1](../../IDEIAS.md#i1--assistente-proativo-lembretes-e-resumos),
  depois da [spec 018](../018-lembretes-push/spec.md) (lembrete diário) e da [spec 020](../020-tres-avisos/spec.md) (três avisos).
- **Status:** Aprovada (2026-12-11), com as três respostas abaixo. Entrega em três partes: (a) alerta de gasto, (b) metas, (c) resumos.
  Parte (a) **no ar** desde 2026-12-11 (PR #61, migration 0026). Parte (b) **no ar** desde 2026-12-11 (PR #64, migration 0027).
  Parte (c): plano aprovado em 2026-12-11; implementada, **sem commit** (a migration 0028 ainda não foi aplicada).
- **Data:** 2026-12-11

## Problema

Hoje o Velos lembra de lançar, mas não diz nada quando algo merece atenção: o mês está mais caro que
o normal, uma meta está quase lá ou parada, ou um mês acabou. A pessoa só descobre se abrir o app no
momento certo. Objetivo da [VISAO](../../VISAO.md): **não ser surpreendido no fim do mês**.

## Histórias de usuário

- Como **usuário**, quero ser avisado quando o mês passa do meu gasto normal, para frear a tempo.
- Como **usuário**, quero um empurrão quando uma meta está quase lá, perto do prazo ou parada.
- Como **usuário**, quero um resumo da semana e do mês que acabou, sem ter de lembrar de abrir.

## Escopo

### Dentro
- **Quatro avisos novos**, todos por notificação (a mesma da spec 018), no horário de Brasília:

  | Aviso | Quando | Texto (exemplo) | Toque abre |
  |---|---|---|---|
  | Gasto acima do normal | 15:00 a 17:59, no máximo 1 vez por mês | "Seus gastos de dezembro já passaram da sua média mensal. Toque para ver onde." | Início do mês |
  | Meta | 12:00 a 13:59, no máximo 1 por semana | "Uma das suas metas está quase lá. Que tal dar o último passo?" | Metas |
  | Resumo da semana | segunda, 08:00 a 09:59 | "Seu resumo da semana passada está pronto." | Resumo da semana |
  | Resumo do mês | dia 1, 08:00 a 09:59 | "Novembro fechou. Veja como foi o seu mês." | Início do mês que fechou |

- **Tela "Resumo da semana"**: entradas, saídas e resultado da semana (segunda a domingo), as 3
  categorias com mais gasto e a comparação com a semana anterior.
- **Comparação com o mês anterior** no resumo do mês do Início: "R$ X a menos que em outubro".
- **Um interruptor por aviso** na página Notificações (spec 020), todos ligados por padrão.

### Fora (explicitamente)
- **Orçamento por categoria** e o alerta "perto do limite": não existe orçamento no Velos (X1). Fica
  para quando existir.
- Avisar de gasto real não lançado: o Velos só vê o que foi digitado (sem Open Finance).
- Escolher horário, frequência ou horário silencioso: as janelas são fixas e nenhuma sai entre 22h e 8h.
- Fuso de cada pessoa: continua Brasília para todos (decidido na spec 018).

## Regras de negócio

- **RN1 — Nunca valores na notificação.** Como na spec 018 (RN4): nada de dinheiro, nome de conta, de
  categoria ou **de meta** na tela de bloqueio. Os valores aparecem só dentro do app.
- **RN2 — Gasto acima do normal:** dispara na primeira vez no mês em que as despesas do mês corrente
  passam da **média mensal dos últimos 3 meses completos** (a mesma base da spec 012, RN1). O mês do
  primeiro lançamento da pessoa não entra na média: está incompleto e a deixaria baixa demais. Exige
  pelo menos 1 mês completo com despesa; sem histórico, não sai. No dia em que sai, o aviso das 15h
  (spec 020) não sai: no máximo uma notificação nessa janela.
- **RN3 — Metas:** no máximo um aviso de meta por semana por pessoa, na ordem de prioridade:
  1. **quase lá:** uma meta em andamento chegou a 90% do valor (uma vez por meta);
  2. **prazo chegando:** faltam 30 dias ou menos para o prazo e ela ainda não foi atingida (uma vez por meta);
  3. **parada:** nenhuma contribuição em metas em andamento há 30 dias (no máximo uma vez por mês).
     Conta como movimento a data do aporte, o dia em que ele foi lançado e a criação da meta: uma meta
     nova não está parada (plano da parte b).
- **RN4 — Resumo da semana:** a semana vai de segunda a domingo. Só sai se houve pelo menos um
  lançamento na semana; sem nada, não sai.
- **RN5 — Resumo do mês:** sai no dia 1 sobre o mês que fechou, se houve pelo menos um lançamento nele.
- **RN6 — Uma vez por janela:** cada aviso sai no máximo uma vez por período (dia, semana ou mês) e só
  dentro da sua janela; fora dela, perde-se (spec 020, RN1 e RN2).
- **RN7 — Comparação:** a diferença com o período anterior é escrita em texto ("a mais" / "a menos"),
  não só com cor. Sem período anterior com lançamentos, a comparação não aparece.

## Telas e estados

| Tela | Rota | Estados obrigatórios | Observações |
|---|---|---|---|
| Resumo da semana | `/resumo/semana` (`?inicio=AAAA-MM-DD`) | carregando · sem lançamentos · erro · sucesso | ‹ › para navegar entre semanas; link a partir do Início do mês. |
| Início | `/painel` | os de hoje | Linha nova no resumo do mês: a comparação com o mês anterior. |
| Notificações | `/notificacoes` | os de hoje | Quatro interruptores novos. |

Em 375 px, nos dois temas. Textos em português do Brasil, com acento.

## Critérios de aceite

- [ ] **CA1** — Com média de R$ 2.000 nos 3 meses anteriores, o lançamento que leva o mês a R$ 2.001
  faz chegar, entre 15h e 18h, o aviso de gasto acima do normal, sem valor no texto; o das 15h desse
  dia não chega; no resto do mês esse alerta não volta.
- [ ] **CA2** — Uma meta que chega a 90% gera o aviso "quase lá" no horário do almoço, sem o nome da
  meta; o toque abre Metas. Na mesma semana não chega outro aviso de meta.
- [ ] **CA3** — Na segunda às 8h chega o resumo da semana; o toque abre a tela com entradas, saídas,
  resultado, as 3 categorias e a comparação com a semana anterior. Semana sem lançamento: não chega.
- [ ] **CA4** — No dia 1 às 8h chega o resumo do mês; o toque abre o Início do mês que fechou, com a
  linha "R$ X a mais/a menos que em <mês>".
- [ ] **CA5** — Desligar um aviso na página Notificações corta só esse aviso.
- [ ] **CA-seg** — Cada aviso só lê os dados do próprio dono; nenhum texto de notificação tem valor,
  nome de conta, de categoria ou de meta (teste que varre os textos).
- [ ] **CA-a11y** — A tela do resumo funciona em 375 px, nos dois temas, com a comparação em texto.
- [ ] **CA-build** — `dotnet build api`, `dotnet test api`, e `typecheck`, `lint` e `build` do `web` passam.

## Decisões do Pedro (2026-12-11)

- [x] **1. O alerta de gasto dispara quando o mês passa da média** do mês inteiro (RN2), não pelo
  ritmo.
- [x] **2. Horários:** aviso de meta ao meio-dia (12:00 a 13:59); resumos às 8h (08:00 a 09:59).
- [x] **3. Entrega em três partes**, cada uma no ar antes da próxima: (a) alerta de gasto,
  (b) metas, (c) resumos com a tela nova.
