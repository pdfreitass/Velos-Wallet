# Lições aprendidas

> Leia **antes de começar uma etapa** e sempre que algo "estranho" acontecer: é provável que já tenha acontecido antes.
> Ao terminar uma feature, acrescente aqui o que deu errado (ou quase) e como evitar. Lições mais recentes ficam no topo.

Formato de cada lição: **o que aconteceu → por que → como evitar → onde a regra mora agora**.

---

## L86 — Tabela com cota por janela e chave única sem a pessoa
*2026-12-26 · revisão `security` da [spec 030](specs/030-contas-fixas/spec.md), antes de publicar*

- **O que aconteceu:** na primeira versão da `0033`, (1) a pessoa podia alterar o `created_at` das próprias linhas e zerar a cota de 24 horas; (2) a chave primária sem `user_id` respondia um erro se outra pessoa já tinha marcado o mês e outro se não tinha; (3) o limite do nome media o texto aparado, e milhões de espaços passavam (a L55 de novo).
- **Por quê:** a RLS decide quem vê a linha, mas não protege a cota, nem o tamanho, nem o que a mensagem de erro conta.
- **Como evitar:** cota por janela pede tabela sem UPDATE para `authenticated`, ou `created_at` que não muda; chave única em tabela com dono inclui o `user_id`; o tamanho máximo mede o texto como foi gravado.
- **Ainda vale saber:** conferir uma linha e depois ligá-la, sem `for share`, deixa outra gravação mudar a linha no meio.
- **Regra em:** a migration `0033` e `FixedItemStoreTests` (`Rn12…`, `Ca_seg…` e `Rn6_linking_waits…`).

## L85 — Texto de leitor de tela dentro de um nome cortado alarga a página
*2026-12-26 · teste de tela da [spec 030](specs/030-contas-fixas/spec.md), antes de publicar*

- **O que aconteceu:** em 320 px a tela Contas fixas rolava 6 px para o lado. Nenhum elemento visível passava da borda.
- **Por quê:** o `sr-only` é `position: absolute`. Dentro de um link com `truncate`, ele fica no fim do texto inteiro, depois do corte; e `overflow: hidden` só corta o absoluto se o próprio link for a referência de posição.
- **Como evitar:** `relative` no elemento com `truncate` que leva um `sr-only` dentro.
- **Regra em:** `FixedItemRow` e o teste "/contas-fixas cabe em 320 px" do `layout.spec.ts`.

## L84 — Prender a linha-mãe antes de marcar, e levar as colunas adiante
*2026-12-26 · revisão `security` da parte (b) da [spec 029](specs/029-limite-por-categoria/spec.md), antes de publicar*

- **O que aconteceu:** a `0030` marcava a pessoa e só depois prendia as categorias. Uma categoria sendo renomeada naquele instante ficava sem registro, e o mesmo aviso saía de novo no dia seguinte. A correção da L81 nos avisos de metas também juntava dois CTEs outra vez. Medido no banco descartável: 8 000 pessoas a avisar no mesmo minuto levavam 19,8 s nas metas, e 2 000 com 10 categorias levavam 29 a 36 s nos limites, perto ou acima dos 30 s de um comando da API. Agora: 1,7 s, e entre 3 e 10 s.
- **Por quê:** o que é saltado depois da marca não tem como voltar atrás. E o Postgres estima 1 linha por CTE e junta CTE com CTE linha a linha (a L76 de novo).
- **Como evitar:** a ordem é escolher, prender, marcar, anotar, e cada passo lê só o anterior: as colunas seguem pelo `returning`, sem voltar a juntar. Medir com milhares de pessoas a avisar no mesmo minuto, com e sem `analyze`.
- **Ainda vale saber:** com a estatística de `goal_notices` muito atrasada, a função de metas (a antiga também) fica lenta com milhares de pessoas. Em produção o autovacuum atualiza a estatística sozinho.
- **Regra em:** as migrations `0031` e `0032`; `LimitAlertSqlTests` (renomear e excluir durante o ciclo) e `GoalAlertSqlTests`.

## L83 — Gravar tudo igual não testa as colunas
*2026-12-26 · revisão `qa` da parte (b) da [spec 029](specs/029-limite-por-categoria/spec.md)*

- **O que aconteceu:** o teste das preferências de aviso gravava os oito interruptores desligados e lia de volta. Sem o campo novo no `on conflict do update`, continuava a passar: a pessoa desligaria o aviso, leria "Preferências salvas" e continuaria a recebê-lo. O código estava certo; faltava a proteção.
- **Por quê:** com todos os valores iguais, coluna trocada e coluna esquecida dão o mesmo resultado que a certa.
- **Como evitar:** com vários campos do mesmo tipo, um caso por campo, em que só ele é diferente; e gravar também por cima de uma linha que já existe.
- **Regra em:** `ReminderStoreTests.Each_switch_is_saved_in_its_own_column`, `RemindersApiTests` e o teste "desligar um aviso" do `layout.spec.ts`: banco, API e tela.

## L82 — Notificações com a mesma etiqueta apagam-se umas às outras
*2026-12-26 · parte (b) da [spec 029](specs/029-limite-por-categoria/spec.md), visto antes de publicar*

- **O que aconteceu:** todos os avisos usavam a mesma `tag` no `sw.js`, e cada um substitui o anterior na tela do aparelho. O de limite sai entre 18h e 20h, no máximo duas vezes por mês em cada categoria; o lembrete diário das 21h o apagaria sem ter sido lido, e ele não volta a sair.
- **Por quê:** a etiqueta única vinha da spec 018, quando só havia um aviso, e só um comentário dizia isso. Cada aviso novo entrou sem rever com quem dividia o lugar.
- **Como evitar:** a cada aviso novo, perguntar qual pode apagar qual. O que não se repete tem etiqueta própria; os do dia a dia continuam a substituir-se. Os avisos de metas, o alerta de gastos e os resumos ainda dividem o mesmo lugar: a decidir.
- **Regra em:** `web/public/sw.js` e `serviceWorker.test.ts`, que corre o `sw.js` com um `self` de mentira.

## L81 — Um registro com FK pode derrubar o ciclo inteiro do agendador
*2026-12-23 · revisão `security` da [spec 029](specs/029-limite-por-categoria/spec.md)*

- **O que aconteceu:** a função que marca os avisos de várias pessoas inseria linhas com FK para a categoria. Se alguém excluísse a categoria nesse instante, a instrução falhava, e ninguém era avisado naquele minuto.
- **Por quê:** `on conflict do nothing` não cobre o erro de FK (23503), e a instrução é uma só para todas as pessoas.
- **Como evitar:** prender a linha-mãe com `for key share … skip locked` antes de inserir; a que está sendo excluída só sai do resultado.
- **Regra em:** a `held` da `0032` (a da `0030` vinha tarde demais, L84) e a da `0031`, que corrige o mesmo risco na `claim_due_goal_alerts` (`0027`); `LimitAlertSqlTests` e `GoalAlertSqlTests`, com a exclusão aberta noutra conexão.

## L80 — Diálogo desmontado ao fechar perde o foco
*2026-12-23 · revisão `qa` da [spec 029](specs/029-limite-por-categoria/spec.md)*

- **O que aconteceu:** `{item ? <Dialog open /> : null}` tirava o diálogo da tela ao fechar, e o foco ia para o `body`. E validar ao sair do campo mostrava o erro entre apertar e soltar o botão ao lado, que mudava de lugar e perdia o clique.
- **Por quê:** quem devolve o foco é o próprio diálogo ao fechar; e o clique só vale se apertar e soltar caem no mesmo botão.
- **Como evitar:** controlar `open` à parte e passar `finalFocus` quando o botão de origem muda de lugar; num diálogo curto, validar ao enviar. O e2e usa clique com `delay`.
- **Regra em:** `LimitList`, `LimitDialog` e o teste "definir um limite" do `layout.spec.ts`.

## L79 — Palpite sem aviso é pior que campo vazio
*2026-12-13 · ajuste da [spec 015](specs/015-importacao-de-extrato/spec.md) (RN6, RN9)*

- **O que aconteceu:** a importação preenchia a categoria de uma loja desconhecida com a última usada. A tela parecia pronta, e a pessoa gravava errado sem perceber. A descrição do problema também saiu errada na primeira conversa ("vem vazio"), porque foi feita de memória.
- **Por quê:** o palpite poupava um toque no lançamento manual, em que a pessoa olha o campo; numa lista de 80 linhas, ninguém olha. E o histórico só casava a descrição idêntica, que muda todo mês.
- **Como evitar:** sugestão só com motivo; sem motivo, campo vazio que pede a escolha. Para a escolha não cansar, ela vale para todos os iguais, com aviso. Provar o comportamento atual com um teste antes de descrever o problema. Lista de palavras de banco se testa com frases de vários bancos e com acento decomposto.
- **Regra em:** `BankDescription`, `CategoryHints` e `chooseCategory` (`review.ts`).

## L78 — Expressão regular sobre texto do usuário se mede com texto hostil
*2026-12-12 · ajuste da [spec 027](specs/027-radar-de-assinaturas/spec.md) (RN8)*

- **O que aconteceu:** o radar comparava só o texto idêntico, e o extrato importado traz data e hora na descrição: a lista vinha vazia. Na correção, a primeira versão levou 5 a 10 s com 25 mil linhas; a segunda passou com nomes comuns, mas a revisão `security` a levou a 34 a 52 s com 100 mil descrições feitas de propósito. E "BOLETO BANCARIO 8400123" ainda juntava pagamentos de gente diferente.
- **Por quê:** os testes da spec 027 só usavam nomes digitados à mão. Padrão montado por linha é recompilado a cada linha; uma expressão com 70 alternativas custa por palavra; e o Postgres adianta para antes do `group by` um filtro que só usa a chave do grupo. A lista de palavras de banco é de exclusão: o que faltar nela vira "nome".
- **Como evitar:** expressão fixa, e lista de palavras comparada uma a uma (`<> all(array)`); filtro caro depois de uma CTE `materialized`; medir com texto hostil (só palavras da lista, só datas, só horas), não só com o comum; dar à consulta um tempo máximo próprio. Recurso que lê lançamentos é testado também com os que vêm da importação.
- **Regra em:** `ChargeNameSql`, `SubscriptionRadarStore` e `SubscriptionRadarImportTests`.

