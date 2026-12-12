# Plano — Spec 024, parte (a): alerta de gasto acima do normal

- **Status:** Aprovado (2026-12-11: "Aprovo")

> O **como** da [spec](spec.md), só da parte (a). As partes (b) metas e (c) resumos ganham o plano
> delas quando a anterior estiver no ar. Sem biblioteca nova.

## Visão geral

Segue o desenho dos avisos que já existem (specs 018 e 020, [ADR 0025](../../adr/0025-agendador-na-api-e-web-push-sem-biblioteca.md)):
o agendador da API roda a cada minuto, uma função do banco decide e **marca** quem deve receber o
aviso agora, numa instrução (`for update skip locked`), e a API manda a notificação. O alerta de
gasto é um quarto tipo, `Spending`, na mesma janela das 15h.

## Banco — migration `0026_alerta_de_gasto.sql`

- `reminder_settings`: `spending_enabled boolean not null default true` e `spending_last_sent_on date`.
  `grant insert/update (spending_enabled)` ao `authenticated`, como na 0019 (a pessoa liga e
  desliga; as datas de envio, nunca).
- `claim_due_spending_alerts(p_now timestamptz, p_user_id uuid default null)`, `security definer`,
  `search_path = ''`, `execute` só para `velos_jobs`. Devolve e marca quem:
  1. tem o alerta ligado e um aparelho inscrito;
  2. está na janela **15:00 a 17:59** de Brasília (RN6);
  3. ainda não recebeu o alerta **neste mês** (`spending_last_sent_on` antes do dia 1 do mês, RN2);
  4. ainda não recebeu o aviso das 15h **hoje** (`month_last_sent_on`), para nunca sair dois na
     mesma janela; se o mês passar da média depois do aviso das 15h, o alerta fica para o dia
     seguinte;
  5. tem as despesas do mês corrente **acima** da média mensal dos 3 meses completos anteriores
     (a mesma conta da spec 012: soma das despesas ÷ número de meses com despesa; parcelas no mês da
     data delas, como o Início). O mês do primeiro lançamento da pessoa (de qualquer tipo) não
     entra. Sem nenhum mês com despesa, não sai.
- Ao marcar, grava hoje em `spending_last_sent_on` **e** em `month_last_sent_on`: o aviso das 15h
  daquele dia não sai (RN2), sem mudar a função dele.

## Domínio e aplicação

- `ReminderKind.Spending`; `ReminderRules`/janela reaproveitada.
- `ReminderMessages.Spending(DateOnly)`: três frases que variam pelo dia, com o nome do mês e **sem
  valor** (RN1), por exemplo "Seus gastos de dezembro já passaram da sua média mensal. Toque para ver
  onde." O toque abre o Início (`/painel`).
- `DailyReminderJob`: o `Spending` roda **antes** do `Month` no ciclo, isolado como os outros (um erro
  nele não tira o aviso das 15h de ninguém).
- `ReminderJobStore.ClaimQuery`: o caso `Spending`.
- Preferências: `ReminderSettings`, `ReminderSettingsInput` e `ReminderSettingsView` ganham
  `SpendingEnabled` (padrão ligado), lido e gravado como o `MonthEnabled`.

## Front

- `features/reminders`: o tipo e o formulário de preferências ganham o interruptor
  **"Alerta de gastos"** ("Quando o mês passar da sua média mensal"), na página Notificações.

## Testes

- **Integração (SQL), com o banco local:** a média (3 meses completos, meses sem despesa não contam,
  parcela no mês dela), "acima" estrito, uma vez por mês, fora da janela não sai, não sai se o aviso
  das 15h já saiu hoje, marca o das 15h, desligado não sai, sem aparelho não sai, e os grants
  (`authenticated` não executa a função nem grava as datas).
- **Domínio:** os textos não têm dígito do valor nem "R$" (teste que varre as frases), e o mês certo.
- **Aplicação:** o job roda o `Spending` antes do `Month` e isola o erro dele.
- **Front:** o interruptor grava `spendingEnabled`.

## Riscos e limites

- **Quem começou a usar o app no meio de um mês** tem esse mês com pouca despesa, a média fica baixa
  e o alerta dispararia cedo no mês seguinte. **Decidido (Pedro, 2026-12-11):** o mês do primeiro
  lançamento da pessoa não entra na média. Quem começou em novembro só recebe o alerta a partir de
  janeiro.
