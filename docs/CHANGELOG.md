# Changelog

> Histórico de entregas, do mais recente para o mais antigo.
> Formato inspirado em [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/). Ainda não há versões publicadas, por isso as entradas são agrupadas por data e etapa.
> Atualize **ao terminar cada feature**, junto com o [ROADMAP](ROADMAP.md).

## [Não lançado]

### 2026-12-26 — Contas fixas, parte (a): cadastro e tela (spec 030) — falta publicar
#### Adicionado
- **Tela Contas fixas** (`/contas-fixas`): o que se repete todo mês, a pagar ou a receber, com quanto falta de cada um. Cadastrar, editar, pausar e excluir.
- **"Paguei" e "Recebi"** criam o lançamento, com valor e data que a pessoa pode mudar. **"Já lancei"** liga um que existe, sem lançar de novo; se houver um bem parecido, a tela pergunta "É este?". Dá para pular um mês e desfazer.
- A que ficou em aberto no mês passado aparece no alto, fora da soma deste mês.
- Bloco no Início, link em Contas e atalho "Cadastrar como conta fixa" em Assinaturas.
- Migration `0033`: tabelas `fixed_items` e `fixed_item_months`, com RLS e cotas ([ADR 0033](adr/0033-conta-fixa-nao-e-lancamento.md)).
#### Alterado
- Excluir uma conta avisa quantas contas fixas vão junto.
- A exportação dos dados inclui as contas fixas. Política de privacidade na versão 9.

### 2026-12-26 — Avisos de limite no celular, parte (b) (spec 029) — no ar
#### Adicionado
- **Um aviso no celular quando uma categoria chega perto do limite do mês e outro quando passa dele.** Entre 18:00 e 20:00, no máximo um por dia; cada categoria gera um de cada por mês. Não diz a categoria nem o valor: o toque abre a tela Limites.
- Interruptor **"Limites de gasto"** em Notificações, ligado por padrão. `PUT /api/reminders` aceita `limitEnabled`; sem ele, a preferência fica como estava.
#### Corrigido
- **Excluir uma meta no minuto do aviso não prende mais o envio nem cancela o aviso de metas das outras pessoas** (migration `0031`, L81).
- Renomear uma categoria no minuto do aviso não o faz sair de novo no dia seguinte, e a função aguenta milhares de pessoas no mesmo minuto (migration `0032`, L84).
#### Alterado
- O aviso de limite tem lugar próprio na tela do aparelho: o lembrete da noite, que chega pouco depois, não o apaga (L82).
- O texto do topo de Notificações não fala mais em "até três avisos por dia", e o convite do Início diz que também há avisos de metas, limites e resumos.
- Política de privacidade, versão 8.

### 2026-12-23 — Limite de gasto por categoria, parte (a) (spec 029, ADR 0032) — no ar desde 2026-12-23 (PR #78)
#### Adicionado
- **Tela "Limites de gasto"** (link em Categorias e no Início): quanto gastar por mês em cada categoria de despesa, quanto já foi e quanto resta. A média dos últimos 3 meses aparece como sugestão e nunca é gravada sozinha.
- **Bloco "Limites do mês" no Início**, com as 3 categorias mais perto do limite, só no mês corrente.
- `GET /api/limits`, `PUT` e `DELETE /api/categories/{id}/limit`, fechadas à chave de acesso.
- Migration `0030`: o limite na categoria, o registro dos avisos enviados e a função que os escolhe. Só acrescenta; os avisos em si vêm na parte (b).
- Token de cor `--warning` (âmbar), com o contraste medido nos dois temas.
#### Alterado
- A exportação de dados traz o limite e os avisos de limite. Política de privacidade, versão 7.

### 2026-12-13 — A categoria certa ao importar o extrato (spec 015, RN6 e RN9) — no ar desde 2026-12-23 (PR #77)
#### Corrigido
- **Loja nunca vista vem sem categoria, e não com a última usada.** A importação preenchia com a última categoria, sem aviso: a academia podia entrar em Transporte, e os gráficos e alertas ficavam errados.
- **A mesma loja é reconhecida com outra data, hora, código ou número de parcela na descrição.**
#### Adicionado
- **Escolher uma vez por loja:** a categoria escolhida numa linha vale para as outras do mesmo nome no arquivo, com um aviso; o que a pessoa mudou à mão não é alterado.
#### Alterado
- `POST /api/imports/preview`: cada linha traz `nameKey` (ou `null`), e `suggestedCategoryId` vem `null` na loja nunca vista. Sem migration.
- O radar de assinaturas usa a mesma lista de palavras de banco, agora maior ("liquidação", "estorno", "entre contas"…).
- O teste e2e de layout usa só nomes e valores inventados.

### 2026-12-12 — O radar de assinaturas com extrato importado (spec 027, RN8) — no ar (PR #70)
#### Corrigido
- **A tela "Assinaturas" reconhece a mesma cobrança quando o banco escreve data, hora ou código na descrição.** "COMPRA CARTAO 03/10 14:22 ACADEMIA X" e a de novembro eram nomes diferentes, e quem importava três meses de extrato via a lista vazia. Só a comparação mudou: a descrição guardada e a mostrada são as originais. Parcela importada ("PARC 03/10") continua de fora, e frase de banco sem nome ("BOLETO BANCARIO 8400123") não junta pagamentos.
#### Adicionado
- Link **"Ver assinaturas que se repetem"** na conclusão da importação, com teste e2e que importa um arquivo até lá.
#### Segurança
- Revisões `qa` e `security`: nada alto. Corrigido: descrições feitas de propósito levavam a consulta a 34 a 52 s com 100 mil lançamentos (agora até 10 s, L78); a consulta do radar tem tempo máximo de 10 s.

### 2026-12-12 — "Pagou a mais" que era dívida antiga (spec 025, RN9) — no ar (PRs #69 e #70)
#### Corrigido
- **A fatura fechada não chama mais de "a mais" o pagamento de uma dívida que o cartão já tinha.** Quem cadastrava o cartão já devendo (saldo inicial) e depois pagava essa fatura via "Nada a pagar · Pagou R$ X a mais". Agora lê "Pagou R$ X que o cartão já devia"; só o que passa também da dívida antiga é "a mais". O saldo e o disponível já estavam certos.
#### Alterado
- **Para quem integra pela chave de acesso** (spec 022), em `GET /api/accounts/{id}/invoice`: o campo novo `previousDebtPaidCents` (`null` na aberta e nas futuras), e o `overpaidCents` deixa de incluir essa parte. A soma dos dois é o valor que o `overpaidCents` trazia antes.

### 2026-12-12 — Radar de assinaturas (spec 027; ideia I6) — no ar (PR #67)
#### Adicionado
- Tela **"Assinaturas"** (`/assinaturas`, com link no Início): as despesas dos últimos 6 meses que se repetem com o mesmo nome e quase o mesmo valor, em 3 meses ou mais, com o total por mês e por ano e a próxima cobrança prevista. Só sugere: nada é cadastrado.
- `GET /api/subscriptions`, só leitura e fechada à chave de acesso (403). Sem migration.
- O e2e de layout roda com o navegador instalado (`E2E_CHANNEL=msedge`), sem baixar o Chromium (L75), e ganhou os mocks do radar e do bloco "Faturas", que faltava desde a spec 023.
#### Corrigido
- Formulário do cartão (spec 026): os campos do fechamento e do vencimento ficam alinhados quando só um rótulo quebra em duas linhas.
- **Quem entra numa aba onde a sessão de outra pessoa caiu sem "Sair" não vê mais, por instantes, os dados dela:** entrar, criar conta e trocar a senha limpam o que ficou em memória. Já existia antes desta spec.
#### Segurança
- Revisões `qa` e `security`: nenhum crítico nem alto. Corrigido: a consulta podia ficar quadrática com a estatística velha do banco (L76); a rota passa a uma consulta por vez por pessoa, com 2 na fila (429 além disso); testes das bordas de cada regra e da RLS separada do filtro; a contagem certa acima de 50 sugestões.
- Política de privacidade na **versão 6**: a tela Assinaturas faz a conta na hora e não guarda nada.