## L77 — O saldo inicial do cartão também é dívida paga
*2026-12-12 · correção da [spec 025](specs/025-fatura-paga/spec.md) (RN9)*

- **O que aconteceu:** quem cadastrava o cartão já devendo e pagava essa fatura via "Nada a pagar · Pagou R$ X a mais". O saldo e o disponível estavam certos; só o texto enganava. E os primeiros testes da correção levaram o valor de um caso real, num repositório público (visto antes do commit).
- **Por quê:** a regra comparava o pagamento só com as compras do período e ignorava o que o cartão já devia antes dele. Os testes da spec 025 só usavam cartões que começavam zerados.
- **Como evitar:** toda conta de cartão é testada também com saldo inicial devedor. Ao reproduzir um erro visto em produção, trocar os números por valores redondos e procurar centavos quebrados no `git diff` antes do commit.
- **Regra em:** `InvoicePaymentRules.Status`, `InvoiceStore.GetPreviousDebtAsync` e os testes `Rn9_*`.

## L76 — Juntar duas CTEs agregadas pode ficar quadrático
*2026-12-12 · revisão `security` da [spec 027](specs/027-radar-de-assinaturas/spec.md)*

- **O que aconteceu:** a consulta do radar juntava `latest` com `groups` de novo, só para ler os meses. Com 25 mil linhas carregadas e sem `analyze`, levou 10,8 a 12,6 s; sem esse join, 0,7 a 1,9 s.
- **Por quê:** o Postgres não sabe quantas linhas saem de uma CTE agregada, estima 1 ou 2 e escolhe nested loop. Logo depois de uma importação grande, a estatística da tabela ainda é a antiga.
- **Como evitar:** levar a coluna adiante na CTE em vez de juntar outra vez, e medir a consulta também **sem** `analyze` depois da carga. Rota que lê muitos meses ganha limite de consultas ao mesmo tempo por pessoa.
- **Regra em:** `SubscriptionRadarStore` e a política `Radar` do `RateLimitingSetup`.

## L75 — Um teste que nunca roda não protege nada
*2026-12-12 · conferência visual das specs 026 e 027*

- **O que aconteceu:** o e2e de layout ficava de fora de toda entrega ("sem o Chromium do Playwright aqui"), e o CI só roda o `readonly`. Na primeira vez que rodou, o Início falhou: faltava o mock de `/api/dashboard/invoices` desde a spec 023. As fotos também mostraram o campo "Dias antes do vencimento" desalinhado do vizinho em 375 px (spec 026).
- **Por quê:** faltava só o navegador baixado, mas o Edge e o Chrome já instalados servem. Ninguém tinha configurado o `channel`.
- **Como evitar:** com o `npm run dev` ligado, `E2E_CHANNEL=msedge npm run test:e2e:layout` antes de fechar qualquer tela. No Git Bash, o filtro `-g "/rota"` vira um caminho do Windows: usar `-g "rota"`. O tema vem do `localStorage` (`theme`), não do `colorScheme`.
- **Regra em:** `web/playwright.config.ts` (projeto `layout`) e os mocks de `web/e2e/layout.spec.ts`.

## L74 — Check refeita com uma coluna nova prende a API antiga
*2026-12-12 · revisão `security` da [spec 026](specs/026-fechamento-antes-do-vencimento/spec.md)*

- **O que aconteceu:** a `0029` pôs `closing_days_before_due` na check `accounts_card_days_together`. A API antiga não conhece a coluna: se ela voltar, os cartões no modo novo ficam sem fatura e sem edição; e voltar o banco exige converter esses cartões antes de restaurar a check antiga.
- **Por quê:** a check liga a coluna nova às antigas; código que não a conhece não consegue mais cumprir a regra.
- **Como evitar:** numa migration que refaz uma check com coluna nova, provar no plano que (1) as linhas atuais passam, (2) a API antiga com o banco novo funciona e (3) escrever o SQL de volta, com a conversão dos dados. E a fábrica que monta um objeto de domínio a partir do banco confere a faixa e devolve nulo (falha fechada).
- **Regra em:** `plan.md` da spec 026 (Riscos) e `CardCalendar.Of`.

## L73 — Campo que some da tela não pode travar o envio
*2026-12-12 · revisão `qa` da [spec 026](specs/026-fechamento-antes-do-vencimento/spec.md)*

- **O que aconteceu:** com dois modos ("dia do mês" ou "dias antes do vencimento"), o Zod validava a faixa dos dois campos na base. Para o escondido não travar o envio, o formulário o apagava ao trocar de modo, e a pessoa perdia o que tinha digitado.
- **Por quê:** validação de faixa na base do schema vale para o campo, esteja ele na tela ou não.
- **Como evitar:** o campo que depende de um modo aceita qualquer número na base (`z.union([z.number(), z.nan()]).nullable()`) e a faixa vai no `superRefine`, só para o campo do modo escolhido; o payload envia só esse. A mensagem de "falta" é a mesma da API, que não sabe qual modo está na tela.
- **Regra em:** `web/src/lib/validations/accounts.ts` e `card-payload.ts`.

## L72 — Um botão ligado à data de hoje segue a mesma regra de data
*2026-12-12 · revisão `qa` da [spec 025](specs/025-fatura-paga/spec.md)*

- **O que aconteceu:** "Pagar fatura" aparecia em toda fatura fechada com valor a pagar, inclusive nas antigas. Mas um pagamento lançado hoje paga só a fatura que fechou por último (RN1). Quem pagasse a fatura de novembro em dezembro veria o pagamento cair na de dezembro, e a de novembro continuar "Sem pagamento lançado".
- **Por quê:** a condição do botão olhava só "tem valor a pagar" e esquecia a regra que decide onde o efeito cai.
- **Como evitar:** quando uma ação feita hoje só alcança um item escolhido pela data, o botão aparece só nesse item. Testar também o item que a data não alcança.
- **Regra em:** `canPayInvoice` (`web/src/features/cards/invoice-status.ts`) e a RN7 da spec 025.

## L71 — Dois grupos ordenados por data não dividem um `limit`
*2026-12-12 · revisão `security` da [spec 025](specs/025-fatura-paga/spec.md)*

- **O que aconteceu:** a lista da fatura trazia compras e pagamentos numa consulta com `order by date desc limit 2000`. Com a janela nova, os pagamentos têm sempre datas depois das compras: com 2 000 pagamentos, voltavam zero compras (o total continuava certo, porque vem da soma).
- **Por quê:** um teto comum corta primeiro o grupo de datas mais antigas.
- **Como evitar:** um teto por grupo, num `union all` de subconsultas com `order by ... limit` próprio; os joins uma vez só, por fora.
- **Regra em:** `InvoiceLinesQuery` (compras 2 000, pagamentos 500) e `InvoiceStoreTests.Each_group_has_its_own_cap_so_payments_never_hide_the_purchases`.

## L70 — Escolher pela soma e depois somar de novo paga duas vezes
*2026-12-12 · revisão `security` da [spec 025](specs/025-fatura-paga/spec.md)*

- **O que aconteceu:** sem mês, a tela da fatura somava [fechada, aberta] para escolher qual mostrar e depois somava [escolhida, seguinte] noutra sessão, com os mesmos números quando a escolhida era a fechada. Medido na cota de abuso (300 mil linhas): de ~36 ms para ~145 ms de banco por GET, 4× as linhas.
- **Por quê:** o método reaproveitado (linhas + somas) fazia de novo o que o chamador já tinha feito.
- **Como evitar:** quando a escolha depende de somas, pedir de uma vez todas as somas que a resposta pode usar e depois ler só as linhas. Medir pela cota (L58, L65).
- **Regra em:** `GetInvoiceHandler.LoadChosenAsync`, `IInvoiceStore.GetLinesAsync` e o teste `Rn8_without_month_it_opens_the_closed_invoice_while_it_is_due_and_not_paid` (três somas, nenhuma soma de novo).

## L69 — Subconsulta correlacionada sobre um CTE materializado custa ao quadrado
*2026-12-11 · revisão `security` da [spec 024](specs/024-alertas-metas-e-resumos/spec.md), parte (b)*

- **O que aconteceu:** o "parada" da `claim_due_goal_alerts` fazia `(select max(...) from open_goals where user_id = k.user_id)` para cada candidato. Medido no banco local: 4 000 pessoas com 10 metas levavam 7 s por chamada (120 chamadas por dia), contra 0,11 s com `group by` e join. Contas falsas com metas que nunca casam com um aviso ficam candidatas para sempre.
- **Por quê:** o `materialized` da L66 garante a ordem, mas o CTE vira uma lista sem índice: cada candidato relê tudo.
- **Como evitar:** agregar por pessoa num CTE (`group by user_id`) e fazer join. Subconsulta correlacionada só contra tabela com índice. Medir pela cota (L58), não pelo uso de hoje.
- **Regra em:** `0027_aviso_de_metas.sql` (`last_moves`).

## L68 — Tabela que só o agendador escreve também é dado da pessoa
*2026-12-11 · revisão `qa` da [spec 024](specs/024-alertas-metas-e-resumos/spec.md), parte (b)*