- **Custo:** das 15h às 18h, a função soma as despesas, a cada minuto, de quem ainda não recebeu o
  alerta no mês. Com o índice de `transactions (user_id, date)` e poucos usuários é barato; se crescer,
  rodar o cálculo uma vez por hora.
- **Uma avaliação por dia para quem tem o aviso das 15h ligado** (revisão `qa`): às 15:00, se o mês
  ainda não passou da média, sai o aviso das 15h e o dia acaba para o alerta. Um lançamento às 16h que
  cruze a média só gera o alerta no dia seguinte. É o que a RN2 pede (no máximo uma notificação na
  janela); quem desligou o aviso das 15h é reavaliado a cada minuto da janela.
- **Produção:** a 0026 precisa de `db push`, que só acontece com a autorização do Pedro.

## Ordem

Depois do merge do PR #60 (spec 023), no `devpedro`: migration e testes de SQL → domínio → job e
preferências → front → revisões `qa` e `security` → commit e PR → `db push` (com autorização) e deploy.

---

# Plano — Spec 024, parte (b): avisos de meta

- **Status:** Aprovado (2026-12-11: "Aprovo")

> O **como** da RN3 e do CA2. A parte (a) está no ar desde 2026-12-11. Sem biblioteca nova.

## Visão geral

O mesmo molde do alerta de gasto: um quinto tipo, `Goal`, na janela **12:00 a 13:59**. A cada minuto
dessa janela, uma função do banco escolhe e **marca** quem deve receber um aviso de meta agora, e
devolve **qual** dos três (quase lá, prazo chegando, parada). A API manda o texto desse tipo, sempre
sem valor e sem o nome da meta (RN1).

## Banco — migration `0027_aviso_de_metas.sql`

- `reminder_settings`: `goal_enabled boolean not null default true`, `goal_last_sent_on date` (limite
  de um por semana) e `goal_stalled_sent_on date` (o "parada" só uma vez por mês). Grant de
  insert/update só em `goal_enabled`, como na 0026.
- **Tabela nova `goal_notices`** (`goal_id`, `user_id`, `kind` em `'near'`/`'deadline'`, `sent_on`),
  com chave em (`goal_id`, `kind`): é o que garante o "uma vez por meta". A chave estrangeira
  (`goal_id`, `user_id`) aponta para `goals` com `on delete cascade`: apagar a meta (ou a conta)
  apaga os registros. RLS ligada e **nenhum grant** para `authenticated`: a pessoa não lê nem grava,
  só a função. Não entra na exportação de dados: é controle do agendador, como as tentativas de login.
  Uma tabela à parte, e não colunas em `goals`, para não mexer na tabela que a pessoa edita.
- `claim_due_goal_alerts(p_now timestamptz, p_user_id uuid default null)`, `security definer`,
  `search_path = ''`, `execute` só para `velos_jobs`. Devolve `(user_id, local_date, notice)` e marca
  quem:
  1. tem o aviso ligado e um aparelho inscrito;
  2. está na janela 12:00–13:59 de Brasília;
  3. não recebeu aviso de meta nos **últimos 7 dias** (`goal_last_sent_on <= hoje − 7`);
  4. tem pelo menos uma meta que se encaixa, nesta ordem (RN3):
     - **quase lá (`near`):** meta não atingida com o aportado em **90% ou mais** do alvo
       (`aportado × 10 ≥ alvo × 9`, em inteiros), sem `goal_notices` `near`. Escolhe a de maior
       percentual.
     - **prazo chegando (`deadline`):** meta não atingida com prazo **entre hoje e hoje + 30 dias**,
       sem `goal_notices` `deadline`. Escolhe o prazo mais próximo. Prazo vencido não conta.
     - **parada (`stalled`):** tem meta não atingida e o último movimento nas metas não atingidas foi
       há **30 dias ou mais**, e o "parada" não saiu neste mês. O último movimento é a data mais
       recente entre o aporte (a data dele e o dia em que foi lançado) e a criação da meta: meta
       nova não conta como parada.
- Ao marcar: grava hoje em `goal_last_sent_on`; no `near`/`deadline`, insere a linha em
  `goal_notices` da meta escolhida; no `stalled`, grava hoje em `goal_stalled_sent_on`.