### 2026-12-12 — Fatura que fecha N dias antes do vencimento (spec 026) — no ar (PR #67)
#### Adicionado
- **"Como a fatura fecha"** no cartão: "Num dia do mês" (como antes) ou **"Dias antes do vencimento"** (1 a 25). É o caso da Cresol, que vence no dia 7 e fecha 11 dias antes: em 27/12, mas em 26/11 e 24/02. A tela da fatura, o bloco "Faturas" do Início e a situação de pagamento seguem o modo escolhido.
- `closingDaysBeforeDue` em `GET`, `POST` e `PUT /api/accounts`; com o vencimento, vem ele **ou** o `closingDay`, nunca os dois.
- Migration `0029_fechamento_antes_do_vencimento.sql` (aplicada em produção em 2026-12-12, antes do deploy): a coluna `accounts.closing_days_before_due` e as checks refeitas.
#### Alterado
- Sem o fechamento, a mensagem passa a ser "Informe também o fechamento da fatura" (antes, "o dia de fechamento"), igual no front e na API.
#### Segurança
- Revisões `qa` e `security`: nenhum crítico, alto nem médio de segurança. Corrigido: trocar de modo apagava o que foi digitado (L73); a mensagem do front sem par na API; a fábrica do calendário falha fechada fora das faixas; o SQL de volta da migration no plano (L74).

### 2026-12-12 — Fatura paga (spec 025; ideia I9) — no ar (PR #66)
#### Adicionado
- **A fatura fechada diz se está paga**, debaixo do total, com ícone e texto: "Paga" (e "Pagou R$ X a mais", se passou), "Paga em parte · falta R$ X" com "Já pagou R$ Y de R$ Z", "Sem pagamento lançado" ou "Nada a pagar". A aberta e as futuras não têm situação.
- `GET /api/accounts/{id}/invoice` devolve `paymentStatus` (`paid`, `partial`, `unpaid`, `nothingDue`), `remainingCents` e `overpaidCents`; os três vêm `null` na aberta e nas futuras.
#### Alterado
- **Um pagamento ao cartão aparece na fatura que ele pagou:** a que fechou por último antes da data dele. Antes aparecia na fatura do período da data. Quem paga a fatura de dezembro no dia 3/12 vê o pagamento em dezembro, e não mais em janeiro; o pagamento feito no próprio dia do fechamento paga a fatura anterior. É a mesma regra que o bloco "Faturas" do Início já usava (spec 023), e os dois dizem o mesmo valor.
- **"Pagar fatura"** só aparece na **última fatura fechada** e só quando falta pagar; já abre com o que falta. Na aberta, nas futuras e nas fechadas mais antigas, o botão some: um pagamento de hoje paga a última fechada.
- **Sem mês escolhido, a tela da fatura abre a mesma fatura do Início:** a fechada enquanto falta pagar e não venceu; depois, a aberta. Por isso, ao terminar de pagar a fechada, a tela passa sozinha para a aberta.
- Sai a linha "Pago neste período"; a lista de pagamentos se chama "Pagamentos desta fatura".
- **Para quem integra pela chave de acesso** (spec 022), na mesma rota:
  - `paymentsCents` e a lista `payments` deixam de ser "os pagamentos com data no período" e passam a ser "os pagamentos desta fatura" (os de depois do fechamento até o fechamento seguinte);
  - sem `month`, a rota deixa de devolver sempre a aberta e segue a escolha do Início. É a aberta quando `month == openMonth`.
#### Segurança
- Revisões `qa` e `security`: nenhum crítico. Corrigido: o botão em faturas fechadas antigas; a tela sem mês somava duas vezes (4× as linhas de antes, medido com `EXPLAIN ANALYZE`; agora as somas vêm numa consulta só e as linhas noutra, L70); compras e pagamentos com teto próprio, para os pagamentos nunca esconderem as compras (L71).

### 2026-12-11 — Resumos da semana e do mês (spec 024, parte c; ideia I1) — no ar (PR #65)
#### Adicionado
- **Resumo da semana:** um push às **segundas, entre 8:00 e 10:00**, quando a semana passada teve receita ou despesa (transferência não conta). O toque abre a tela nova **"Resumo da semana"** (`/resumo/semana`): entradas, saídas, resultado, as 3 categorias com mais gasto e a comparação em texto com a semana anterior ("R$ 45,00 a menos de despesas que na semana anterior"). ‹ › troca de semana até "Esta semana (até hoje)", que soma só até hoje e não compara.
- **Resumo do mês:** um push **no dia 1, entre 8:00 e 10:00**, sobre o mês que fechou; o toque abre o Início nesse mês. No Início, um mês fechado mostra a comparação das despesas com o mês anterior, e há o link "Ver resumo da semana".
- Numa segunda que é dia 1, saem os dois. Textos sem valor; títulos "Resumo da semana" e "Resumo do mês".
- Interruptores **"Resumo da semana"** e **"Resumo do mês"** na página Notificações, ligados por padrão. Um app aberto numa versão anterior não os religa.
- `GET /api/dashboard/week?start=` (fechada para chave de acesso) e `previousMonth` no `GET /api/dashboard`.
- Migration `0028_resumos.sql`: `week_summary_enabled`, `month_summary_enabled`, `week_summary_last_sent_on` e `month_summary_last_sent_on` em `reminder_settings`, e as funções `claim_due_week_summaries` e `claim_due_month_summaries`, só para o agendador.
- A política de privacidade passou para a **versão 5** (o que os resumos conferem e o que fica guardado).
#### Segurança
- Revisões `qa` e `security`: nenhum crítico, alto nem médio. Corrigido: a semana atual somava parcelas com data até domingo, apesar do "até hoje"; teste de que a pessoa não grava as datas de envio nem pelo insert.

### 2026-12-11 — Avisos de meta (spec 024, parte b; ideia I1) — no ar (PR #64)
#### Adicionado
- No máximo **um push de meta a cada 7 dias**, entre 12:00 e 14:00, na ordem: **quase lá** (uma meta chegou a 90% do alvo), **prazo chegando** (faltam 30 dias ou menos) e **parada** (30 dias sem movimento nas metas em andamento, no máximo uma vez por mês). "Quase lá" e "prazo chegando" saem uma vez por meta.
- Título "Metas", texto sem valor e sem o nome da meta; o toque abre Metas.
- Interruptor **"Avisos de metas"** na página Notificações, ligado por padrão. Um app aberto numa versão anterior não o religa.
- Migration `0027_aviso_de_metas.sql` (**ainda não aplicada em produção**): `goal_enabled`, `goal_last_sent_on` e `goal_stalled_sent_on` em `reminder_settings`; a tabela `goal_notices` (o que já saiu de cada meta; só a função escreve, a pessoa só lê as dela, apaga junto com a meta); e a função `claim_due_goal_alerts`, só para o agendador.
- A exportação de dados ganhou `avisos_de_meta`, e a política de privacidade passou para a **versão 4** (o que os avisos de meta olham e o que fica guardado).
#### Segurança
- Revisões `qa` e `security`: nenhum crítico nem alto. Corrigido: o "parada" relia todas as metas para cada pessoa (7 s com 4 000 pessoas, medido no banco local; agora uma passada só, L69); a `goal_notices` entrou na exportação e na política (L68), com um teste que falha quando nasce tabela nova com `user_id`; testes de desempate e de duas pessoas candidatas ao mesmo tempo.

### 2026-12-11 — Um título para cada aviso — no ar (PR #63)
#### Alterado
- O push deixa de ter o título fixo "Velos Wallet" e passa a dizer qual aviso é: "Lembrete do dia", "Gastos do mês", "Alerta de gastos", "Mercado" e "Teste de notificação". No iPhone, o sistema já mostra "from Velos" embaixo do título e não deixa tirar; com o título antigo, o nome aparecia duas vezes.

### 2026-12-11 — Push de tamanho fixo — no ar (PR #62)
#### Segurança
- Todo push sai cifrado com o mesmo tamanho (texto preenchido até 512 octetos, RFC 8188; 614 no fio). Antes, os avisos saíam com 46 tamanhos diferentes, e o serviço de push (Apple, Google, Mozilla, Microsoft) conseguia saber qual tinha saído sem decifrar nada. Um teste-guarda falha se um aviso novo não entrar na lista dos que se medem.

### 2026-12-11 — Alerta de gasto acima do normal (spec 024, parte a; ideia I1) — no ar (PR #61)
#### Adicionado
- Um push **por mês**, entre 15:00 e 18:00, quando as despesas do mês passam da **média mensal dos 3 meses completos anteriores** (soma ÷ meses com despesa, como a simulação da spec 012). O mês do primeiro lançamento da pessoa não entra na média; sem histórico, o alerta não sai.
- O texto diz o mês e "sua média mensal", nunca o valor, e abre o Início. No dia em que sai, o aviso das 15h não sai: no máximo um push na janela.
- Interruptor **"Alerta de gastos"** na página Notificações, ligado por padrão. Um app aberto numa versão anterior não o religa.
- Migration `0026_alerta_de_gasto.sql` (aplicada em produção em 2026-12-11): `spending_enabled` e `spending_last_sent_on` em `reminder_settings` e a função `claim_due_spending_alerts`, só para o agendador. A exportação leva as duas colunas novas.
- A política de privacidade passou para a versão 3: diz que o alerta compara as despesas do mês com a média e que só guarda a data do envio.
#### Segurança
- Revisões `qa` e `security`: nenhum crítico, alto nem médio. Corrigido: as somas só rodam para quem pode receber (`candidates as materialized`, e o job nem chama o banco fora das 15h–18h, L66); o `for update` repete `spending_enabled`; a função também é revogada do `service_role`. Testes novos: outra pessoa não entra nas somas, virada de ano, e a data de envio não se grava nem pelo `insert`.