- **O que aconteceu:** a `goal_notices` (qual aviso saiu de cada meta, e quando) nasceu fora da exportação, por ser "controle do agendador", e a política de privacidade não a mencionava. A página de direitos promete que o arquivo "tem tudo".
- **Por quê:** a pessoa não lê nem grava a tabela, então ela parece interna. Mas guarda um fato sobre a pessoa, e a LGPD (art. 9º) pede que se diga o que fica guardado.
- **Como evitar:** ao criar qualquer tabela com `user_id`, decidir na mesma hora se entra na exportação e escrever na política o que fica guardado, quanto tempo e quando some. Subir a versão da política.
- **Regra em:** `SecurityHardeningTests.Every_table_with_user_id_is_a_decision_in_the_export` (falha com tabela nova), a `goal_notices` na exportação (`MyAccountStore`, a pessoa só lê) e a política v4.

## L67 — Campo novo na resposta da API: o mock do e2e não avisa
*2026-12-11 · revisão `qa` da [spec 024](specs/024-alertas-metas-e-resumos/spec.md), parte (a)*

- **O que aconteceu:** `spendingEnabled` entrou em `GET /api/reminders` e no schema zod, mas não no mock de `web/e2e/layout.spec.ts`. A tela abriria com o interruptor `undefined`, e o "Salvar" falharia no zod com a mensagem do horário.
- **Por quê:** o mock é um objeto solto, sem tipo: typecheck, lint e vitest passam.
- **Como evitar:** a cada campo novo numa resposta usada pelo front, procurar um campo vizinho em `web/e2e` e acrescentar o novo nos mocks.
- **Regra em:** `web/e2e/layout.spec.ts` (mock de `/api/reminders`).

## L66 — Desde o PG 12, um CTE não garante "filtrar antes de somar"
*2026-12-11 · revisão `security` da [spec 024](specs/024-alertas-metas-e-resumos/spec.md), parte (a)*

- **O que aconteceu:** o claim do alerta de gasto filtrava em `candidates` (ligado, com aparelho, na janela, ainda não enviado) e só depois somava as despesas. Mas um CTE referenciado uma vez é embutido na consulta, e a ordem fica com o planejador. A janela vinha de um CTE de 1 linha, que não reduz nada na estimativa. Numa ordem ruim, as somas rodariam em todo ciclo, 1 440 vezes por dia.
- **Por quê:** desde o PostgreSQL 12, CTE deixou de ser barreira de otimização, salvo `MATERIALIZED` ou `FOR UPDATE`.
- **Como evitar:** `as materialized` no CTE que filtra; a condição de horário só com o parâmetro (vira um filtro avaliado uma vez); e uma guarda no C# para nem chamar o banco fora da janela. Dimensionar pela cota (L58, L65): 5 000 lançamentos por dia, sem teto total.
- **Regra em:** `0026_alerta_de_gasto.sql` (`candidates as materialized`), `ReminderRules.IsAfternoonWindow`, `DailyReminderJob.RunSpendingAsync`.

## L65 — Reaproveitar a consulta de uma tela num agregado multiplica o custo pela cota
*2026-12-11 · revisão `security` da [spec 023](specs/023-proxima-fatura-no-inicio/spec.md)*

- **O que aconteceu:** o bloco "Faturas" do Início chamava o `GetPeriodAsync`, feito para a tela de UMA fatura (até 2 000 linhas e a soma), duas vezes por cartão, cada uma numa transação. Pela cota da 0023 (50 contas), um GET viraria 101 transações e até 200 mil linhas lidas e jogadas fora, para usar dois números por período.
- **Por quê:** o método reaproveitado devolve mais do que o novo chamador precisa, e o laço multiplica pelo número de contas, que é limitado pela cota e não pelo uso de hoje (L58).
- **Como evitar:** rota que agrega N itens faz uma consulta em lote, só com as somas, numa sessão. A tela e o bloco usam o mesmo SQL de soma, para nunca divergirem. Dimensionar pela cota.
- **Regra em:** `IInvoiceStore.GetTotalsAsync` (e o `GetPeriodAsync` soma pelo mesmo SQL), `ListNextInvoicesHandler`, `InvoiceStoreTests.Batch_totals_match_the_invoice_screen_and_ignore_other_people`.

## L64 — `OnMessageReceived` com `Token = null` faz o JwtBearer ler o cabeçalho
*2026-12-11 · revisão `security` da [spec 022](specs/022-chave-de-acesso-pessoal/spec.md)*

- **O que aconteceu:** o `OnMessageReceived` punha em `context.Token` o cookie da sessão, e o comentário dizia "nunca do header Authorization". Sem cookie, porém, o `Token` ficava `null`, e o handler voltava ao padrão: ler o `Bearer <jwt>` do cabeçalho. Um access token passava a valer fora do cookie.
- **Por quê:** `null` em `context.Token` quer dizer "não escolhi", e não "não há token".
- **Como evitar:** sem cookie, `context.NoResult()`. O teste `A_session_token_in_the_authorization_header_is_not_a_session` fixa isso.
- **Regra em:** `AuthenticationSetup`, `AccessKeyApiTests`.

## L63 — Em `PartitionedRateLimiter.CreateChained`, o limite mais estreito vem primeiro
*2026-12-11 · revisão `security` da [spec 022](specs/022-chave-de-acesso-pessoal/spec.md)*

- **O que aconteceu:** o encadeado pedia primeiro o teto da pessoa (300/min) e depois o da chave (60/min). Quando o da chave recusava, a permissão da pessoa já estava gasta: a janela fixa não a devolve. Um assistente em laço travaria o app da pessoa no navegador, o contrário do que o comentário prometia.
- **Por quê:** o encadeado pede em ordem e só descarta as permissões já obtidas. Descartar uma permissão de janela fixa não a devolve.
- **Como evitar:** o mais estreito primeiro. O teste `A_key_over_its_limit_does_not_spend_the_owner_browser_limit` falha na ordem errada (conferido).
- **Regra em:** `RateLimitingSetup.AddVelosRateLimiting`, `AccessKeyApiTests`.

## L62 — Esperar o `invalidateQueries` no hook pode matar os callbacks do `mutate`
*2026-12-11 · revisão `qa` da [spec 022](specs/022-chave-de-acesso-pessoal/spec.md)*

- **O que aconteceu:** o `onSettled` do `useRevokeAccessKey` devolvia a promise do `invalidateQueries`. O TanStack Query espera essa promise antes de chamar os callbacks do `mutate()`. A lista recarregava antes, a linha virava "Revogada" e desmontava o diálogo, e o `setOpen(false)` do `mutate` nunca rodava: o diálogo sumia de uma vez e o foco caía no `body`.
- **Por quê:** os callbacks do hook rodam antes dos do `mutate`, e os do `mutate` são descartados quando o componente que os passou já desmontou.
- **Como evitar:** quando a ação muda o item que contém o diálogo, o hook invalida sem esperar (`() => void queryClient.invalidateQueries(...)`), e o diálogo fecha, move o foco (`finalFocus`) e anuncia o resultado (`role="status"` na seção, que não desmonta).
- **Regra em:** `web/src/features/access-keys/api.ts`, `RevokeAccessKeyDialog`.

## L61 — Dispensar o CSRF por um cabeçalho só é seguro se o cabeçalho obriga a autenticar
*2026-12-11 · revisão da [spec 022](specs/022-chave-de-acesso-pessoal/spec.md)*

- **O que aconteceu:** o rascunho da spec isentava do CSRF todo pedido com `Authorization: Bearer`. Numa rota pública (`[AllowAnonymous]`, como o login) ou com um cookie junto, o pedido passava sem o cabeçalho anti-CSRF e sem nenhuma chave válida.
- **Por quê:** a isenção olhava a forma do pedido, e quem decide se a chave vale roda depois, e só onde há `[Authorize]`.
- **Como evitar:** quem pula o CSRF entra num caminho que não admite meio-termo: o `PersonalAccessTokenGate` recusa (401/403/429/503) todo pedido com o cabeçalho que não tenha uma chave válida numa ação marcada, antes da autorização. Com o cabeçalho, o cookie nem é lido.
- **Regra em:** `PersonalAccessTokenGate`, [ADR 0031](adr/0031-chave-de-acesso-pessoal.md), `AccessKeyApiTests`.

## L60 — O `UseRateLimiter` roda depois da autenticação
*2026-12-11 · revisão da [spec 022](specs/022-chave-de-acesso-pessoal/spec.md)*

- **O que aconteceu:** o esquema da chave consulta o banco para saber de quem ela é. Na ordem do pipeline, a autenticação vem antes do `UseRateLimiter`, então chaves inventadas em massa chegariam todas ao banco sem limite nenhum.
- **Por quê:** o limite geral é por pessoa (`sub`), e por isso precisa do usuário já autenticado.
- **Como evitar:** autenticação que gasta banco ou rede limita a si mesma antes: o handler conta 120 tentativas por minuto por IP (um limitador singleton, como o `SignOutLimiter`) e recusa o formato errado sem consultar.
- **Regra em:** `PersonalAccessTokenHandler`, `RateLimitingSetup.CreateAccessKeyLookupLimiter`.

## L59 — Função `security definer` destrutiva: "só quem chama" vale o que vale quem escreve os claims
*2026-12-11 · revisão de segurança da [spec 014](specs/014-lgpd-privacidade-e-termos/spec.md)*

- **O que aconteceu:** a primeira versão de `delete_my_account()` dava EXECUTE a `authenticated` e confiava no `auth.uid()`. Só que `authenticated` é o papel do Data API (PostgREST) e de todo store da API. Um access token pelo `/rest/v1/rpc`, se o Data API voltasse, ou uma injeção SQL em qualquer store, apagaria a conta sem a senha.
- **Por quê:** `auth.uid()` só lê `request.jwt.claims`, e quem escreve esse valor é quem está na conexão.
- **Como evitar:** a função destrutiva ganha um papel próprio, que a API assume só nesse caminho (molde do `velos_lockout`), e exige uma prova que não se forja só com o `sub`: a sessão viva em `auth.sessions`. O teste de catálogo fixa a ACL exata.
- **Regra em:** `0024_excluir_conta.sql`, [ADR 0030](adr/0030-excluir-conta-de-usuario.md), `SecurityHardeningTests.Catalog_has_no_open_doors`.