- "Atingida" é o aportado chegar ao alvo, a mesma conta da `goal_progress`. A soma é feita na função,
  filtrando pelo `user_id` (sem passar pela view, que é `security_invoker`).

## Domínio e aplicação

- `ReminderKind.Goal`; `ReminderRules.IsLunchWindow` (12:00 a 14:00).
- `GoalNotice` (`NearlyThere`, `DeadlineSoon`, `Stalled`) e `ReminderMessages.Goal(GoalNotice, DateOnly)`:
  três frases por tipo, que variam pelo dia, com título **"Metas"**; o toque abre `/metas`. Exemplos:
  "Uma das suas metas está quase lá. Que tal dar o último passo?", "O prazo de uma das suas metas está
  chegando. Veja quanto falta.", "Suas metas estão paradas há um mês. Um aporte pequeno já ajuda."
  As frases entram no teste que varre os textos (sem dígito nem "R$") e no teste-guarda do tamanho fixo
  do push.
- `DueReminder` ganha `GoalNotice? Goal`; o `ReminderJobStore` lê o `notice` da função (um valor
  desconhecido vira erro do ciclo, não um texto errado).
- `DailyReminderJob`: `RunGoalAsync`, só na janela do almoço, isolado como os outros.
- Preferências: `GoalEnabled` (padrão ligado) em `ReminderSettings`, input, view, store e controller,
  como o `SpendingEnabled`.

## Front

- O interruptor **"Avisos de metas"** na página Notificações: "Entre 12:00 e 14:00, no máximo uma vez
  por semana: quando uma meta estiver quase lá, com o prazo chegando ou parada."
- O tipo, a validação (com teste) e o mock do e2e ganham `goalEnabled`.

## Testes

- **Integração (SQL), com o banco local (`GoalAlertSqlTests`):** 90% exatos saem e 89% não; meta
  atingida não conta; `near` uma vez por meta; ordem near → deadline → stalled; prazo em 30 dias sai
  e em 31 não; prazo vencido não; parada com 30 dias sai e com 29 não; meta nova não é parada; parada
  uma vez por mês; o limite de 7 dias; fora da janela não sai; desligado ou sem aparelho não sai;
  apagar a meta apaga o registro; **CA-seg**: metas e aportes de outra pessoa nunca entram; a pessoa
  não executa a função nem lê ou grava `goal_notices` e as datas.
- `SecurityHardeningTests`: as colunas novas na lista da exportação; a tabela nova com RLS.
- **Domínio:** textos sem valor, os três tipos, o título no teste de títulos.
- **Aplicação:** o job manda o texto do tipo certo e isola o erro.
- **Front:** o interruptor grava `goalEnabled`.

## Riscos e limites

- **Perto do lembrete diário:** quem escolheu o lembrete entre 12:00 e 13:30 pode receber os dois
  perto um do outro. Não junto os dois: é raro, e os textos são diferentes.
- **"Uma vez por meta" é para sempre:** se a meta cair abaixo de 90% (um aporte apagado) e voltar,
  ou se o prazo mudar, o aviso não repete. Uma meta pode receber o "quase lá" numa semana e o "prazo
  chegando" noutra.
- **No primeiro dia no ar**, toda meta que já está em 90% ou mais entra na fila: sai um aviso por
  semana, nunca vários de uma vez.
- **Custo:** das 12h às 14h, a cada minuto, a função soma os aportes de quem ainda pode receber o
  aviso na semana. Com os índices de `goal_contributions` e poucos usuários é barato.
- **Política de privacidade:** já diz que guardamos "quais avisos estão ligados, o horário e a data do
  último envio"; confiro na revisão se o registro por meta pede uma linha a mais (versão 4).
- **Produção:** a 0027 precisa de `db push`, só com a autorização do Pedro.

## Ordem

No `devpedro`: migration e testes de SQL → domínio → job e preferências → front → revisões `qa` e
`security` → commit e PR (com autorização) → `db push` (com autorização) → merge e deploy → CA2 no iPhone.

---

# Plano — Spec 024, parte (c): resumos da semana e do mês

- **Status:** Aprovado (2026-12-11: "Aprovo")

> O **como** da RN4, RN5 e RN7 e dos CA3 e CA4. A parte (b) está no ar desde 2026-12-11. Sem biblioteca
> nova. Fecha a spec 024 e a ideia I1.

## Decisões para o Pedro (com a minha recomendação)