### 2026-12-11 — Próxima fatura no Início (spec 023, ideia I8) — no ar
#### Adicionado
- Bloco **"Faturas"** no Início, logo abaixo dos saldos: uma linha por cartão com dia de fechamento e de vencimento, com o valor e a situação. Tocar abre a fatura daquele mês.
- Mostra a fatura **fechada** enquanto não vence e ainda há valor a pagar ("Fatura de dezembro · vence em 7 de dezembro"); depois, a **aberta** ("Fatura de janeiro, aberta · fecha em 27 de dezembro"), com o total até agora.
- Os pagamentos ao cartão feitos depois do fechamento abatem a fechada no bloco; com pagamento parcial, a linha diz "Já pagou R$ X de R$ Y".
- `GET /api/dashboard/invoices`, só com a sessão do navegador: a chave de acesso recebe 403.
- Sem migration. As somas de todos os cartões vêm numa consulta só (`IInvoiceStore.GetTotalsAsync`), e a tela da fatura passou a somar pelo mesmo SQL: bloco e tela nunca divergem.
#### Segurança
- Revisões `security` e `qa`: nenhum crítico nem alto. Corrigido o custo: a primeira versão lia as linhas de cada fatura, duas por cartão; pela cota de 50 contas, um GET seriam 101 transações e até 200 mil linhas (L65).
- `AccessKeyScopeTests` fixa a lista das 9 ações abertas à chave de acesso: abrir uma ação nova exige mudar o teste.

### 2026-12-11 — Chave de acesso pessoal (spec 022, ADR 0031) — no ar
#### Adicionado
- **Chaves de acesso** em `/perfil`: gerar (nome, validade de 30, 90 ou 365 dias e a senha atual), ver a chave uma vez com "Copiar", listar com a situação em texto e revogar com confirmação. No máximo 5 ativas.
- A API aceita `Authorization: Bearer vw_pat_…` (esquema `VelosPat`, escolhido por um policy scheme) em 9 ações: ler contas, fatura, categorias, painel e movimentações, e lançar movimentações. Editar e apagar ficam só no app (um assistente enganado por uma mensagem apagaria sem volta). Qualquer outra ação responde 403 `pat_scope_denied`; ação nova nasce fechada (`[AllowPersonalAccessToken]`).
- `GET/POST/DELETE /api/personal-access-tokens`, só com a sessão do navegador.
- Migration `0025_chaves_de_acesso.sql` (aplicada em produção em 2026-12-11): a tabela, a RLS, os papéis `velos_pat_resolver` e `velos_pat_issuer` e as funções `resolve_personal_access_token` e `create_personal_access_token`.
- A exportação leva as chaves (sem o hash); a política de privacidade passou para a versão 2.
#### Segurança
- O banco guarda só o SHA-256 da chave e os 4 últimos caracteres.
- Gerar exige a senha (mesmo caminho do login, com bloqueio e CAPTCHA) e uma sessão viva em `auth.sessions`: um access token roubado não gera chave pelo Data API.
- Pedido com o cabeçalho da chave pula o CSRF e a renovação, e por isso ou é uma chave válida no escopo, ou é recusado, inclusive nas rotas públicas.
- Limites: 120 tentativas por minuto por IP antes do banco, 60 pedidos por minuto por chave somados aos 300 da pessoa; formato errado nem chega ao banco.
- `last_used_at` gravado no máximo 1 vez por minuto; revogadas e vencidas somem 30 dias depois.
- Revisões `security` e `qa`: nenhum crítico nem alto. Corrigidos:
  - o limite da chave vem antes do teto da pessoa, e o pedido que a chave recusa não gasta o teto do navegador;
  - IPv6 conta pelo bloco /64 em todos os limites por IP (o login também ganha);
  - no máximo 16 consultas de chave ao banco ao mesmo tempo;
  - o JwtBearer não lê mais um `Bearer <jwt>` do cabeçalho quando não há cookie (já existia antes);
  - conta banida não entra pela chave; revogar não aceita data futura;
  - o diálogo da chave só fecha em "Já guardei"; ao revogar, o foco vai para o título da seção e o resultado é anunciado.

