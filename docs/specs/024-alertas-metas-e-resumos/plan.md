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