1. **O que a comparação compara: as despesas.** "R$ 230,00 a menos de despesas que em outubro". A
   spec fala do gasto; comparar o resultado misturaria salário e gasto e confundiria.
2. **A comparação do mês só aparece em mês que já fechou.** No mês corrente, comparar uma parte do mês
   com o mês anterior inteiro diria "R$ 1.500 a menos" no dia 3, o que não é verdade. Para o mês em
   curso já existe o alerta de gasto (parte a).
3. **"Lançamento" é receita ou despesa.** Uma semana só com transferências não tem resumo (entradas e
   saídas seriam zero), como no resumo do mês do Início, que já deixa a transferência de fora.
4. **Segunda-feira que cai no dia 1 manda os dois resumos.** São assuntos diferentes e abrem telas
   diferentes; acontece uma ou duas vezes por ano.
5. **A tela abre na semana passada** (a última completa, a mesma da notificação). O › vai até a semana
   atual, mostrada como "Esta semana (até hoje)"; nunca vai para o futuro.

## Visão geral

O mesmo molde das partes (a) e (b): dois tipos novos, `WeekSummary` e `MonthSummary`, na janela
**08:00 a 09:59**. A cada minuto dessa janela, e só na segunda (semana) ou no dia 1 (mês), uma função
do banco escolhe e **marca** quem deve receber o resumo agora. A notificação não leva valor (RN1); os
números aparecem só dentro do app: na tela nova da semana e no Início do mês que fechou.

## Banco — migration `0028_resumos.sql`

- `reminder_settings`: `week_summary_enabled` e `month_summary_enabled` (`boolean not null default
  true`), `week_summary_last_sent_on` e `month_summary_last_sent_on` (`date`). Grant de insert/update
  só nos dois interruptores, como na 0026 e na 0027.
- `claim_due_week_summaries(p_now timestamptz, p_user_id uuid default null)` e
  `claim_due_month_summaries(...)`, `security definer`, `search_path = ''`, `execute` só para
  `velos_jobs`. Devolvem `(user_id, local_date)` e marcam quem:
  1. tem o resumo ligado e um aparelho inscrito;
  2. está na janela 08:00–09:59 de Brasília, numa **segunda** (semana) ou no **dia 1** (mês);
  3. ainda não recebeu esse resumo hoje (RN6);
  4. tem pelo menos uma receita ou despesa no período que fechou: a semana de segunda a domingo
     anterior (RN4) ou o mês anterior (RN5).
- O filtro do horário fica num CTE `materialized` antes da busca nas transações (L66), e a busca é um
  `exists` na `transactions` pelo índice `(user_id, date)`: nada de subconsulta sobre CTE sem índice (L69).
- Nenhuma tabela nova: os resumos não guardam nada além das duas datas de envio. A política de
  privacidade já cobre "a data do último envio"; as colunas novas entram na exportação sozinhas
  (`reminder_settings` inteira) e na lista do `SecurityHardeningTests`.

## Domínio e aplicação

- `ReminderKind.WeekSummary` e `MonthSummary`; `ReminderRules.IsMorningWindow` (08:00 a 10:00), com a
  segunda e o dia 1 checados no C# também, para não chamar o banco nos outros dias.
- `ReminderMessages`: títulos **"Resumo da semana"** e **"Resumo do mês"**, três frases cada, que
  variam pelo dia, sem valor (RN1). Exemplos: "Seu resumo da semana passada está pronto.", "Novembro
  fechou. Veja como foi o seu mês." O toque abre `/resumo/semana?inicio=<segunda passada>` e
  `/painel?mes=<mês que fechou>`.
- `DailyReminderJob`: `RunWeekSummaryAsync` e `RunMonthSummaryAsync`, só na janela da manhã, antes do
  `Day`, isolados como os outros.
- Preferências: `WeekSummaryEnabled` e `MonthSummaryEnabled` (padrão ligado) em `ReminderSettings`,
  input, view, store e controller, como o `GoalEnabled`.

## API dos números