## L58 — Exportar "tudo do usuário" transforma a cota em arma
*2026-12-11 · revisão de segurança da spec 014*

- **O que aconteceu:** a exportação foi dimensionada pela conta de hoje (28 movimentações). Pela cota da 0023 (5 000 por dia), uma conta enche a memória da API (512 MB) em poucas semanas, e o documento passava por umas 10 cópias (string do Npgsql, árvore `JsonNode`, texto indentado, bytes).
- **Por quê:** a resposta cresce com o que a pessoa acumula, e o limite de quanto ela acumula é a cota, não o uso real.
- **Como evitar:** dimensionar pela cota. Teto (50 000), uma montagem por vez na API (`RateLimitingSetup.Export`), o banco indenta (`jsonb_pretty`) e a API só embrulha com `Utf8JsonWriter.WriteRawValue`, sem árvore. Acima do teto, o canal do titular.
- **Regra em:** `ExportMyDataHandler.MaxTransactions` e `RateLimitingSetup.Export`.

## L57 — Fechar o diálogo durante o pedido descarta o callback que navega
*2026-12-11 · revisão da [spec 014](specs/014-lgpd-privacidade-e-termos/spec.md)*

- **O que aconteceu:** os diálogos de excluir (conta, categoria, meta, movimentação e, agora, encerrar a conta) deixavam fechar com Esc ou "Cancelar" enquanto o pedido estava no ar. O `reset()` do fechamento descartava o `onSuccess` do `mutate`. O servidor apagava, mas a tela ficava no item apagado ou, no encerramento, numa tela sem sessão.
- **Por quê:** no TanStack Query, os callbacks passados ao `mutate(…, { onSuccess })` só rodam se o observador ainda existir e não foi resetado. Eles não são o lugar seguro para um efeito que tem de acontecer.
- **Como evitar:** diálogo destrutivo não fecha com `isPending` (`if (!next && m.isPending) return;` e "Cancelar" desativado). Se o efeito depende do cache, como o `queryClient.clear()` ao encerrar a conta, faça-o no mesmo passo da navegação e não num `onSuccess` do hook que roda antes.
- **Regra em:** os cinco diálogos (`*DeleteDialog.tsx`, `CloseAccountDialog.tsx`).

## L56 — O levantamento de dados de uma spec envelhece antes de o texto legal ser escrito
*2026-12-11 · [spec 014](specs/014-lgpd-privacidade-e-termos/spec.md) (LGPD)*

- **O que aconteceu:** a spec levantou em novembro o que o app faz com dado. Um mês depois, quatro coisas estavam erradas:
  - o host era a Hostinger, não o Fly.io;
  - os cookies tinham prefixo novo;
  - havia push (serviços do navegador) e Turnstile (Cloudflare), que a lista não citava;
  - o canal `privacidade@` não recebia email, porque o domínio não tem MX.
- **Por quê:** a política descreve o sistema **no dia da publicação**, e o sistema mudou entre a spec e a escrita.
- **Como evitar:** refazer a medição no dia de escrever ou mudar a política: `ipinfo` na VPS, colunas no `information_schema`, nomes de cookie no código, `nslookup -type=MX`, retenção dos logs no `compose.yml`. A tabela CA7 do `plan.md` diz onde conferir cada frase. Mudou o app num destes pontos, muda a política e a versão.
- **Regra em:** `docs/specs/014-lgpd-privacidade-e-termos/plan.md` (Conferência do texto contra o código) e `web/src/features/legal/contact.ts` (versão).

## L55 — CHECK com `length(trim(x))` aceita texto sem fim
*2026-12-11 · revisão de segurança da [spec 021](specs/021-endurecimento-seguranca/spec.md)*

- **O que aconteceu:** os limites de nome da `0009` e da `0013` mediam `length(trim(name))`. `'Conta'` seguido de um milhão de espaços passava, e uma conta guardava MBs.
- **Por quê:** o `trim()` servia para recusar nome só de espaços (`> 0`) e foi copiado para o limite superior.
- **Como evitar:** `trim()` só no limite de baixo. O de cima mede o texto bruto: `length(x) <= N`.
- **Regra em:** `0022_limites_e_regras_no_banco.sql` e no teste `Values_dates_and_texts_have_the_same_limits_as_the_api`.

## L54 — `ALTER DEFAULT PRIVILEGES … IN SCHEMA` não tira o EXECUTE de `PUBLIC`
*2026-12-11 · revisão de segurança da spec 021*

- **O que aconteceu:** a `0021` revogou os padrões "in schema public", e o teste de catálogo passou. Mesmo assim, toda função nova nasceria executável por `anon` e `authenticated` via `PUBLIC`.
- **Por quê:** o EXECUTE de `PUBLIC` em funções é um padrão **global** do Postgres (`defaclnamespace = 0`). A forma "in schema" só desfaz grants feitos por schema, e o teste só olhava as linhas por schema.
- **Como evitar:** `alter default privileges for role postgres revoke execute on functions from public;`, sem `in schema`, e testar a linha global.
- **Regra em:** `0021_privilegios_minimos.sql` e `SecurityHardeningTests.Catalog_has_no_open_doors`.

## L53 — Revogar um privilégio que o código em produção usa quebra a versão antiga
*2026-12-11 · revisão de segurança da spec 021*

- **O que aconteceu:** o plano dizia que a API antiga continuava funcionando depois das migrations. Não continuava: ela chamava o bloqueio de login como `anon`, e a `0020` tirou esse EXECUTE. O login por senha cairia (503) até a API nova subir, e voltar a imagem antiga não resolveria.
- **Por quê:** "o `velos_api` herda o papel" era falso. Ele é `noinherit` e recebe os papéis com `inherit false`.
- **Como evitar:** em migration que **tira** privilégio, conferir o que o código em produção chama e com qual papel. Ou subir em duas fases (dar → deploy → tirar), ou deixar a janela em segundos (construir a imagem antes, `db push`, trocar o contêiner) com o SQL de volta escrito antes.
- **Regra em:** [ADR 0028](adr/0028-privilegios-minimos-e-regras-no-banco.md), seção "Deploy".

## L52 — Testes de integração rodavam contra o banco de produção
*2026-12-11 · [spec 021](specs/021-endurecimento-seguranca/spec.md), achado VW-41*

- **O que aconteceu:** os testes de banco liam a connection string de uma variável e rodavam onde ela apontasse, na prática o Supabase de produção, criando e apagando linhas de um usuário de teste (ver L48 e L49).
- **Por quê:** não havia banco local, e o Supabase CLI local sobe ~2 GB de serviços.
- **Como evitar:** `scripts/test-db.ps1` sobe um Postgres 17 no Docker, aplica todas as migrations e roda os testes. O `DatabaseFact` **pula** qualquer host que não seja local.
- **Regra em:** [ADR 0027](adr/0027-postgres-local-para-testes-de-banco.md).

## L51 — O Supabase concede por padrão muito mais do que o app usa
*2026-12-11 · migrations `0020` e `0021`, achados VW-03 e VW-14*

- **O que aconteceu:** `anon` podia executar `reserve_login_attempt` (encher a tabela de bloqueios de qualquer e-mail) e, pelos *default privileges*, toda tabela nova nascia com grants para `anon` e `authenticated`, inclusive TRUNCATE.
- **Por quê:** o Supabase faz isso para o Data API funcionar sem configuração. O Velos nunca usou o Data API (ADR 0013), mas herdou os grants.
- **Como evitar:** a `0021` revogou os padrões. **Tabela nova = grant explícito na migration**, e o teste de catálogo em `SecurityHardeningTests` falha se `anon` ganhar algo.
- **Regra em:** [ADR 0028](adr/0028-privilegios-minimos-e-regras-no-banco.md) e no checklist do agente `security`.

## L50 — Check com `between` deixa passar NULL
*2026-12-10 · migration `0015_fatura_e_parcelas.sql`, corrigida pela `0016`*

- **O que aconteceu:** a check das parcelas dizia "ou as três colunas são nulas, ou `installment_number between 1 and installment_count`". Uma linha com grupo e sem número passou: `NULL between ...` dá NULL, e uma check só recusa **false**.
- **Por que:** em SQL, check com NULL é aprovada. O teste de integração que tentava gravar a linha torta foi quem achou.
- **Como evitar:** em check de "tudo ou nada", escrever `is not null` explícito em cada coluna do ramo preenchido, e ter um teste de integração que tenta gravar cada combinação com NULL.
- **Onde a regra mora agora:** `0016_parcelas_sem_nulos.sql` e `CardInstallmentRulesTests.cs`.

---

## L49 — Senha de teste fixa no código, em repositório público
*2026-11-07 · commit `08c1ec3`, encontrada pela revisão `security` da spec 013*

- **O que aconteceu:** a sonda E2E cadastrava uma conta por execução com a senha `Velos-E2E-Sonda-123!` escrita no `helpers.ts`. O repositório é **público**, e nenhuma dessas contas era apagada: ficaram **7 usuários vivos em produção com senha conhecida por qualquer pessoa que lesse o repo**. Não há dado financeiro real neles, mas são sessões autenticadas de verdade — dá para exercitar toda a superfície privada da API, sondar IDOR, escrever movimentações e queimar as cotas de `/token` e de email.
- **Por que:** o teste precisava de credenciais e ninguém perguntou "e se isto for lido por um estranho?". A senha parecia inofensiva porque a conta era "de teste" — mas a conta era **de produção**.
- **Como evitar:** teste que se autentica contra produção lê credenciais do **ambiente**, nunca do repositório, e usa uma conta **dedicada** cujo endereço também não aparece no repo (nomear a caixa é entregar metade do par). Teste que **cria** usuário em produção precisa saber apagá-lo; se não sabe, reutiliza uma conta fixa e limpa os dados no `finally`. E senha exposta é senha queimada: não se reaproveita, apaga-se o que a aceita.
- **Onde a regra mora:** `web/e2e/helpers.ts` (`requireEnv`) e a [revisão do ADR 0022](adr/0022-testes-e2e-com-playwright.md).