### 2026-12-11 — Triagem dos PRs do Dependabot (spec 021, achado VW-43)
#### Alterado
- **Front, produção** (PR #11): React 19.3.1, TanStack Query 5.108, React Router 8.5, React Hook Form 7.93, Zod 4.6.7, lucide-react 1.90 e cn 0.5.2.
- **Front, desenvolvimento** (PR #45): Vite 8.4, Vitest 5.1, Playwright 1.65, Tailwind 4.3.5 e `@vitejs/plugin-react` 6.3.
- **`@hookform/resolvers` 7** (PR #13): as quebras da 6 e da 7 são só nos resolvers do Effect e do TypeBox. O app usa só o `zodResolver`.
- **.NET:**
  - pacotes `Microsoft.*` de 10.0.12 para 10.0.16 (PR #39);
  - `coverlet.collector` de 6.0.4 para 10.1.1 (PR #17; os #24 a #27 eram o mesmo, um projeto por vez).
- **CI:** `setup-node` v7, `upload-artifact` v7 e `github-script` v9, ainda fixadas por SHA e com o comentário da versão (PRs #9, #42 e #43, que trocavam tag por tag).
- **Vídeo de lançamento** (PR #53, só `media/video-lancamento/remotion`): fonte Geist 5.3.1 e `@types/react` 19.3.3.
#### Fora, com o motivo
- **TypeScript 7** (PR #14): typecheck, testes e build passam, mas o `typescript-eslint` 8.75 só aceita TypeScript abaixo de 6.1 e para o lint ("does not support TS 7.0"). O Dependabot propõe de novo na próxima 7.x, e o CI mostra se já dá.
- **`@types/node` 26** (PR #37): passa na bateria, mas o código roda em Node 24 (Dockerfile e CI). O `dependabot.yml` agora ignora as majors do `@types/node`: trocar o Node primeiro, depois os tipos.
- **Remotion** (PRs #44 e #49 a #52): o `a381165` já tinha levado o vídeo à 4.0.549, com `ws`, `zod`, `terser` e `cross-spawn` nas versões dos PRs. O #44 faria o Remotion voltar à 4.0.547.
#### Verificado
- `scripts/test-db.ps1 -All`: 768 testes da API no Postgres local.
- No `web`: typecheck, lint, 99 testes, build, `npm audit --omit=dev` sem achados e a paridade da regra de senha.
- `dotnet list package --vulnerable`: nenhum pacote vulnerável.
- Vídeo: `tsc --noEmit` do projeto Remotion.

### 2026-12-11 — LGPD: privacidade, termos e a própria conta (spec 014, achado VW-40)
#### Adicionado
- **`/privacidade` e `/termos`**: páginas públicas, abertas com ou sem sessão, com sumário, versão e data. Cada frase foi conferida contra o código e o banco (lista no `plan.md`).
- **`/perfil`** (link no menu e no cabeçalho do celular):
  - corrigir o nome (`PUT /api/me`);
  - baixar tudo em JSON ou as movimentações em CSV para o Excel (`GET /api/me/exportar`), com `;`, BOM e fórmulas neutralizadas;
  - encerrar a conta com a senha (`DELETE /api/me`).
- **Encerrar a conta** apaga na hora a conta e tudo o que é dela, pela função `delete_my_account()` (migration `0024`, [ADR 0030](adr/0030-excluir-conta-de-usuario.md)). A senha passa pelo mesmo bloqueio de tentativas do login.
- Links para a política e os termos na página inicial, nas telas de entrar e de cadastro e no perfil. O cadastro diz que criar a conta é concordar com eles.
- Aviso no campo de descrição: evitar dados sensíveis.
- `sitemap.xml`, e o `robots.txt` aponta para ele.
- CI: `npm audit` (dependências de produção do front, alta ou crítica) e `dotnet list package --vulnerable` derrubam o build (VW-29).
#### Segurança (revisões `security` e `qa` da spec 014)
- `delete_my_account()` só roda no papel próprio `velos_account_closer` e exige a sessão viva de quem chama; também apaga o `flow_state` do login com Google e o registro de tentativas.
- Exportação: no máximo 50 000 movimentações, uma montagem por vez, sem cópia em árvore; o download exige o cabeçalho do app (um link de outro site não o dispara).
- CSV: todo texto entre aspas, e fórmula neutralizada em qualquer início de célula, inclusive depois de vírgula.
- A sessão aberta só para conferir a senha é revogada quando o encerramento não acontece.
- Política: responsabilidades dos operadores (LGPD art. 9º, VI), endereço IP, e o prazo honesto do registro de tentativas.
- `fly.toml` removido; a [ADR 0020](adr/0020-host-fly-io-gru.md) foi marcada como substituída.
#### Corrigido
- **Excluir conta, categoria, meta ou movimentação:** fechar o diálogo com Esc ou "Cancelar" enquanto o pedido estava no ar apagava o item, mas a tela não saía dele. Agora o diálogo só fecha depois da resposta.

### 2026-12-11 — Correção da auditoria de segurança (spec 021)
#### Segurança
- **Banco** (migrations `0020` a `0023`, [ADR 0028](adr/0028-privilegios-minimos-e-regras-no-banco.md)):
  - a função do bloqueio de login só corre como o papel novo `velos_lockout`, e `anon` não executa nada; a API nem assume mais o `anon`;
  - os grants padrão do Supabase foram revogados, inclusive o EXECUTE global de funções novas;
  - limites de valor, data e texto no próprio banco (o tamanho do nome conta os espaços);
  - a hora de criação de um lançamento não muda depois (a cota diária não é contornada);
  - o tipo da conta não muda; parcela só em cartão;
  - o host do push é conferido também no banco, e um aparelho não toma a inscrição de outra pessoa;
  - cotas por pessoa: 50 contas, 200 categorias, 100 metas, 5 000 lançamentos e 1 000 aportes por dia.
- **Sair** revoga a sessão no Supabase mesmo com o token de acesso vencido, e nunca é recusado por limite: os cookies saem sempre.
- **Renovação da sessão:** pedidos simultâneos partilham uma só chamada.
- **Cookies** com prefixo `__Host-`/`__Secure-` ([ADR 0029](adr/0029-captcha-opcional-e-cookies-com-prefixo.md)). Quem já estava logado continua logado: o refresh token antigo ainda é lido até 2027-01-11; o token de acesso antigo, não.
- **CAPTCHA Turnstile opcional** no login, cadastro, reenvio e recuperação de senha. Fica desligado até o Pedro configurar a chave. CAPTCHA recusado não conta como tentativa do bloqueio.
- **Cabeçalhos:**
  - `Permissions-Policy`, `Cross-Origin-Opener-Policy` e `Cross-Origin-Resource-Policy`;
  - HSTS de 1 ano;
  - sem o cabeçalho `Server`;
  - os cabeçalhos valem também nas respostas de erro.
- **Limites:**
  - corpo de no máximo 64 KB;
  - importação para na linha 501, com no máximo 10 importações por minuto;
  - valores absurdos no extrato viram linha inválida.
- **Erros:** dado inválido responde 400, e limite atingido responde 409 com uma mensagem clara. Antes, os dois davam 503.
- **Lançamento sem duplicar:** o formulário manda uma `Idempotency-Key`, e tocar em "Salvar" de novo devolve o mesmo lançamento. A mesma chave com outro conteúdo responde 409.
- **Links do e-mail e do Google:** só uma troca certa consome o verificador; um link de outro site não interrompe o fluxo.
- **Ticket de troca de senha:** vale 5 minutos.
- **`/api/health/ready`:** consulta o banco no máximo a cada 10 s.
#### Adicionado
- `/.well-known/security.txt` e `robots.txt`.
- `scripts/test-db.ps1`: os testes de banco rodam num Postgres local com todas as migrations, nunca em produção ([ADR 0027](adr/0027-postgres-local-para-testes-de-banco.md)).

### 2026-12-11 — Três avisos por dia e indicadores do Banco Central (specs 019 e 020)
#### Adicionado
- **Pedido de notificações ao abrir o app instalado**: um cartão no topo com "Ativar notificações" (abre o pedido do sistema) e "Agora não" (não volta a perguntar neste aparelho). O iPhone só mostra o pedido depois de um toque, por isso é um cartão e não um pedido automático.
- **Três avisos**, todos no horário de Brasília e cada um com o seu interruptor: **Mercado** às 10:00 em dias úteis ("Bom dia! Dólar R$ 5,73 (10/12) · Selic 13,75% · IPCA 4,63% em 12 meses."), **Gastos do mês** às 15:00 ("Já viu como estão seus gastos de dezembro?") e o lembrete de anotar os gastos do dia, na hora escolhida.
- **Bloco "Indicadores" no Início**: Selic, CDI, IPCA 12 meses e dólar (PTAX), cada um com a data a que se refere e "Fonte: Banco Central do Brasil". Rota `GET /api/indicators`; [ADR 0026](adr/0026-indicadores-do-banco-central.md).
- Migration `0019_tres_avisos.sql`: os interruptores e as datas de envio dos dois avisos novos, e as funções do agendador para cada um.
#### Alterado
- A página **Lembretes** virou **Notificações** (`/notificacoes`) e saiu do menu e do cabeçalho: chega-se pelo link "Notificações" na tela de Contas.
- O interruptor já não deixa a bolinha sair do trilho em telas estreitas (visto no iPhone).
#### Segurança
- A pessoa só escreve os interruptores, nunca as datas de envio; as funções novas só correm como `velos_jobs`.
- O cliente do Banco Central só fala com `api.bcb.gov.br`, sem seguir redirecionamentos, com timeout de 5 s; nada da pessoa vai no pedido.

### 2026-12-11 — Lembrete diário por notificação (spec 018)
#### Adicionado
- **Página Lembretes** (`/lembretes`, sino no topo do celular e item no menu do desktop): ativar as notificações **neste aparelho**, ligar ou desligar o lembrete diário, escolher a hora (08:00 a 21:30, de meia em meia hora, padrão 21:00, horário de Brasília), **Enviar teste** e desativar. No iPhone fora da tela de início, explica como instalar o app.
- **Lembrete diário** enviado pelo servidor com o app fechado, de domingo a domingo: "Já anotou os gastos de hoje?" sem lançamentos, "Hoje você fez 3 lançamentos. Faltou algum?" com lançamentos, e no domingo um convite a rever a semana. Tocar abre "Nova transação" (ou "Transações", no domingo). **Nunca mostra valores.**
- Agendador dentro da API (a cada minuto), Web Push com cifra RFC 8291 e VAPID RFC 8292 implementados com o .NET, sem biblioteca nova; [ADR 0025](adr/0025-agendador-na-api-e-web-push-sem-biblioteca.md).
- Rotas `GET/PUT /api/reminders`, `PUT/DELETE /api/reminders/devices` e `POST /api/reminders/test` (5 a cada 15 minutos por pessoa).
- Migrations `0017_lembretes_push.sql` e `0018_lembretes_protecoes.sql`: papel `velos_jobs`, tabelas `push_subscriptions` e `reminder_settings` com RLS, e as funções do agendador.
#### Segurança
- O servidor só envia para os serviços de push da Apple, do Google, da Mozilla e da Microsoft, por `https`, sem seguir redirecionamentos (o endereço vem do navegador; sem a lista seria SSRF). A lista é conferida ao salvar e de novo antes de cada envio.
- Um lembrete por dia no máximo: o banco marca o dia como enviado e devolve quem deve receber numa só instrução. Nada sai entre 22:00 e 08:00.
- Migration `0018_lembretes_protecoes.sql`: a pessoa não escreve o dia já enviado (limpá-lo pela API do Supabase dava um push por minuto) e tem no máximo 10 aparelhos (o mais antigo sai).
- **Sair** cancela a inscrição do aparelho: depois de sair, ele não recebe mais os lembretes daquela conta.

### 2026-12-11 — Fatura do cartão e compras parceladas (spec 016)
#### Adicionado
- **Cartão com limite, fechamento e vencimento** (opcionais). Na lista de contas, o cartão mostra **Usado** (a dívida, com as parcelas futuras), **Disponível** ou **Passou do limite** (com ícone, não só cor) e o link **Ver fatura**.
- **Compras parceladas** de 2x a 24x, só em despesa no cartão. Prévia "2x de R$ 325,00, até fevereiro de 2027"; a sobra de centavos vai para a 1ª parcela. Na lista, "Parcela k/N". Editar ou excluir uma parcela age na compra inteira ("Excluir as N parcelas desta compra?").
- **Tela da fatura** (`/contas/:id/fatura?mes=yyyy-MM`): seletor de mês, total (compras − estornos), "Fecha em", "Vence em", disponível, compras e pagamentos. **Pagar fatura** abre a transferência já preenchida para o cartão.
- `GET /api/accounts/{id}/invoice?month=yyyy-MM`; sem mês, a fatura aberta. Cartão sem os dias responde `card_days_missing`.
- Migrations `0015_fatura_e_parcelas.sql` e `0016_parcelas_sem_nulos.sql`; [ADR 0024](adr/0024-parcelas-agrupadas-e-fatura-calculada.md).
#### Alterado
- O seletor de mês do Início e das Transações vai até 24 meses à frente (as parcelas futuras), com o selo **Previsto** nos meses que ainda não começaram. A fatura não entra como despesa do mês seguinte: o gasto conta no mês da compra, e pagar a fatura é transferência.
#### Corrigido
- Testes de integração voltaram a rodar: usuário dedicado `teste-integracao` recriado ([L48](LICOES.md)).

### 2026-11-07 — Confirmação de email no cadastro (spec 013)
#### Adicionado
- **Confirmação de email religada** (C1 da Revisão 1 da spec 001): cadastro não entra mais direto; o email chega em português, com a logo e o botão verde, e o link volta por `/auth/confirmar-cadastro`, que troca o código por sessão (PKCE) e leva a `/painel` já logado. Telas de "confira seu email", reenvio com resposta neutra e limite por IP nas rotas novas.
#### Corrigido
- **Link aberto em outro navegador deixou de mentir** (RN9): cadastrar no celular e abrir o email no computador levava a "Este link não é mais válido. Peça outro", num ciclo sem fim — a conta já estava confirmada. Agora, com código na volta e sem o verificador, a tela de entrar diz **"Seu email foi confirmado. É só entrar."** O link de fato inválido continua pedindo outro.
#### Alterado
- **A sonda E2E `probe` entra em vez de cadastrar** ([ADR 0022](adr/0022-testes-e2e-com-playwright.md), revisão de 2026-11-07): com a confirmação ligada, o cadastro não dá sessão. Usa `E2E_EMAIL`/`E2E_PASSWORD` de uma conta fixa e dedicada, confere que ela está vazia antes de começar e limpa sempre no fim. Acaba o usuário órfão que cada execução deixava em produção.
#### Segurança
- **Reenvio da confirmação ganhou política de limite própria**: 3 a cada 15 min por IP, como a da recuperação de senha, em vez dos 10/min do limite geral de auth. Cada chamada gasta cota de email — no valor antigo dava para encher a caixa de uma vítima e esgotar a cota de envio do projeto, derrubando cadastro e recuperação.
- **O limite de envios do Supabase deixou de subir no reenvio** (RN4): o `SMTP_MAX_FREQUENCY` é **por usuário**, então devolver o 429 revelava que o email tem cadastro.
- **A volta do link lê o `error`/`error_code` do GoTrue** em vez de inferir o desfecho pela ausência de `code`; o verificador só é consumido quando há código para trocar (antes, qualquer página de terceiros derrubava um cadastro em andamento com um `<img>`); e um cookie de verificador que chega e não desprotege passou a ser logado.
#### Pendente
- Rodar o `probe` contra a produção com a conta da sonda configurada (T6).
- 🔴 **Apagar as 7 contas `e2e-probe-*@example.com` da produção**: a senha delas está no histórico de um repositório público ([L49](LICOES.md)).
- Botão "reenviar" com contagem de 60 s, agora que o 429 do Supabase não sobe mais.
- `dotnet test api` não fecha nesta máquina: 24 testes de integração falham porque o `Tests:UserId` dos user-secrets aponta para um usuário apagado do banco ([L48](LICOES.md)) — ambiente, não código.

### 2026-11-03 — E2E com Playwright + correção do offline (ADR 0022)
#### Adicionado
- **Suíte E2E** em `web/e2e/` com Playwright ([ADR 0022](adr/0022-testes-e2e-com-playwright.md)), em dois projetos: **`readonly`** (manifest, `sw.js`, ícones, service worker sem cache e instalabilidade — roda em todo CI contra a produção) e **`probe`** (conta descartável: CA9 da spec 012, `aria-live` estrutural e o CA6 offline, com limpeza dos dados de sonda no fim; roda sob demanda).
- Scripts `test:e2e`, `test:e2e:readonly` e `test:e2e:probe`; job **`e2e`** no CI (só leitura, com artefato do relatório em falha).
#### Corrigido
- **CA6 da spec 009 (offline)**: sem internet, toda tela nova ficava presa em "Carregando…" para sempre — o TanStack Query no padrão `online` pausa qualquer query nova quando `navigator.onLine` é falso. `networkMode: "always"` em queries e mutações; agora a tela falha rápido e mostra o estado de erro com "Tentar de novo". Preso por teste de unidade.
#### Pendente
- ~~O E2E `probe` do CA6 fica verde **depois do deploy** dessa correção (a produção ainda serve o código antigo).~~ ✅ **Deploy feito em 2026-11-03**: `probe` 1/1 e `readonly` 4/4 verdes contra a produção, e o CA6 marcado como conferido na spec 009.
- Aparelhos reais (CA3–CA5) e **ouvir** o `aria-live` num leitor de tela continuam manuais.

### 2026-11-03 — Backup do banco (ADR 0021)
#### Adicionado
- Workflow **`backup.yml`**: todo dia às **03:00 UTC (00:00 em São Paulo)** e sob demanda, o banco é despejado com `pg_dump` pelo pooler de sessão, o arquivo é conferido e **cifrado com GPG (AES256)** antes de virar artefato do Actions.
- Cobre `public` (dados financeiros), `auth` (contas) e `supabase_migrations`; schemas gerenciados pela plataforma ficam de fora.
- **Issue automática** quando o backup falha — o aviso que faltava.
- [ADR 0021](adr/0021-backup-pg-dump-github-actions.md) com o procedimento de restauração: dados no mesmo projeto (`--data-only`) e projeto novo (com as ressalvas do `auth`).
#### Pendente
- O Pedro cria os segredos `SUPABASE_DB_PASSWORD` e `BACKUP_PASSPHRASE` no GitHub e dispara o workflow uma vez para provar o caminho de ponta a ponta.

### 2026-11-03 — CA9 da spec 012 conferido na tela
#### Adicionado
- **"Sem categoria" na simulação foi conferida no navegador** (375 px, temas claro e escuro): com 3 meses de despesa numa categoria apagada depois dos lançamentos, a tela mostrou o rótulo com o círculo "?" e simulou 20% de R$ 400,00 = +R$ 80,00/mês (+R$ 480,00 em 6 e +R$ 960,00 em 12 meses). Dados semeados e apagados em seguida; só as contas de teste ficam para apagar no painel do Supabase.

### 2026-11-03 — "E se você não tivesse gastado?" (spec 012)
#### Adicionado
- **Simulação de corte** em `/simular`: escolher uma categoria, cortar 10%, 20%, 30% ou um percentual livre, e ver quanto sobraria por mês, em 6 e em 12 meses. Primeira ideia a sair do [caderno](IDEIAS.md) (era a **I5**).
- **Botão "Transformar em meta"**, que abre `/metas/nova` já preenchida com nome, valor e prazo de 12 meses — e **não salva nada** até a pessoa confirmar ali. O `/metas/nova` passou a aceitar `?nome=` e `?valor=`; sem eles, nada muda.
- Entrada pelo bloco "Gastos por categoria" do Início, ligando o que o app já mostra ao que ele passa a sugerir.
- `GET /api/simulation/base`: a média mensal de despesa por categoria, somada no banco.

#### Decisões que valem relembrar
- **A base é a média dos 3 meses completos anteriores**, não o mês corrente — que está incompleto e puxaria a média para baixo todo dia 1º.
- **Sem dado, sem número.** Com zero meses completos a tela diz que ainda não dá para simular; com 1 ou 2, simula e avisa em quantos meses a média se apoia. Hoje o estado normal é o primeiro.
- **Projeção não é promessa**: os valores de 6 e 12 meses vêm sempre com o "se" visível.
- **Sem migration e sem dependência nova** (nem NuGet nem npm). A janela de meses depende de "hoje em São Paulo", e esse fuso já tem fonte única no `TransactionRules` — uma view teria de repetir `America/Sao_Paulo` no SQL.

#### Em aberto
- O `aria-live` do resultado está no código, mas não foi ouvido num leitor de tela.
- A janela de 3 meses é um palpite informado. Só se calibra com uso real.

### 2026-11-02 — 🚀 No ar em veloswallet.com.br
#### Adicionado
- **O Velos Wallet está publicado**: https://veloswallet.com.br, no Fly.io região `gru` (São Paulo), uma máquina, imagem de 55 MB, com volume para as chaves do Data Protection.
- Certificado **Let's Encrypt** emitido e ativo; `http://` redireciona para `https://` com 301.
- Registros **A** e **AAAA** na zona do Registro.br, apontando para o Fly, sem tocar nos três do Resend.
- No Supabase, *Site URL* passou ao domínio e as *Redirect URLs* de produção entraram — mantendo o `localhost:3000` para desenvolvimento.
- **A connection string de produção usa `SSL Mode=VerifyFull`**, com o certificado raiz do Supabase embarcado na imagem. O `Require` de antes cifrava mas não validava o servidor.
#### Corrigido
- **O PWA funciona.** Com HTTPS de verdade, o service worker fica `activated` e o manifest responde 200 — era o que faltava para a Etapa 8 sair do lugar.
- **A recuperação de senha aponta para o domínio**: o email traz `redirect_to=https://veloswallet.com.br/auth/confirm`.
#### Em aberto
- **Login com Google** continua restrito aos *test users*: sair do modo *Teste* depende das páginas de política e termos (item **L1**).
- Falta conferir no ar: entrar com a conta real, continuar logado depois de um redeploy, e o limite por IP enxergar o IP do cliente.

### 2026-11-02 — Host escolhido e deploy preparado (spec 011)
#### Adicionado
- **`Dockerfile`** de três estágios: build do front, build da API, imagem final enxuta. O `dist/` do Vite entra como `wwwroot`, para API e SPA viverem na mesma origem ([ADR 0013](adr/0013-api-aspnet-e-front-react-vite.md)). Roda como usuário sem privilégio.
- **`.dockerignore`** que, além de acelerar o build, é rede de segurança: o que não entra no contexto não pode acabar dentro da imagem.
- **`fly.toml`** para a região `gru` (São Paulo), com volume para as chaves do Data Protection e health check em `/api/health` — não em `/health`, que cai no fallback do SPA e devolveria 200 mesmo com a API quebrada.
- **`ProductionSetup.cs`**: chaves do Data Protection persistidas com nome de aplicação fixo, e `ForwardedHeaders` aceito **só** da rede privada do Fly. Sem configuração nenhum dos dois faz nada, então dev e testes seguem iguais.
#### Decidido
- **Fly.io `gru`** como host ([ADR 0020](adr/0020-host-fly-io-gru.md)), fechando o buraco que o ADR 0013 tinha deixado. O Azure faria o mesmo com muito mais cerimônia para um app de um processo e um usuário.
- Só o **domínio nu**: `www` fica de fora.
#### Em aberto
- **Nada está no ar ainda.** Falta conta no Fly.io e o `flyctl` instalado, que são do Pedro.
#### Corrigido
- **A imagem foi construída e provada** (196 MB): health, SPA, 404 da API, usuário sem privilégio, CSP com o hash certo, e as **chaves do Data Protection sobrevivendo a recriar o container** — que é o que garante não deslogar ninguém a cada publicação.
- **O health check do Fly teria falhado no primeiro deploy.** Com o `AllowedHosts` restrito ao domínio, o check chega pela rede interna com o Host do IP da máquina e leva **400** — a máquina nunca ficaria saudável. O `fly.toml` passou a mandar `Host = "veloswallet.com.br"` no check.

### 2026-11-02 — Emails com a cara do Velos (passo C3)
#### Alterado
- **O email de redefinição de senha passou a ser o nosso**, publicado no painel do Supabase: assunto `Redefinição de senha — Velos Wallet`, logo no topo, texto em português e botão em **verde profundo** (a marca, nunca o verde vivo). Até aqui saía o modelo padrão do Supabase, em inglês — o SMTP próprio é que destravou a edição.
- Conferido com um email de verdade no Gmail: assunto, logo, botão, o preheader ao lado do assunto e o link do PKCE, todos certos.
#### Em aberto
- **O `confirmation.html` não foi publicado, e não é esquecimento.** Ele aponta para `/auth/confirm?token_hash=…`: esse endpoint lê só `?code=` **e** é a rota da redefinição de senha, não da confirmação de cadastro. Não existe rota que confirme cadastro. O passo **C1** tem de construir o fluxo antes de o modelo fazer sentido.
- As abas *Invite user*, *Magic link*, *Change email* e *Reauthentication* ficam no padrão: o app não usa nenhum desses fluxos.

### 2026-11-02 — Rosca de gastos por categoria (spec 010)
#### Alterado
- **O Início passou a mostrar os gastos do mês numa rosca**, acima da lista. A página inicial pública já mostrava a mesma informação assim, e o app mostrava barras: quem vinha de lá não reconhecia a tela. Agora as duas usam **o mesmo componente**, `CategoryDonut`.
- A rosca mostra **no máximo 6 fatias** — as 5 maiores categorias e uma "Outras" com a soma do resto —, porque com 10 ou 15 fatias a cor deixa de significar. **A lista por baixo continua completa**, uma linha por categoria, e nenhuma linha se chama "Outras": a fatia agrupada existe só no gráfico.
- A rosca é decorativa (`aria-hidden`): nome, valor e porcentagem continuam a ser texto, e cada linha continua a levar às transações daquela categoria.
- Nenhuma dependência nova: `conic-gradient` em CSS, como manda o [ADR 0019](adr/0019-rosca-de-categorias-em-css.md), que revê o desenho do [0018](adr/0018-grafico-de-categorias-sem-biblioteca.md) e mantém a sua regra central. O `PanelPage` ficou em 4,14 KB gzip.

### 2026-11-02 — Domínio próprio e email de verdade (pré-deploy)
#### Adicionado
- **`veloswallet.com.br`** registrado no Registro.br (CPF, sem CNPJ), publicado, vencendo em 01/11/2027. O `velos.com.br` já tinha dono.
- Domínio adicionado ao **Resend** na região **São Paulo (`sa-east-1`)**, com **click tracking desligado** (ligado por padrão, reescreveria o link de uso único da recuperação de senha).
- Três registros na zona DNS: o TXT do DKIM e os CNAME `rsend` e `send`. O `MX` de *receiving* ficou de fora de propósito — o app só envia, e um MX na raiz impediria uma caixa de email de verdade no domínio depois.
- Chave de API do Resend com permissão **Sending access**, não Full access.
- **Domínio verificado no Resend** e **email de verdade a sair** do `veloswallet.com.br`. A zona já estava publicada desde o início — quem dizia o contrário era a nossa conferência, feita contra `a.auto.dns.br` quando a delegação real é `a.sec.dns.br` / `c.sec.dns.br`. Faltava só clicar em *Verify DNS records*: publicar o DNS não verifica sozinho, e até o clique o Resend recusa todo envio com `550 domain is not verified`.
- Com o SMTP próprio, o limite de email do Supabase subiu de `2/1h` para **30**.
#### Corrigido
- **T9 / CA7 da spec 001 validado**, aberto desde a Etapa 3 e nunca testado por limite de email. Os cinco passos passaram: email na caixa de entrada → link abre `/redefinir-senha` → `PUT /user` troca a senha → login com `grant_type: password` → o mesmo link devolve **403 `One-time token not found`**, e o app mostra *"Este link não é mais válido…"*. Com isso fica **validada a correção do `recovery.html`** de 2026-11-01 (o modelo montava `token_hash`; o `/auth/confirm` lê só `?code=`).
#### Em aberto
- **O email de auth sai com o template padrão do Supabase, em inglês.** Os modelos de `supabase/templates/` nunca foram publicados no painel (passo C3) — agora é possível, porque o Supabase exigia SMTP próprio. O `confirmation.html` ainda monta `token_hash` e precisa de revisão antes de ser publicado.
- **Um link de recuperação foi consumido 54 s após o envio**, do IP do Pedro, antes de alguém o abrir. Suspeita de scanner de links (antivírus ou varredura do Gmail na entrega); uma única ocorrência, o link seguinte sobreviveu. Não está estabelecido — vigiar.

### 2026-11-01 — Segurança do pré-deploy
#### Adicionado
- **CSP completa** (SEC-004), com o hash do script de tema calculado no arranque a partir do `index.html` servido. Escrevê-lo à mão quebraria em produção: o repositório guarda LF, o Windows traz CRLF, e os hashes diferem — e o navegador normaliza CRLF para LF ao parsear, então o hash é sempre o do texto com LF. 12 testes novos.
- **Dependabot** nos quatro manifestos (npm do `web`, NuGet da `api`, actions do CI e o Remotion do vídeo), agrupado por ecossistema.
#### Corrigido
- **O link de recuperação de senha estava quebrado.** O modelo montava `?token_hash=`, e o `/auth/confirm` lê só `?code=` do PKCE: todo link caía em `/recuperar-senha?erro=link`. Passou a usar `{{ .ConfirmationURL }}`. O README da pasta afirmava que isso quebraria a recuperação — a afirmação descrevia o fluxo implícito e tinha caducado.
- **SEC-002 estava escrito de um jeito que derrubaria o login.** Revogar `execute` de `anon` em `reserve_login_attempt` quebra o fluxo: o `LoginLockoutStore` chama a função como `anon`, antes de o usuário se autenticar. O que protege é a Data API desligada.

### 2026-11-01 — Etapa 7: metas (spec 006)
#### Adicionado
- Telas das metas: `/metas` (lista em andamento e atingidas, na ordem da RN8), `/metas/nova`, `/metas/:id` (progresso, ritmo e aportes) e `/metas/:id/editar`, todas em `lazy()`.
- Aportes: registrar, corrigir e excluir num diálogo, com hoje como data padrão. O aporte **não** altera nenhum saldo nem o resumo do mês (RN3), por isso as mutações invalidam só `["goals"]`.
- `GoalProgress`: barra do domínio **atingir** do DESIGN.md (`muted` em zero, `primary` em andamento, `income` ao atingir — a cor nunca vem da porcentagem), com `X de Y` e o texto de estado em texto; a barra é `aria-hidden`.
- Ritmo mensal da RN6 ("Guarde R$ X por mês até <mês/ano>") e "Prazo encerrado em <data>" quando o prazo passou.
- Bloco "Metas" no Início: até 3 metas em andamento, convite quando não há nenhuma e "Todas as suas metas foram atingidas" quando só restam atingidas. Usa a mesma query da lista, então aportar atualiza os dois.
- Excluir meta diz quantos aportes somem e quanto somam (RN7).
- `components/ui/dialog.tsx` sobre o `@base-ui/react` já instalado (sem dependência nova): o `alert-dialog` é para confirmação, e um formulário dentro dele daria `role="alertdialog"`.
- P1 da spec: **Metas entra no lugar de Categorias** na barra do celular; Contas ganha o atalho "Gerenciar categorias" e o desktop mantém os cinco itens no menu lateral.
#### Corrigido
- Revisão `qa`: a barra mostrava 100% com a meta ainda em andamento (R$ 7.990 de R$ 8.000 arredondava para 100) e 0% com um primeiro aporte pequeno — os extremos passam a vir do estado, não do arredondamento; "Prazo encerrado" deixou de usar `text-expense`, que é cor de dinheiro; alvo de 44 px no "Ver todas"; Esc e o clique no fundo não fecham mais o diálogo com o aporte sendo salvo; `max-h` no diálogo para 375×667 com o teclado aberto.
- 404 numa mutação (meta excluída em outra aba) recarrega a lista, em vez de deixar o cache antigo atrás do diálogo.
#### Segurança
- Revisão `security`: aprovada, sem achados críticos ou altos. O front só fala com a API, ids com `encodeURIComponent`, 404 igual para meta inexistente, de outra pessoa ou id inválido (CA-seg).

### 2026-11-01 — Contraste do botão de confirmar exclusão
#### Corrigido
- A variante `destructive` usava fundo tingido com o texto na mesma cor: 3,53:1 sobre o cartão do diálogo, abaixo dos 4,5:1 da regra. Passa a ser cor sólida com `--destructive-foreground` novo (5,69:1 no escuro, 4,95:1 no claro; 6,40 e 5,57 no hover). Vale para excluir conta, categoria, transação, meta e aporte.

### 2026-10-18 — Etapa 6: dashboard (spec 005)
#### Adicionado
- `GET /api/dashboard?month=yyyy-MM`: saldo total sem o cartão, dívida do cartão, receitas × despesas do mês e gastos por categoria, tudo somado no banco (ADR 0006).
- Migration `0012`: view `category_spending` (`security_invoker = on`), despesas por categoria e mês, com "Sem categoria" para a categoria excluída.
- Início vira o dashboard: cards de saldo e dívida, seletor de mês (`?mes=`), resultado do mês e barras de gastos por categoria em HTML/CSS, sem biblioteca de gráfico ([ADR 0018](adr/0018-grafico-de-categorias-sem-biblioteca.md)). Cada categoria leva à lista de transações já filtrada. Primeiros passos para quem ainda não tem conta.
- `MonthKey` compartilhado entre transações e dashboard (2000 a 2100, mês atual de São Paulo como padrão).
#### Corrigido
- Revisão `qa` (T4): o seletor de mês continua na tela quando um mês falha ao carregar; o título não mostra "Olá, " sem nome; categoria abaixo de 0,5% aparece como "<1%".
- Testes de integração rodam em sequência: todas as classes usam o mesmo usuário de teste, e em paralelo uma estragava o "antes/depois" da outra.
#### Segurança
- Revisão `security`: aprovada, sem achados críticos, altos ou médios. O `join` com `categories` também filtra por `user_id` (defesa além da RLS).

### 2026-10-17 — Etapa 5: transações (spec 004)
#### Adicionado
- API de transações (`/api/transactions`): criar, editar, excluir e listar o mês com totais da `monthly_summary`; conta, conta de destino e categoria conferidas como da própria pessoa (id alheio = 404).
- Regras no `Domain` com o "hoje" de São Paulo: valor > 0 até R$ 999.999.999,99, data entre 01/01/2000 e hoje, descrição até 100 caracteres (check no banco pela `0011`), tipo trocado só entre despesa e receita na edição.
- Telas: lista do mês com totais, filtro por categoria (`?categoria=`) e agrupamento por dia; formulário com lançamento em 3 toques, última conta e categoria usadas já sugeridas, edição e exclusão com confirmação curta.
- "Transações" na navegação e botão "Nova transação" na barra, no menu e no Início.
- Lista do mês limitada no servidor (`MaxMonthItems`) e categoria do filtro validada como UUID no front.

### 2026-10-17 — Etapa 4: contas e categorias (spec 002)
#### Adicionado
- API de contas e categorias (`/api/accounts`, `/api/categories`), com handlers na `Application` (FluentValidation), stores com RLS e filtro por `user_id`, e o impacto da exclusão (`deletion-impact`). Saldo atual somado no SQL (`account_balances`).
- Migrations `0009` e `0010`: cheque especial na conta corrente, limites de nome no banco, nome de categoria único por tipo sem diferenciar maiúsculas e `on delete set null (category_id)` nas transações.
- Navegação do app logado: barra inferior no celular e menu lateral de 240 px no desktop, item atual marcado além da cor, "Pular para o conteúdo"; Início com atalhos para Contas e Categorias.
- Telas de contas: lista com contas e cartões em seções ("Fatura atual"), formulário com o texto do valor por tipo e a opção de cheque especial, tipo travado na edição, exclusão com o detalhe da RN6 (receitas, despesas, transferências, contas afetadas) e o botão só ativo depois de "Entendi".
- Telas de categorias: abas Despesas e Receitas (aba no endereço), 12 cores e 30 ícones com pré-visualização, exclusão avisando quantas movimentações passam a "Sem categoria".
- Componentes reutilizáveis: `MoneyInput` (centavos, dígitos pela direita, teto de R$ 999.999.999,99), `CategoryBadge`, `LoadError`, `FormPageShell`; base shadcn `alert-dialog`, `checkbox`, `radio-group` e `skeleton`.
- Paleta das categorias com um tom por tema e o ícone ≥ 3:1 (contraste medido em `globals.css`); o banco guarda o hex canônico.
- "Conta/Categoria não encontrada" para id inexistente, de outra pessoa ou inválido (o mesmo 404).
- [ADR 0017](adr/0017-excluir-conta-apaga-movimentacoes.md): excluir conta apaga as movimentações.
#### Corrigido
- Botões de 32–40 px passam a ter alvo de toque de 44 px (pendência T8) e o vermelho de despesa no card escuro passa de 3,71:1 para 4,68:1 (pendência T10).
- Apagar categoria com transações falhava pela FK composta (pendência T11).
#### Segurança
- Auditoria completa (T15): nenhum achado crítico ou alto. Corrigido o SEC-001: um cookie de refresh inventado fazia a API chamar o Supabase a cada request; agora o refresh recusado encerra a sessão e as tentativas têm limite de 30 por minuto por IP.

### 2026-10-15 — Etapa 3 concluída: autenticação (spec 001)
#### Adicionado
- API ASP.NET Core (.NET 10, Clean Architecture) e front React + Vite em `web/`, na mesma origem ([ADR 0013](adr/0013-api-aspnet-e-front-react-vite.md)); o Next.js saiu.
- Cadastro, entrar e sair com sessão em cookies `httpOnly` (`velos_at`/`velos_rt`), renovação automática do token, CSRF por header `X-Velos-Csrf`.
- Banco acessado só pela API, com o role `velos_api` (sem `bypassrls`) e a RLS valendo em toda query (`0007`).
- Bloqueio de tentativas: 5 senhas erradas → 10 min, aviso da 3ª em diante, tela de bloqueio com relógio; vale para email sem conta ([ADR 0014](adr/0014-bloqueio-de-tentativas-de-login.md); `0005`, `0008`).
- Login com Google e recuperação de senha, os dois com PKCE feito pela API; telas `/recuperar-senha`, `/redefinir-senha` e `/auth/erro`.
- Modelos de email de recuperação e confirmação com a identidade Velos (`supabase/templates/`, publicação adiada com o C3) e `npm run preview:emails`.
- Limite de requisições por IP nas rotas de autenticação e cabeçalhos de segurança (`X-Frame-Options`, `frame-ancestors`, `nosniff`, `Referrer-Policy`, HSTS em produção).
- ADRs [0014](adr/0014-bloqueio-de-tentativas-de-login.md) (bloqueio) e [0015](adr/0015-rotas-privadas-por-padrao.md) (rotas privadas por padrão).
- 120 testes xUnit (Domain, Application e integração com o banco).
#### Corrigido
- Proxy do Vite trocava o `Host`, e os endereços de volta do Google e do email saíam fora da lista do Supabase.
- Endereços de volta passam a vir de `App:PublicOrigin`, nunca do `Host` da request (Host forjado chegava ao link).
- Redirect `/..//site.com` virava `//site.com` depois de normalizado; agora a saída também é conferida.
- Tentativas de login em paralelo passavam do limite de 5 (agora a tentativa é reservada no banco antes de chamar o Supabase).
- Tempo de bloqueio aparecia como "11 minutos" com o relógio da API atrás do banco.
- "Sair" passa a apagar também os cookies dos fluxos de recuperação e Google.
- Mensagens próprias para link de recuperação vencido, troca de senha sem o link e falha do Google (antes: "tente de novo").
- Erros de campo e a confirmação do "Esqueci minha senha" anunciados ao leitor de tela.
#### Configuração (painel)
- Supabase: *Confirm email* desligada (estava ligada contra a Revisão 1 da spec), Google ligado (C4/C5), Data API (`/rest/v1`) desligada.
#### Pendente
- CA7 (recuperação de ponta a ponta com o email chegando) e CA16 (aparência do email nos clientes) — ver [ROADMAP](ROADMAP.md).

### 2026-10-15 — Limpeza do repositório
#### Alterado
- Logos originais da raiz movidos para `media/brand/`; projeto do vídeo de lançamento versionado em `media/video-lancamento/` (só a fonte; MP4 e capturas ficam fora do Git).
- Material de divulgação (Instagram, LinkedIn) reunido em `media/` e ignorado pelo Git.
#### Removido
- `supabase/migrations/.gitkeep` (gerava aviso em todo comando da CLI).

### 2026-10-12 — Cores revisadas pelo Pedro (spec 003)
#### Alterado
- Verde escuro passa a ser o tema padrão de quem ainda não escolheu ([ADR 0016](adr/0016-verde-escuro-como-tema-padrao.md)); a barra do navegador acompanha o tema aplicado.
- Tela do iPhone da vitrine sempre no tema oposto ao da página, para o aparelho nunca se misturar com o fundo.
- Tema claro menos branco: fundo `#ECF1EA` (antes `#F4F7F2`) e cartões `#F5F8F3` (antes `#FFFFFF`). Para manter tudo ≥ 4,5:1, escureceram muted `#576E66`, despesa `#C1393E`, receita e foco `#197A50` e borda de campo `#738880` (3,30:1).
- Painel das telas de entrada: promessas logo abaixo da frase e, a partir de 1280 px, três cartões do app (salário, mercado, meta) flutuando na moldura do iPhone.

### 2026-10-12 — Página inicial (spec 003)
#### Adicionado
- Página pública em `/`: composição "Tudo converge" (quatro contas ligadas por fios ao iPhone desenhado em CSS), abas acessíveis Contas · Mês · Gastos · Metas, número que rola como contador, seções com o iPhone fixo no desktop, faixa "Privado por padrão" em tema invertido, fechamento "Sem loja de apps.", barra fixa "Criar conta" no celular, rodapé com @veloswallet.
- Vitrine do app reutilizável em `web/src/features/showcase/` (tamanhos hero, compact, peek e mini), com dados de exemplo rotulados.
- `DESIGN.md` e `.impeccable/design.json`: o sistema visual documentado a partir do código.
#### Alterado
- Painel das telas de entrada: o bloco de contas virou o iPhone compacto com abas.
- `/` para visitante mostra a página; logado vai ao painel (`GuestOnly`); `RootRedirect` removido.
- Entrar, cadastro, painel e 404 carregam sob demanda (`lazy()`).
- `ThemeToggle` ganhou a variante só com ícone.
#### Corrigido
- Linha destacada no iPhone não troca mais o fundo (o vermelho da dívida sobre card escuro dava 3,71:1).

### 2026-10-12 — Documentação SDD
#### Adicionado
- Pasta `docs/` no padrão Spec-Driven Development: `VISAO`, `ARQUITETURA`, `ROADMAP`, `LICOES`, `CHANGELOG`, 12 ADRs e templates de spec/plan/tasks.
#### Alterado
- `CLAUDE.md` enxugado: as regras ficam, os detalhes passam para `docs/`, com indicação de qual arquivo ler em cada situação.
- Etapas renumeradas para 8, alinhadas com os comentários do código.

### 2026-10-12 — Etapa 2 concluída: banco em produção (PR #1)
#### Adicionado
- `supabase` CLI como devDependency (`407d349`).
- `database.types.ts` gerado do schema real: 6 tabelas, 3 views, 2 enums (`bf0e188`).
#### Alterado
- Projeto Supabase recriado em **sa-east-1 (São Paulo)**; o anterior, em us-west-2, foi descartado ainda vazio (`bf0e188`).
- Migrations `0001`–`0004` aplicadas via `supabase db push`, com histórico registrado.
- `types:db` usa `--linked` em vez de `$SUPABASE_PROJECT_ID`, que não funcionava no Windows (`407d349`).
- `CLAUDE.md`: projeto/região, comando `db push`, regra de nunca colar migrations no SQL Editor (`8d4a4a6`).
#### Corrigido
- Histórico local integrado ao "Initial commit" criado pelo GitHub, sem `push --force` (`de4bda8`).
#### Segurança
- RLS verificada na prática: sem sessão, `categories`, `transactions` e `account_balances` devolvem `[]`.

### 2026-10-11 — Etapa 2: migrations escritas (`0f7455b`)
#### Adicionado
- `0001_init.sql`: tabelas `profiles`, `accounts`, `categories`, `transactions`, `goals`, `goal_contributions`; enums `account_type` e `transaction_type`; índices.
- FK composta `(category_id, type)` impede despesa em categoria de receita; FKs `(account_id, user_id)` impedem usar conta alheia; CHECK de forma da transferência.
- `0002_rls.sql`: RLS nas 6 tabelas, 23 policies por comando com `(select auth.uid())`.
- `0003_triggers_seed.sql`: `set_updated_at` e `handle_new_user` (profile + 10 categorias padrão).
- `0004_views.sql`: `account_balances`, `monthly_summary`, `goal_progress`, todas com `security_invoker = on`.

### 2026-10-11 — Etapa 1: setup do projeto (`e6174fa`)
#### Adicionado
- Next.js 15.5.27 + React 19.1 + TypeScript strict, App Router com Turbopack.
- Tailwind v4 (CSS-first) e shadcn/ui sobre `@base-ui/react`.
- Clients Supabase via `@supabase/ssr` (browser, server, middleware de sessão).
- Identidade visual nos tokens: `#0A2E24` marca, `#2ED38C` dinheiro, `#F4F7F2` fundo; `--income`/`--expense` com contraste WCAG verificado nos dois temas.
- `formatCurrency`, `formatSignedCurrency`, `parseCurrencyInput`, `toCents` (centavos, sem float).
- Helpers de data com `parseISO`, evitando o desvio de fuso em UTC-3.
- Tema claro/escuro por script inline + `ThemeToggle`, sem dependência extra.
- Scripts `typecheck`, `lint` e `types:db`.

### 2026-10-11 — Início
- Repositório inicializado (`664ec49`).
- `CLAUDE.md` com stack, regras e modelo de dados (`e951555`).