- **`GET /api/dashboard/week?start=AAAA-MM-DD`** (novo), pela sessão do usuário (RLS) e com
  `where user_id` em toda query, como o resto do Início. `WeekKey` valida: vazio = a semana passada
  (Brasília); tem de ser uma **segunda**, de 2000 em diante e não depois da semana atual. Devolve:
  - início e fim da semana, e se é a semana atual (nela, a soma vai só até hoje: uma parcela de domingo
    ainda não entra);
  - entradas, saídas e resultado (transferência fora, parcela na semana da data dela, como no mês);
  - as **3 categorias com mais gasto** ("Sem categoria" conta como uma);
  - as despesas da semana anterior, ou nada quando ela não teve lançamento (RN7).

  Uma consulta lê as duas semanas de uma vez (`date between início − 7 e início + 6`, pelo índice), e
  outra as 3 categorias. Toda soma no SQL (ADR 0006).
- **`GET /api/dashboard`** ganha `previousMonth` (`{ month, expenseCents }`): só em mês que já fechou
  e quando o mês anterior teve lançamento; senão vem `null`.

## Front

- **Tela nova `/resumo/semana`** (`?inicio=`), carregada sob demanda como as outras:
  - título "Resumo da semana", o período ("7 a 13 de dezembro") e ‹ › para trocar de semana;
  - os quatro estados: carregando (esqueleto), sem lançamentos, erro (com "Tentar de novo") e sucesso;
  - entradas, saídas e resultado no mesmo desenho do resumo do mês (o componente vira
    `PeriodSummary`, usado pelos dois);
  - as 3 categorias, com cor e ícone, e o valor de cada uma;
  - a comparação em texto (RN7): "R$ 80,00 a menos de despesas que na semana anterior".
- **Início:** a linha da comparação no resumo do mês, quando a API manda `previousMonth`, e o link
  "Ver resumo da semana".
- **Notificações:** os interruptores **"Resumo da semana"** ("Às segundas, entre 8:00 e 10:00, quando
  a semana passada teve lançamentos.") e **"Resumo do mês"** ("No dia 1, entre 8:00 e 10:00, sobre o
  mês que fechou.").
- O tipo, a validação (com teste) e os mocks do e2e ganham os campos novos (L67).
- O texto da comparação ("a mais", "a menos", "as mesmas despesas") sai de uma função com teste.

## Testes

- **Integração (SQL), com o banco local (`SummarySqlTests`):** semana: sai na segunda às 08:00, não às
  07:59 nem às 10:00, não na terça; uma vez por semana; sem lançamento na semana passada não sai; só
  transferência não sai; lançamento de hoje não conta; desligado ou sem aparelho não sai. Mês: o mesmo
  no dia 1, com o mês anterior. **CA-seg:** lançamentos de outra pessoa nunca fazem sair o resumo de
  ninguém. Grants: a pessoa não executa as funções nem grava as datas.
- **Store (banco local):** os totais da semana e da anterior, a ordem das 3 categorias e o "Sem
  categoria", a parcela na semana da data dela, a semana sem nada, e outra pessoa fora; o
  `previousMonth` só em mês fechado e com lançamento.
- **Aplicação:** o `WeekKey` (não segunda, futuro e fora da faixa recusados; vazio = semana passada);
  o job só chama os claims na janela e no dia certos, isola o erro e monta a URL com a semana e o mês
  certos.
- **Domínio:** os textos sem dígito nem "R$", os títulos e o teste-guarda do tamanho fixo do push.
- **API:** a rota pede sessão e recusa `start` inválido com 400.
- **Front:** a função da comparação, a validação e os mocks; a tela em 375 px nos dois temas, conferida
  na revisão.

## Riscos e limites

- **Perto do lembrete diário:** quem escolheu o lembrete às 8:00 recebe o resumo e o lembrete juntos
  na segunda ou no dia 1. Não junto os dois, como na parte (b).
- **Semana e mês de Brasília para todos**, como os outros avisos (spec 018).
- **Um lançamento feito na segunda de manhã com a data de domingo** depois de o resumo sair não
  muda a notificação, mas aparece na tela, que lê os números na hora.
- **Custo:** só na segunda e no dia 1, das 8h às 10h, com `exists` pelo índice. A tela faz duas
  consultas pequenas.
- **Produção:** a 0028 precisa de `db push`, só com a autorização do Pedro, e antes do deploy (o
  código novo lê as colunas).

## Ordem

No `devpedro`: migration e testes de SQL → domínio → job e preferências → API da semana e comparação →
front → revisões `qa` e `security` → commit e PR → `db push` → merge e deploy → CA3, CA4 e CA5 no
iPhone (cada passo com autorização).