## L48 — Apagar conta de teste da produção quebra os testes de integração
*2026-11-07 · spec 013*

- **O que aconteceu:** `dotnet test api` passou a falhar **24 dos 33** testes de integração, todos com `validation_failed`. O erro real, escondido lá no fundo, era `23503: insert or update on table "accounts" violates foreign key constraint "accounts_user_id_fkey"`: o `Tests:UserId` dos user-secrets aponta para um usuário que **já não existe** em `auth.users` — foi apagado numa limpeza de contas de teste.
- **Por que:** o `DatabaseFactAttribute` pula o teste quando **falta** a connection string ou o `Tests:UserId`, mas não confere se o usuário ainda existe. Com um id que aponta para o vazio, ele não pula: falha. E o `StoreGuard` traduz FK/check/not null para `validation_failed`, que não diz nada sobre a causa.
- **Como evitar:** antes de apagar conta de teste da produção, conferir se ela não é o `Tests:UserId`. Ao ver `validation_failed` em massa nos testes de integração, ler a exceção do Postgres antes de procurar regressão no código — provavelmente é ambiente, não código.
- **Onde a regra mora:** `api/tests/Velos.Infrastructure.IntegrationTests/DatabaseFactAttribute.cs` (que ganharia muito em conferir a existência do usuário e pular com recado claro).

## L47 — Mudar a premissa de uma sonda E2E exige varrer a documentação
*2026-11-07 · spec 013 (T6), ADR 0022*

- **O que aconteceu:** a sonda `probe` deixou de cadastrar uma conta descartável e passou a entrar numa conta fixa. O código ficou certo em minutos; **seis lugares continuaram dizendo "conta descartável"**: o comentário do `playwright.config.ts`, o ADR 0022, o `ARQUITETURA.md`, o `CHANGELOG.md`, o `ci.yml` e a lição L45 aqui embaixo.
- **Por que:** a premissa de um teste vaza para a documentação inteira, porque é ela que explica *por que* o teste é daquele jeito. Quem muda o teste vê só o arquivo do teste.
- **Como evitar:** ao mudar o modelo de dados de uma sonda, rodar um `grep -rn` pelo termo antigo (`descartável`, `e2e-probe`) em `docs/`, `.github/` e nos comentários, e atualizar tudo **no mesmo commit**. Documentação que descreve comportamento envelhece em silêncio.
- **Onde a regra mora:** [ADR 0022](adr/0022-testes-e2e-com-playwright.md), na seção "Revisão — 2026-11-07".

## L46 — Num caminho de erro, o recado errado custa mais que o erro
*2026-11-07 · spec 013*

- **O que aconteceu:** quem se cadastrava no celular e abria o email de confirmação no computador — o caminho **mais comum** — via "Este link não é mais válido. Peça outro". Pedia outro link, abria noutro navegador de novo, e repetia. A conta já estava confirmada desde o primeiro clique: só faltava **entrar**.
- **Por que:** a troca PKCE precisa do verificador, que mora num cookie do navegador onde a pessoa se cadastrou. Sem ele a troca falha — e "a troca falhou" tinha sido traduzido para "o link não vale", que é outra coisa. Um único desfecho de erro cobria três situações diferentes.
- **Como evitar:** antes de escrever a mensagem de um caminho de erro, listar **todas** as situações que caem ali e perguntar, uma a uma, "o que esta pessoa deveria fazer agora?". Se a resposta muda, a mensagem tem de mudar junto. Aqui o sinal estava no banco o tempo todo: `email_confirmed_at` preenchido com `last_sign_in_at` nulo é a assinatura exata de quem confirmou e nunca conseguiu entrar.
- **Armadilha 1 — não inferir o que o provedor declara.** A primeira versão deduzia "foi confirmado" da *ausência* de `error`, e a spec registrou isso como "premissa a verificar à mão". O GoTrue manda `error` e `error_code` (ex.: `otp_expired`) na própria volta: ler esses parâmetros **primeiro** troca uma premissa por um contrato, e custa duas linhas.
- **Armadilha 2 — o desfecho novo engole o sinal de ataque.** Cookie de verifier adulterado ou de outro fluxo também cai em "sem verifier". Logar esse caso (cookie veio e não desprotegeu), senão a tentativa fica invisível.
- **Onde a regra mora:** [ADR 0023](adr/0023-confirmacao-de-email-tres-desfechos.md), RN9 da [spec 013](specs/013-confirmacao-de-email/spec.md) e `AuthCallbackController.ConfirmSignUp`.

## L45 — E2E contra a produção: conta descartável, asserts exatos e a árvore de acessibilidade
*2026-11-03 · spec 009/012, ADR 0022*

- **O que aconteceu:** a primeira suíte E2E do projeto tropeçou três vezes em armadilhas de quem nunca testou o próprio app de fora: (1) o assert `/categorias` **passava** com a página ainda em `/categorias/nova` — a criação da categoria tinha falhado e o teste seguia como se nada tivesse acontecido; (2) o campo de data não era localizável pelo placeholder "Escolha a data", porque o **nome acessível do botão vem do label do campo** ("Data"); (3) o CDP devolve `installabilityErrors`, não `errors`.
- **Por que:** testar contra a produção significa testar o app como um usuário — inclusive os detalhes de acessibilidade que o código "correto" esconde. Assert de URL por prefixo é assert fraco; placeholder não é rótulo; e protocolo de navegador tem seus próprios nomes de campo.
- **Como evitar:** em testes E2E, **todo passo que salva tem de provar que salvou** (URL exata + o item aparecendo na lista seguinte). Localizar por **nome acessível** (o que o leitor de tela veria) e, na dúvida, consultar o snapshot que o Playwright gera na falha — ele mostra a árvore de acessibilidade da página inteira. E as sondas contra produção vivem num projeto separado (`probe`), com limpeza, fora do CI de rotina. (A conta descartável por execução saiu em 2026-11-07 — ver a **L47**.)
- **Onde a regra mora:** [ADR 0022](adr/0022-testes-e2e-com-playwright.md) e os helpers de `web/e2e/helpers.ts`.

## L44 — TanStack Query "online" pausa queries offline para sempre
*2026-11-03 · spec 009 (CA6)*

- **O que aconteceu:** ao testar o CA6 (app sem internet), a tela de Transações ficava eternamente em "Carregando as transações…". O E2E com Playwright mostrou que **nenhuma requisição era disparada**: o TanStack Query, no `networkMode` padrão (`"online"`), **pausa toda query nova quando `navigator.onLine` é falso**. O estado de erro com "Tentar de novo" nunca chegava — e o usuário real veria um skeleton infinito, não o erro de conexão que a spec 009 promete (RN1/CA6).
- **Por que:** o padrão foi desenhado para "não gastar bateria tentando à toa" — mas esconde do usuário que a rede caiu, e pior: deixa saldo antigo na tela como se fosse atual. A spec já dizia o comportamento correto; o código padrão o contradizia em silêncio.
- **Como evitar:** critérios de **offline** têm de ser exercitados de verdade (cortando a rede numa sessão logada), não só raciocinados. No TanStack Query, apps que mostram estado de erro explícito usam `networkMode: "always"` — a query falha rápido e a UI decide. Deixar um teste de unidade prendendo a configuração, porque a regressão aqui é invisível nos testes de componente.
- **Onde a regra mora:** `web/src/lib/api/query-client.ts` (comentário + teste `query-client.test.ts`) e o E2E `probe` em `web/e2e/simulation.spec.ts`.

## L43 — Feature analítica não se testa com os dados que existem
*2026-11-03 · spec 012*

- **O que aconteceu:** a simulação de corte ficou pronta, com 386 testes na API e 58 no front, tudo verde. Ao abrir a tela no navegador, ela mostrava corretamente… *"Ainda não dá para simular"*. É o estado certo — os dados reais eram 8 transações de dois dias — mas não exercitava nada do que tinha sido construído. Para ver a tela de verdade foi preciso **semear** três meses de despesa numa conta de teste, conferir, e apagar tudo depois.
- **Por que:** uma feature que lê histórico só tem o que mostrar quando o histórico existe. Os testes cobrem os cenários porque os constroem; a tela, não — ela mostra o que o banco tem. Num app novo, o estado "sem dados" é o estado **normal**, e é fácil confundir "a tela funciona" com "a tela está vazia e eu não reparei".
- **Como evitar:** antes de dar por verificada uma tela que depende de histórico, perguntar **quais dados existem agora**. Se o cenário real é o estado vazio, semear os outros cenários numa conta de teste, conferir à mão, e apagar — confirmando no fim que só os dados semeados sumiram. E marcar na spec **como** cada critério foi verificado: "passou no teste" e "vi na tela" não são a mesma garantia.
- **Onde a regra mora:** [spec 012 → Critérios de aceite](specs/012-simulacao-de-corte/spec.md), que agora diz ao lado de cada um se foi navegador, teste, ou os dois.

## L42 — Cálculo duplicado entre front e API precisa de um teste que prenda os dois
*2026-11-03 · spec 012*

- **O que aconteceu:** a simulação recalcula o corte em memória enquanto a pessoa move o percentual, para não ir à rede a cada ajuste. Isso obriga a mesma aritmética a existir em C# e em TypeScript — com o mesmo arredondamento ao centavo, que não é óbvio: arredonda-se **uma vez só**, no valor mensal, e as projeções multiplicam o já arredondado. Arredondar noutra ordem faz 12× o número da tela não bater com o número da tela.
- **Por que:** duplicação deliberada por desempenho é legítima, mas as duas cópias envelhecem em silêncio. Nada no compilador liga uma à outra.
- **Como evitar:** quando a duplicação for deliberada, escrever **os mesmos números à mão dos dois lados** — aqui, os casos do CA1 e do CA2 em `SimulationRulesTests.cs` e em `simulation-math.test.ts`, com um comentário em cada ficheiro a apontar para o outro. Se alguém mexer num, o outro fica vermelho.
- **Onde a regra mora:** [plan.md da spec 012](specs/012-simulacao-de-corte/plan.md) → *Resumo da abordagem*.

## L41 — A vitrine de marketing cria expectativa de produto
*2026-11-02 · spec 010*

- **O que aconteceu:** a página inicial mostrava os gastos numa rosca e o app mostrava barras. O Pedro abriu o Início, não reconheceu o bloco e disse que "o dashboard não está ali", mandando como referência a tela da própria vitrine. Quando fui verificar, respondi que já estava feito — eu tinha olhado para o bloco, ele estava a falar do desenho.
- **Por que:** a vitrine e o app desenhavam a mesma informação em dois sítios, de formas diferentes, sem nada a ligá-los. Cada um evoluiu por seu lado, e a divergência só aparece quando alguém compara.
- **Como evitar:** o que a página inicial mostra é uma promessa. Telas de exemplo e telas reais da mesma informação partilham componente, ou a divergência volta. E antes de responder "já está", confirmar que é a **mesma coisa** que a pessoa está a pedir, não só o mesmo nome.
- **Onde a regra mora:** [ADR 0019](adr/0019-rosca-de-categorias-em-css.md) e [spec 010](specs/010-rosca-de-categorias/spec.md).

## L40 — "O email chegou" não é o mesmo que "o email está certo"
*2026-11-02 · pré-deploy, T9*

- **O que aconteceu:** com o Resend verificado, o email de recuperação passou a chegar — remetente certo, caixa de entrada, link funcionando. Tudo parecia pronto. Mas o corpo estava **em inglês**: *"Reset your password. We received a request…"*. Era o template padrão do GoTrue, não o `supabase/templates/recovery.html` do repositório.
- **Por que:** os modelos vivem em dois sítios. O repositório guarda o HTML, mas **quem manda é o painel do Supabase**, e publicar lá é manual e fora do git. Até 2026-10-13 o Supabase nem deixava editar modelo sem SMTP próprio, por isso o passo C3 ficou parado e ninguém reparou — ninguém tinha visto um email real antes.
- **Como evitar:** ao ligar um provedor de email, não parar em "o fluxo funciona". **Abrir o email e lê-lo**: idioma, remetente, assunto, aparência. Depois de publicar modelo no painel, enviar um de teste e conferir que é mesmo o do repositório.
- **Onde a regra mora:** [ROADMAP → item 3 do pré-deploy](ROADMAP.md); a regra de idioma está no `CLAUDE.md` (*interface e mensagens em português do Brasil, com acento*).

## L39 — Falha de envio de email aparece como erro genérico: a causa só está nos auth logs
*2026-11-02 · pré-deploy, T9*

- **O que aconteceu:** ao pedir o link de recuperação, o front mostrou *"Não foi possível falar com o servidor de autenticação"* e o log da API registrou só `HTTP 500, código unexpected_failure`. Nada dizia **por que**. A causa real estava nos **auth logs do Supabase**: `550 "The veloswallet.com.br domain is not verified"` — o Resend recusou o envio porque o domínio ainda não tinha sido verificado no painel, mesmo com o DNS já publicado.
- **Por que:** o GoTrue não devolve o erro do SMTP na resposta HTTP (e é certo que não devolva — vazaria infraestrutura). Ele vira `unexpected_failure`, e a API, corretamente, não vaza mensagem do Supabase.
- **Como evitar:** diante de `unexpected_failure` em qualquer rota de email (`/recover`, `/signup`, `/resend`), **ir direto aos auth logs** antes de suspeitar do código. O campo `error` do evento traz a mensagem do SMTP inteira.
- **Onde a regra mora:** [ROADMAP → O que falta, item 1](ROADMAP.md).

## L38 — Conferir DNS no servidor errado faz parecer que a zona não publicou
*2026-11-02 · pré-deploy, Registro.br*

- **O que aconteceu:** o pré-deploy ficou parado ~1 dia com a nota "o DNS ainda não responde", porque o `nslookup` era feito contra `a.auto.dns.br`. Os registros estavam publicados desde o início: o domínio está delegado a **`a.sec.dns.br` / `c.sec.dns.br`**.
- **Por que:** o `a.auto.dns.br` responde SOA para o domínio (e até declara `NS = a.auto/b.auto`), mas não serve a zona publicada — devolve *Non-existent domain* para tudo, o que a olho é idêntico a "ainda não propagou".
- **Como evitar:** nunca assumir o servidor autoritativo. Primeiro `nslookup -type=NS <domínio> 8.8.8.8` para descobrir a delegação real, depois consultar **esse** NS, e só então confirmar a propagação num resolver público.
- **Onde a regra mora:** [ROADMAP → Infraestrutura já contratada](ROADMAP.md).

## L37 — Rastreamento de cliques quebra link de uso único
*2026-11-02 · pré-deploy, Resend*

- **O que aconteceu:** ao adicionar o domínio no Resend, o **click tracking vinha ligado por padrão**. Ele reescreve todo link do email para passar por um domínio de rastreio antes de redirecionar.
- **Por que importa aqui:** o link de recuperação de senha é **de uso único**. Qualquer scanner de email corporativo, antivírus ou preview de link que siga o endereço **consome o código** — e o clique da pessoa falha. É uma das causas clássicas de "o link não funciona". Fora que coletar cliques contraria o princípio *"Privado por padrão"* da [VISAO](VISAO.md).
- **Como evitar:** em email transacional, click tracking e open tracking **desligados**. Conferir na criação do domínio, não depois.
- **Regra em:** painel do Resend, domínio `veloswallet.com.br` → *Advanced options*.

## L36 — O navegador embutido do Claude não registra service worker
*2026-11-01 · spec 009 (PWA) e SEC-004*

- **O que aconteceu:** depois de ligar a CSP completa, o service worker parou de registrar com *"An unknown error occurred when fetching the script"*. Culpei a CSP e mudei o middleware para mandar a política só no HTML.
- **Por que:** era falso. No **Chrome de verdade** o SW registra normalmente, **com** a CSP em toda resposta — o navegador embutido simplesmente não suporta service worker. A mudança foi revertida.
- **Como evitar:** PWA e service worker se testam no Chrome, nunca no painel embutido. E mudança de comportamento justificada por hipótese não confirmada **se reverte**, não se mantém "porque também é defensável".
- **Regra em:** `api/src/Velos.Api/Configuration/SecurityHeadersMiddleware.cs` (a CSP vai em toda resposta, como a revisão de segurança anterior exigia).

## L35 — Modo avançado do Registro.br tem dois pedágios
*2026-11-01/02 · pré-deploy, DNS*

- **O que aconteceu:** criar TXT e CNAME exige o **modo avançado** da zona. Ao ligar, (a) a volta ao modo básico fica **travada por 2 horas** e (b) o domínio entra em **"em transição"** e recusa registros por alguns minutos.
- **E depois:** salvar **não é** publicar. Os registros persistem no painel na hora, mas o DNS só responde quando o Registro.br publica a zona, em lotes.
- **Como evitar:** conferir no servidor autoritativo, não no resolver local — `nslookup -type=TXT <nome> a.auto.dns.br`. E conferir os valores no DOM antes de salvar: a chave DKIM aparece truncada na tela, e é onde um erro passa despercebido.
- **Regra em:** [ROADMAP](ROADMAP.md), seção "Antes do deploy em produção".

## L34 — Hover com opacidade derruba o contraste que o estado normal tinha
*2026-11-01 · spec 006, T8*

- **O que aconteceu:** o botão de confirmar exclusão virou cor sólida e passou a medir 5,69:1, mas o hover era `bg-destructive/80`: a opacidade deixa o fundo do cartão aparecer por baixo, o fundo clareia e o contraste cai para 4,22:1 (escuro) e 3,63:1 (claro).
- **Por que:** medir só o estado de repouso. Um fundo com alfa não é uma cor: depende da superfície atrás dele, que muda entre cartão, popover e página.
- **Como evitar:** ao mexer num componente de `ui/`, medir **repouso e hover**, nos dois temas. Para escurecer/clarear sem perder contraste, usar `color-mix(in oklch, <cor>, var(--foreground) N%)`, que o `secondary` já usava, em vez de reduzir a opacidade.
- **Regra em:** `web/src/components/ui/button.tsx` (variante `destructive`) e os contrastes anotados em `web/src/styles/globals.css`.

## L33 — Porcentagem arredondada mente nos extremos
*2026-11-01 · spec 006, T8*

- **O que aconteceu:** `Math.round(current / target * 100)` mostrava a barra cheia e "100%" ao lado de "Faltam R$ 10,00", e "0%" com barra vazia depois do primeiro aporte pequeno.
- **Por que:** o arredondamento alcança os extremos antes do estado real: 99,5% vira 100 e 0,4% vira 0.
- **Como evitar:** em barra de progresso, os extremos vêm do **estado** (atingida = 100, nada guardado = 0) e o arredondamento fica preso entre 1 e 99.
- **Regra em:** `web/src/features/goals/GoalProgress.tsx` (`progressPercent`).

## L32 — Testes de integração em paralelo misturavam os totais do mesmo usuário
*2026-10-18 · spec 005, T4*

- **O que aconteceu:** `DashboardStoreTests` comparava a contagem de contas "antes/depois" e às vezes dava 0 em vez de 2: outras classes, rodando ao mesmo tempo com o mesmo usuário de teste, criavam e apagavam contas no meio.
- **Por que:** o xUnit roda classes diferentes em paralelo por padrão, e o banco real é compartilhado.
- **Como evitar:** testes de integração contra o banco real rodam em sequência.
- **Regra em:** `api/tests/Velos.Infrastructure.IntegrationTests/AssemblyInfo.cs` (`DisableTestParallelization`).

## L31 — Teste que depende de view nova falha até a migration ser aplicada
*2026-10-18 · spec 005*

- **O que aconteceu:** dois testes do dashboard falharam (`database_unavailable` e totais zerados) e pareciam bug, mas a view `category_spending` ainda não existia no banco.
- **Como evitar:** antes de diagnosticar, rodar `npx supabase db push --dry-run`; se a migration da task está pendente, aplicar (com a aprovação do Pedro) e rodar `dotnet test` de novo. Em query de soma com `join` numa tabela de apoio, pôr `user_id` também na condição do `join`.

## L30 — Mockup HTML com JavaScript não aparece inteiro no visualizador do celular
*2026-10-17 · spec 002*

- **O que aconteceu:** o `mockup.html` enviado ao celular apareceu sem ícones nem as grades de cor e ícone: o visualizador não roda os scripts nem o lucide do CDN.
- **Como evitar:** para revisão no celular, mandar PNG de cada tela (Playwright, `locator.screenshot`); o HTML fica para abrir no navegador do PC.

## L29 — Invalidar a lista depois de excluir também refaz o GET do item excluído
*2026-10-17 · spec 002, T11*

- **O que aconteceu:** `invalidateQueries(["accounts"])` também invalida `["accounts", id]`; com a tela de edição ainda montada, o React Query buscou a conta apagada e recebeu 404.
- **Como evitar:** depois do `DELETE`, `removeQueries` no item e `invalidateQueries` com `predicate` (ou `exact: true`) que deixa o item de fora.
- **Regra em:** `useDeleteAccount` e `useDeleteCategory` (`features/*/api.ts`).

## L28 — Contraste "de antes" escrito de memória estava errado
*2026-10-17 · spec 002, T9*

- **O que aconteceu:** no comentário dos tokens das categorias, os valores do hex original ("2,67" e "1,87") foram escritos sem medir; os reais eram 2,53 e 1,81. A contagem de cores ajustadas também saiu errada (eram as 12, não 9).
- **Como evitar:** todo número de contraste em comentário sai de um script de medição (luminância WCAG), inclusive o "antes"; contagens saem da tabela final, não de cabeça.

## L27 — Cookie de refresh inventado fazia a API chamar o Supabase a cada request
*2026-10-17 · spec 002, T15 (auditoria de segurança)*

- **O que aconteceu:** o `TokenRefreshMiddleware` tentava renovar com qualquer `velos_rt`, inclusive inventado, em rotas sem rate limit. O GoTrue responde `validation_failed`, tratado como "indisponível", e o cookie nunca era apagado. Como o Supabase limita por IP — o da API —, isso esgotaria a cota de renovação de todos (a mesma raiz da L24).
- **Como foi resolvido:** refresh recusado com 4xx (exceto 429) vira sessão encerrada; as tentativas de refresh têm limite de 30/min por IP no middleware.
- **Como evitar:** toda chamada da API a um serviço externo disparada por dado do cliente (cookie, header, corpo) precisa de limite por cliente na API, inclusive as que acontecem em middleware, fora das rotas de auth.
- **Regra em:** `RateLimitingSetup.CreateRefreshLimiter` e [ARQUITETURA → Sessão](ARQUITETURA.md#sessão).

## L26 — Código de erro novo na API sem mensagem no front vira "tente de novo"
*2026-10-15 · spec 001, T23 (agente `qa`)*

- **O que aconteceu:** `reset_link_invalid`, `reset_not_allowed`, `google_failed` e `session_expired` não estavam em `OWN_MESSAGES`. Com o link de recuperação vencido, a tela dizia "Algo deu errado. Tente de novo", o que nunca resolve.
- **Como evitar:** ao criar um `AppError` na API, abrir também `web/src/features/auth/errors.ts` e incluir o `code`.
- **Regra em:** comentário de `OWN_MESSAGES` em `errors.ts`.

## L25 — Conferir e registrar em transações separadas abre corrida
*2026-10-15 · spec 001, T23 (agente `security`)*

- **O que aconteceu:** o login consultava o bloqueio, chamava o Supabase e só depois registrava a falha. 8 tentativas em paralelo para o mesmo email chegavam as 8 ao Supabase, passando do limite de 5.
- **Como foi resolvido:** a migration `0008` reserva a tentativa ANTES, com `select ... for update`; agora chegam 5.
- **Como evitar:** contador de segurança se reserva atomicamente antes da ação, nunca "lê, age, registra".
- **Regra em:** [ADR 0014](adr/0014-bloqueio-de-tentativas-de-login.md), `0008_reserve_login_attempt.sql`.

## L24 — Com a API no meio, o limite por IP do Supabase enxerga um IP só
*2026-10-15 · spec 001, T23 (agente `security`)*

- **O que aconteceu:** o ADR 0014 contava com "o limite por IP do Supabase, por cima". Mas a API chama o Supabase servidor a servidor: para ele, todo usuário tem o IP da API, e um atacante travaria o login de todo mundo.
- **Como evitar:** o limite por cliente passa a ser responsabilidade da API (`RateLimitingSetup`). Em produção, `ForwardedHeaders` restrito ao proxy para enxergar o IP real.
- **Regra em:** [ARQUITETURA → Sessão](ARQUITETURA.md#sessão).

## L23 — Endereço público vem de configuração, nunca do `Host` da request
*2026-10-15 · spec 001, T23 (agente `security`)*

- **O que aconteceu:** os links de volta do Google e do email eram montados com `Request.Scheme + Request.Host`. Um `Host` forjado chegava ao link; atrás do proxy TLS o esquema viraria `http`, e a correção "fácil" (curinga nas Redirect URLs) permitiria roubar o `code` do PKCE e tomar a conta pela recuperação.
- **Como evitar:** `App:PublicOrigin` na configuração; Redirect URLs do Supabase exatas, sem curinga de host.
- **Regra em:** `api/src/Velos.Api/Configuration/PublicOrigin.cs`, [ROADMAP → antes do deploy](ROADMAP.md).

## L22 — Validar a saída de um redirect, não só a entrada
*2026-10-15 · spec 001, T23 (agente `security`)*

- **O que aconteceu:** `/..//site.com` passava na checagem de `//` e virava `//site.com` depois que o parser de URL removia o `..`.
- **Como evitar:** toda sanitização que normaliza confere o resultado de novo.
- **Regra em:** `SafeRedirect.cs` e `redirect.ts` (+4 casos de teste).

## L21 — Tempo vindo de outro relógio precisa de limite
*2026-10-15 · spec 001, T22*

- **O que aconteceu:** o fim do bloqueio vem do relógio do banco; com o desta máquina 5 s atrasado, a tela dizia "11 minutos" para um bloqueio de 10.
- **Como evitar:** valor de tempo calculado entre dois relógios fica entre limites conhecidos (`Math.Clamp`).
- **Regra em:** `LoginLockoutPolicy.MinutesLeft`.

## L20 — "Confirm email" ligada no painel, contra a decisão da spec
*2026-10-15 · spec 001, T22*

- **O que aconteceu:** o cadastro falhava com `email_address_invalid` (para `@example.com`) e depois `over_email_send_rate_limit`. Os dois só aparecem quando o Supabase **tenta enviar email** no cadastro: a *Confirm email* estava ligada, contra a Revisão 1 da spec. O limite de email é por hora, e travou os testes.
- **Como evitar:** o log da API registra o código exato do Supabase ("Supabase Auth recusou {endpoint}: HTTP x, código y"): ler antes de supor. Contas de teste com domínio que tenha MX (`@mailinator.com`), nunca `@example.com`.
- **Regra em:** [ARQUITETURA → Auth](ARQUITETURA.md#auth).

## L19 — Proxy do Vite na forma curta troca o `Host`
*2026-10-15 · spec 001, T22*

- **O que aconteceu:** `"/api": url` liga `changeOrigin` sem avisar. A API recebia `localhost:5080` em vez de `localhost:3000`.
- **Como evitar:** escrever o proxy por extenso, `{ target, changeOrigin: false }`, e não depender do `Host` para nada importante (L23).
- **Regra em:** comentário em `web/vite.config.ts`.

## L18 — Heredoc no Bash do agente come barras invertidas
*2026-10-12 · spec 001, T10*

- **O que aconteceu:** um arquivo de teste criado por heredoc saiu com `\\` virando `\`, e pareceu que uma regex estava quebrada.
- **Como evitar:** código com barras invertidas se cria com a ferramenta de escrever arquivo, não por heredoc.

## L17 — Smart App Control do Windows bloqueou DLL do `dotnet build`
*2026-10-12 · spec 001, T13*

- **O que aconteceu:** "Uma política de Controle de Aplicativo bloqueou este arquivo" (0x800711C7) na `Velos.Application.dll`. Bloqueio por reputação, parece aleatório (a DLL da T11 passou).
- **Como foi resolvido:** o Pedro desligou o Smart App Control. Alternativa: .NET no WSL2.
- **Como evitar:** é pré-requisito de máquina para desenvolver no Windows 11.

## L16 — Entrada de MCP que instalava em vez de iniciar
*2026-10-12*

- **O que aconteceu:** a entrada `firecrawl` do `~/.claude.json` tinha como comando `npm install -g firecrawl-mcp`, que instala e termina; o servidor nunca subia.
- **Como foi resolvido:** trocada pela versão HTTP com OAuth.

## L15 — Git Bash converte `/c` em `C:/` nos argumentos
*2026-10-12*

- **O que aconteceu:** o `.mcp.json` saiu com `"C:/"` onde deveria haver `"/c"` (argumento do `cmd`), por causa da conversão de caminhos do MSYS.
- **Como evitar:** conferir o arquivo gerado; para argumentos assim, usar PowerShell ou editar o JSON direto.

## L14 — PowerShell 5.1 remove o `--` ao chamar executáveis
*2026-10-12*

- **O que aconteceu:** `claude mcp add ... -- cmd /c ...` falhou com "unknown option '-y'": o PowerShell engoliu o `--`.
- **Como evitar:** passar `'--'` entre aspas.

## L13 — Testar regra de senha pela API de cadastro gasta a cota de email
*2026-10-12 · spec 001*

- **O que aconteceu:** testar regras de senha via `POST /auth/v1/signup` esgotou o limite de envio do servidor de email padrão do Supabase e travou todo cadastro por cerca de 1 hora. O limite é checado antes da senha.
- **Como evitar:** regras de senha se testam nos testes unitários (`PasswordPolicy`) e no formulário, nunca pelo cadastro real.
- **Regra em:** [plano da spec 001 → Riscos](specs/001-autenticacao/plan.md#riscos-e-armadilhas).

## L12 — Estado medido a cada quadro no topo da árvore derruba o desempenho
*2026-10-12 · spec 003*

- **O que aconteceu:** os fios da página inicial são recalculados a cada quadro da inclinação com o mouse. O resultado ficava em `useState` no `Story`, que re-renderizava a página inteira a ~60 fps. Lighthouse no celular: 85–90.
- **Como foi resolvido:** o hook passou para dentro do `ConvergeWires`, o único componente que desenha os fios. Lighthouse: 93–96.
- **Como evitar:** estado que muda a cada quadro mora no componente que o desenha (ou vai direto para CSS vars/atributos do DOM), nunca num componente alto da árvore.
- **Regra em:** comentário em `web/src/features/landing/ConvergeWires.tsx`.

## L11 — Destaque que troca o fundo quebra o contraste medido
*2026-10-12 · spec 003*

- **O que aconteceu:** a linha destacada no iPhone ganhava fundo de card. No tema escuro, o vermelho da dívida sobre esse card caiu para 3,71:1 (Lighthouse).
- **Como evitar:** destacar com contorno e sombra, sem mudar o fundo, para os pares de texto continuarem os já medidos em `globals.css`. Se um estado trocar o fundo, remedir todos os textos que ficam em cima dele.
- **Regra em:** comentário de `.account-row[data-active]` em `web/src/styles/globals.css`.

## L10 — PR integrado antes de ter descrição e revisão
*2026-10-12 · PR #1*

- **O que aconteceu:** o PR #1 foi aberto pelo link do `git push` e integrado 18 s depois, com o título automático ("Chore/supabase sa east 1") e a descrição vazia. A descrição só foi escrita depois do merge.
- **Por que importa:** o PR é o registro do *porquê* de um conjunto de mudanças. Integrado sem descrição, o histórico fica só com o título automático.
- **Como evitar:** abrir o PR com `gh pr create` (título Conventional Commits + descrição completa) e só integrar depois de ler a descrição e conferir o checklist de testes.
- **Regra em:** [CLAUDE.md → Fluxo](../CLAUDE.md).

## L09 — Branch renomeada depois do merge
*2026-10-12*

- **O que aconteceu:** a branch `chore/supabase-sa-east-1` foi renomeada para `devpedro` depois de o PR #1 já estar integrado. O nome antigo ficou para sempre no commit de merge `3c3c76b`.
- **Como evitar:** decidir o nome da branch **antes** do primeiro push. A branch de trabalho é a `devpedro`.
- **Regra em:** [CLAUDE.md → Fluxo](../CLAUDE.md).

## L08 — Repositório do GitHub criado com README → históricos sem relação
*2026-10-12 · commit `de4bda8`*

- **O que aconteceu:** o repositório remoto foi criado pelo site com um "Initial commit" (README), enquanto o local já tinha 4 commits. O push foi recusado, e os históricos não tinham ancestral comum.
- **Como foi resolvido:** `git merge --allow-unrelated-histories`, mantendo o README do GitHub. **Sem `push --force`**, que teria apagado o commit remoto.
- **Como evitar:** ao criar repositório no GitHub para um projeto que já existe localmente, **não** marcar "Add a README".

## L07 — `gh auth login` interrompido no meio
*2026-10-12*

- **O que aconteceu:** o login parecia feito, mas o arquivo `%APPDATA%\GitHub CLI\hosts.yml` nem tinha sido criado. Faltava digitar o código de 8 caracteres em github.com/login/device e autorizar.
- **Como evitar:** o login só terminou quando o terminal mostra `✓ Logged in as pdfreitass`. Conferir com `gh auth status`.

## L06 — Chave secreta do Supabase colada no chat
*2026-10-12*

- **O que aconteceu:** a `sb_secret_…` foi colada duas vezes na conversa. Ela **ignora toda a RLS**: quem a tiver lê e apaga os dados de todos os usuários.
- **Como foi resolvido:** a chave foi apagada no painel (*Project Settings → API Keys*). O app não usa secret key, então nada quebrou.
- **Como evitar:** o app só precisa da **URL** e da **chave publicável**. Secret key nunca vai para chat, issue, commit ou variável `NEXT_PUBLIC_`.
- **Regra em:** [CLAUDE.md → Banco e segurança](../CLAUDE.md), [ARQUITETURA → Variáveis de ambiente](ARQUITETURA.md#variáveis-de-ambiente).

## L05 — Migrations coladas no SQL Editor, no projeto errado
*2026-10-12*

- **O que aconteceu:** as 4 migrations foram coladas e rodadas no SQL Editor do painel. Deram "Success", mas (a) no projeto de **us-west-2**, que ia ser substituído, e (b) sem registro no histórico de migrations do Supabase, o que faria um `db push` futuro tentar reaplicá-las e falhar.
- **Como evitar:** migrations **só** via `npx supabase db push`, com o projeto vinculado por `supabase link`. Antes, conferir o alvo com `npx supabase migration list`.
- **Regra em:** [CLAUDE.md → Banco e segurança](../CLAUDE.md), [ADR 0012](adr/0012-migrations-via-supabase-cli.md).

## L04 — Projeto Supabase criado na região errada
*2026-10-11 → 2026-10-12*

- **O que aconteceu:** o primeiro projeto (`yldlygsoponbvvyohcba`) foi criado em **us-west-2 (Oregon)**. O público é todo brasileiro, o que custa ~150–200 ms a mais por ida e volta ao banco.
- **Por que custou pouco:** foi percebido com o banco vazio. A região **não pode ser trocada** depois de criado o projeto; com dados, seria uma migração de verdade.
- **Como evitar:** ao criar qualquer recurso de infraestrutura (Supabase, Vercel, storage), escolher **São Paulo** (`sa-east-1` / `gru1`) e conferir a região antes de rodar a primeira migration (`npx supabase projects list`).
- **Regra em:** [ADR 0003](adr/0003-regiao-sa-east-1.md).

## L03 — Script npm com `$VAR` não roda no Windows
*2026-10-12 · commit `407d349`*

- **O que aconteceu:** `types:db` usava `--project-id $SUPABASE_PROJECT_ID`. No Windows o npm executa scripts via `cmd.exe`, que não expande `$VAR`. Além disso, a variável não estava definida em lugar nenhum.
- **Como evitar:** scripts do `package.json` sem sintaxe de shell específica. Preferir flags que leem configuração do projeto (`--linked`) ou um script Node.

## L02 — CLI do Supabase usado sem estar instalado
*2026-10-12 · commit `407d349`*

- **O que aconteceu:** o `types:db` chamava `supabase`, mas o CLI não estava instalado nem no projeto nem globalmente.
- **Como evitar:** ferramentas que os scripts usam entram como `devDependency`, com versão fixa no lockfile. Hoje: `supabase@^2.120.0`.

## L01 — Tabela criada sem `updated_at`
*2026-10-11 · migration `0001_init.sql`*

- **O que aconteceu:** `goal_contributions` foi criada sem `updated_at` e sem trigger, contrariando a regra do projeto. Só foi notado depois de a migration ser aplicada, então a correção exige uma `0005`.
- **Como evitar:** ao escrever uma migration com tabela nova, conferir a checklist: `user_id` + RLS + 4 policies + `created_at` + `updated_at` + trigger `set_updated_at`.
- **Pendência:** [ROADMAP → T1](ROADMAP.md#pendências-técnicas).

---

## Armadilhas conhecidas (evitadas desde o início)

Não chegaram a virar erro, mas estão aqui porque são fáceis de cometer neste stack.

| Armadilha | Consequência | Proteção atual |
|---|---|---|
| `new Date("2026-10-01")` | Em UTC-3 vira 30/09 às 21h | `parseDbDate` com `parseISO` |
| Dinheiro em `float` | `0.1 + 0.2 = 0.30000000000000004` | Centavos `bigint`, `parseCurrencyInput` só com dígitos |
| `sum()` do Postgres chega como string | Concatenação em vez de soma no JS | Cast `::bigint` nas views + `toCents()` |
| View sem `security_invoker` | Ignora a RLS e devolve dados de todos | `with (security_invoker = on)` nas 3 views |
| `auth.uid()` sem subquery na policy | Avaliado por linha, lento em tabela grande | `(select auth.uid())` |
| Client Supabase em variável de módulo no servidor | Sessão de um usuário vaza para outro | `createClient()` novo por request |
| `SECURITY DEFINER` sem `search_path` fixo | Função pode ser sequestrada | `set search_path = ''` |
| Verde vivo `#2ED38C` em texto no tema claro | Contraste 1,80:1 (reprova) | Token `--income` = `#1C7F54` no claro |
| `@supabase/auth-helpers-nextjs` | Pacote descontinuado | `@supabase/ssr` |
| Componente 21st.dev feito para Radix | Quebra com o shadcn atual (Base UI) | Revisar antes de colar |
