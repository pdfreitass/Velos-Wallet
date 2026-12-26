# Roadmap

> Leia no **início de cada sessão** para saber onde paramos.
> Atualize **ao terminar cada feature** (junto com [CHANGELOG.md](CHANGELOG.md) e [LICOES.md](LICOES.md)).

**🚀 O Velos Wallet está NO AR em https://veloswallet.com.br desde 2026-11-02** (Fly.io `gru`, [spec 011](specs/011-deploy/spec.md), [ADR 0020](adr/0020-host-fly-io-gru.md)). O MVP tem 7 de 8 etapas fechadas; a **Etapa 8 (PWA) ficou destravada**, porque o service worker já registra com HTTPS de verdade. Conferido no ar: ✅ **conta real entrando normalmente** e ✅ **o redeploy de 2026-11-03 não deslogou ninguém** (as chaves do Data Protection no volume `velos_keys` sobreviveram à atualização da máquina). Falta só conferir o **limite por IP** — atualizado em 2026-11-03.

> **Numeração:** são 8 etapas, a mesma que os comentários do código já usam ("Etapa 2" = banco, "Etapa 3" = autenticação, "Etapa 6" = dashboard). A identidade visual faz parte da Etapa 1. O checklist antigo do `CLAUDE.md` tinha 9 itens porque contava a identidade visual à parte.

## ✅ Pronto

### Etapa 1 — Setup do projeto
> Feita em Next.js; a stack foi trocada na Etapa 3 ([ADR 0013](adr/0013-api-aspnet-e-front-react-vite.md)). Tokens, tema, componentes e helpers migraram para `web/`.

- Next.js 15.5.27 + React 19.1 + TypeScript strict, App Router com Turbopack
- Tailwind v4 + shadcn/ui sobre `@base-ui/react` (`button`, `card`)
- Clients Supabase via `@supabase/ssr` (browser, server, middleware)
- Identidade visual nos tokens, tema claro/escuro sem flash, contraste WCAG verificado
- Helpers de dinheiro (`currency.ts`) e de data (`date.ts`)
- Scripts `typecheck`, `lint`, `types:db`
- Página temporária de validação em `src/app/page.tsx`

### Etapa 2 — Modelo de dados
- Migrations `0001`–`0004` aplicadas em **sa-east-1** via `supabase db push`
- 6 tabelas, 2 enums, 3 views (`security_invoker`), 23 policies de RLS
- Trigger `handle_new_user` (profile + 10 categorias padrão) e `set_updated_at`
- `database.types.ts` gerado do banco real
- RLS verificada: sem sessão, a chave publicável recebe `[]`

### Etapa 3 — Autenticação ([spec 001](specs/001-autenticacao/tasks.md))
> Começou em Next.js; em 2026-10-12 a stack mudou para **API ASP.NET + React/Vite** ([ADR 0013](adr/0013-api-aspnet-e-front-react-vite.md)).

- Cadastro, entrar e sair reais; sessão em cookies `httpOnly` (o navegador nunca vê token); renovação automática do token
- **Login com Google** (PKCE feito pela API) e **recuperação de senha** (PKCE, link de uso único, ticket de 15 min para trocar a senha)
- **Bloqueio de tentativas**: 5 erros → 10 min, aviso da 3ª em diante, igual para email sem conta, tentativa reservada no banco ([ADR 0014](adr/0014-bloqueio-de-tentativas-de-login.md))
- Toda rota privada por padrão ([ADR 0015](adr/0015-rotas-privadas-por-padrao.md)), CSRF por header, limite por IP nas rotas de auth, cabeçalhos de segurança, redirect só para dentro do app
- Revisões `security` e `qa` aprovadas com ressalvas; as ressalvas da etapa foram corrigidas, as de deploy estão na lista abaixo
- 120 testes (Domain, Application, integração com o banco)
- ~~**Pendência conhecida:** CA7 (recuperação de ponta a ponta)~~ ✅ **validado em 2026-11-02** (pendência T9), assim que o Resend passou a enviar: email na caixa de entrada → link abre `/redefinir-senha` → senha trocada → login com a senha nova → o mesmo link devolve 403

### Página inicial ([spec 003](specs/003-pagina-inicial/tasks.md))
- Página pública em `/` (composição "Tudo converge"): as contas ligadas por fios ao iPhone desenhado em código, 4 telas trocáveis, seções com o iPhone fixo no desktop, faixa "Privado por padrão", fechamento "Sem loja de apps."
- Mesmo iPhone, compacto, no painel das telas de entrada; logado em `/` vai ao painel
- Telas do app em `lazy()`: pacote inicial 99 KB gzip; Lighthouse no celular 93–96 / acessibilidade 100
- `DESIGN.md` do sistema visual (Impeccable)

### Rosca de gastos por categoria ([spec 010](specs/010-rosca-de-categorias/spec.md))
*2026-11-02 — revisão da Etapa 6*

- O Início mostra os gastos do mês numa **rosca** acima da lista, com o **mesmo componente** da vitrine da página inicial: as duas deixaram de divergir.
- No máximo **6 fatias** (as 5 maiores e "Outras"); a lista por baixo continua completa e clicável, e nenhuma linha se chama "Outras".
- Sem dependência nova — `conic-gradient` em CSS ([ADR 0019](adr/0019-rosca-de-categorias-em-css.md), que revê o desenho do [0018](adr/0018-grafico-de-categorias-sem-biblioteca.md) e mantém a regra de não instalar biblioteca de gráfico).
- **CA1–CA8, CA-a11y e CA-build conferidos**, incluindo o caminho do agrupamento, com despesas de sonda criadas e apagadas em novembro.

### Simulação de corte ([spec 012](specs/012-simulacao-de-corte/spec.md))
*2026-11-03 — primeira ideia a sair do [caderno](IDEIAS.md) (era a I5)*

- `/simular`: escolher a categoria, cortar 10/20/30% ou livre, e ver quanto sobraria **por mês, em 6 e em 12 meses**. O resultado muda em memória, sem ir à rede.
- **"Transformar em meta"** abre `/metas/nova` preenchida — e não salva nada até a pessoa confirmar.
- A base é a **média dos 3 meses completos anteriores** (o mês corrente fica fora). Sem mês completo, a tela diz que ainda não dá para simular, em vez de mostrar número fraco; com 1 ou 2, avisa em quantos meses a média se apoia.
- **Sem migration e sem dependência nova.** A média é somada no banco; a janela vem do `TransactionRules`, que continua a ser a única fonte do fuso de São Paulo.
- **Conferido no navegador** em 375 px, nos dois temas, com três meses semeados numa conta de teste depois apagada. **CA9 ("Sem categoria") também conferido no navegador** em 2026-11-03, com despesa sem categoria de verdade (categoria apagada depois dos lançamentos) — e agora **coberto para sempre pelo E2E `probe`** ([ADR 0022](adr/0022-testes-e2e-com-playwright.md)), junto com a parte estrutural do `aria-live`. Falta só **ouvir** o anúncio num leitor de tela de verdade.

### Confirmação de email no cadastro ([spec 013](specs/013-confirmacao-de-email/spec.md))
*2026-11-07 — o C1, aberto desde a Etapa 3*

- Cadastro não entra mais direto: o email de confirmação chega em português, com a logo e o botão verde, e o link volta por `/auth/confirmar-cadastro`, que troca o código por sessão (PKCE) e leva a `/painel` **já logado**. Reenvio com resposta neutra e limite por IP nas rotas novas.
- **Provado ponta a ponta contra a produção**, com um alias do Gmail (o Resend recusa `@mailinator.com` — todas as sondas anteriores voltaram `Bounced`).
- **RN9, a correção que faltava:** link aberto em outro navegador não é link inválido. A conta já está confirmada, e a tela de entrar passou a dizer "Seu email foi confirmado. É só entrar." em vez de mandar pedir outro link para sempre ([ADR 0023](adr/0023-confirmacao-de-email-tres-desfechos.md), [L46](LICOES.md)).
- A sonda E2E `probe` deixou de cadastrar conta descartável e passou a entrar numa conta fixa (revisão do [ADR 0022](adr/0022-testes-e2e-com-playwright.md)) — acabam os usuários órfãos em produção.
- Revisão `security` aprovou o **CA-seg** e rendeu quatro correções: política de limite própria para o reenvio (3/15 min, como a do reset), o 429 do Supabase deixando de subir (é **por usuário**, então revelava cadastro), a leitura do `error` do GoTrue no lugar de uma inferência, e o verificador só sendo consumido quando há código.
- **Falta:** rodar o `probe` com `E2E_EMAIL`/`E2E_PASSWORD` configurados, e **apagar as 7 contas `e2e-probe-*` da produção** — a senha delas está no histórico de um repositório público ([L49](LICOES.md)).

### Fatura do cartão e compras parceladas ([spec 016](specs/016-fatura-e-parcelas/spec.md), [ADR 0024](adr/0024-parcelas-agrupadas-e-fatura-calculada.md)) — 2026-12-11
- Cartão com limite, dia de fechamento e dia de vencimento; a lista de contas mostra **Usado**, **Disponível** (ou "Passou do limite") e o link **Ver fatura**
- Despesa no cartão em **2x a 24x**: cada parcela é uma transação no seu mês; editar ou excluir age na compra inteira
- Tela **/contas/:id/fatura** com seletor de mês, total, "Fecha em", "Vence em", compras, pagamentos e **Pagar fatura** (transferência já preenchida)
- Migrations `0015` e `0016` aplicadas; fatura calculada pelas datas, somada no SQL

### Lembrete diário por notificação ([spec 018](specs/018-lembretes-push/spec.md), [ADR 0025](adr/0025-agendador-na-api-e-web-push-sem-biblioteca.md)) — 2026-12-11
- Página **/lembretes** (hoje **/notificacoes**, spec 020): ativar neste aparelho, ligar/desligar, hora, **Enviar teste**
- Agendador na API a cada minuto; um lembrete por dia, nunca entre 22:00 e 08:00; texto sem valores
- Web Push sem biblioteca (RFC 8291 + VAPID), só para serviços de push conhecidos
- Migrations `0017` e `0018` aplicadas; chave VAPID só no `.env` da VPS

### Três avisos por dia e indicadores ([spec 019](specs/019-indicadores-financeiros/spec.md), [spec 020](specs/020-tres-avisos/spec.md), [ADR 0026](adr/0026-indicadores-do-banco-central.md)) — 2026-12-11
- Cartão de ativação ao abrir o app instalado; página **/notificacoes** só pelo link em Contas (sem sino nem item no menu)
- Avisos às 10:00 (mercado, dias úteis), 15:00 (gastos do mês) e na hora escolhida (anotar o dia), cada um com interruptor
- Bloco **Indicadores** no Início: Selic, CDI, IPCA 12 meses e dólar, do SGS do Banco Central, com memória de 1 h na API
- Migration `0019` aplicada

### LGPD: privacidade, termos e a própria conta ([spec 014](specs/014-lgpd-privacidade-e-termos/spec.md), [ADR 0030](adr/0030-excluir-conta-de-usuario.md)) — 2026-12-11
- `/privacidade` e `/termos`, públicas, com ou sem sessão, conferidas frase a frase contra o código (CA7 no plan.md).
- `/perfil`: corrigir o nome, baixar tudo (JSON) ou as movimentações (CSV para o Excel) e encerrar a conta com a senha.
- Encerrar apaga na hora pela função `delete_my_account()` (migration 0024), que só alcança quem chama.
- Do Pedro: a caixa `privacidade@` (o domínio ainda não tem MX), a prova da conta só-Google (T4-bis) e o *Branding* do Google (CA8).

### Backup do banco ([ADR 0021](adr/0021-backup-pg-dump-github-actions.md))
*2026-11-03 — fechando o único risco sem volta*

- Workflow **diário** (03:00 UTC, 00:00 em São Paulo) + `workflow_dispatch` que despeja o banco com `pg_dump` pelo **pooler de sessão**, confere o arquivo, **cifra com GPG (AES256)** e sobe o `.gpg` como artefato do Actions.
- Cobre `public` (dados financeiros) + `auth` (contas) + `supabase_migrations`; schemas gerenciados pela plataforma ficam de fora.
- **Falha abre issue automaticamente** — é o aviso que faltava.
- Restauração documentada no ADR: dados no mesmo projeto (`--data-only`) e projeto novo (com ressalvas do `auth`).
- **Funcionando:** os segredos existem e o workflow diário gera o arquivo cifrado (conferido em 2026-12-12). Falta provar uma restauração e passar para o repositório privado `velos-backups`.

## 🟡 Em andamento

**Ideias em sequência** (pedido do Pedro em 2026-12-12: "realize todas as ideias que conseguir, da mais fácil à mais complicada"):
1. [spec 026](specs/026-fechamento-antes-do-vencimento/spec.md), fechamento N dias antes do vencimento (P): **no ar** (PR #67, migration `0029`);
2. [spec 027](specs/027-radar-de-assinaturas/spec.md), radar de assinaturas (I6, M): **no ar** (PR #67);
3. spec 028, Velos Score (I4, M/G): em rascunho, **adiada para fevereiro de 2027** (decisão do Pedro, 2026-12-12): a nota pede três meses fechados para ser conferida.
4. [spec 029](specs/029-limite-por-categoria/spec.md), limite de gasto por categoria (X1, M): aprovada em 2026-12-23. Parte (a), limites na tela, **no ar** desde 2026-12-23 (PR #78, migration `0030`; 1166 testes na API, 156 no front, 38 no layout; revisões `qa` e `security`). Parte (b), os avisos no celular, **no ar** desde 2026-12-26 (PR #81, migrations `0031` e `0032`; 1192 testes na API, 160 no front, 39 no layout).
5. [spec 030](specs/030-contas-fixas/spec.md), contas fixas (X6, G): aprovada em 2026-12-26. Parte (a), cadastro e tela, **construída e testada, falta publicar** (migration `0033`; 1298 testes na API, 191 no front, 49 no layout; revisões `qa` e `security`). Falta a parte (b), o lembrete. Depois dela, a previsão do fim do mês.

Ficam de fora (dependem do Pedro ou de terceiros): I2 (CNPJ e gateway), I3 (licença e API de notícias), I7 (chave e custo de IA), o backup no repositório privado, excluir ou arquivar conta (decisão), e o pagamento antecipado (escolha do modelo de dívida).

**Categoria na importação** ([spec 015](specs/015-importacao-de-extrato/spec.md), RN6 e RN9), 2026-12-13:
- feitos: a mesma loja reconhecida com outra data ou parcela, loja nunca vista sem categoria, e a escolha que vale para o arquivo todo; 1123 testes na API, 147 no front, 34 no layout, revisões `qa` e `security`; sem migration. **No ar** desde 2026-12-23 (PR #77);
- limites: a mesma loja paga de outro jeito ("COMPRA DEBITO X" e "COMPRA CREDITO X") conta como outro nome; o histórico lembra as 2.000 descrições diferentes mais recentes;
- falta: CA8 a CA11 no navegador.

**Radar de assinaturas** ([spec 027](specs/027-radar-de-assinaturas/spec.md)), 2026-12-12:
- feitos: a regra no domínio, a consulta, a API, a tela "Assinaturas" e o link no Início, a política v6, os testes (1067 na API com o banco local, 144 no front, 32 no layout) e as revisões `qa` e `security`; **no ar** desde 2026-12-12 (PR #67, sem migration);
- extrato importado (RN8, 2026-12-12): data, hora e código na descrição não separam mais a mesma cobrança, e a conclusão da importação leva à tela. **No ar** (PR #70);
- falta: CA1 a CA9 no navegador.

**Fechamento N dias antes do vencimento** ([spec 026](specs/026-fechamento-antes-do-vencimento/spec.md)), 2026-12-12:
- feitos: o calendário novo no domínio, a migration `0029`, a API, o seletor no formulário do cartão, os testes (1039+ na API com o banco local, 137+ no front) e as revisões `qa` e `security`; **no ar** desde 2026-12-12 (PR #67, migration `0029`);
- falta: CA1 a CA4 e CA-a11y no navegador.

**Fatura paga** ([spec 025](specs/025-fatura-paga/spec.md), ideia I9), 2026-12-12:
- feitos: a regra no domínio, os pagamentos na fatura que pagaram, a escolha da fatura igual à do Início, a situação na tela e o botão só na última fechada; os testes (1012 na API com o banco local, 125 no front) e as revisões `qa` e `security`; **no ar** desde 2026-12-12 (PR #66, sem migration);
- falta: CA1 a CA5 no navegador, com o Pedro.
- a limitação do fechamento da Cresol (11 dias antes do vencimento) virou a spec 026.
- correção da RN9 (2026-12-12): o pagamento de uma dívida que o cartão já tinha não é mais "a mais"; sem migration. **No ar** (PR #69).

**Alertas, metas e resumos** ([spec 024](specs/024-alertas-metas-e-resumos/spec.md), ideia I1), 2026-12-11:
- parte (a), alerta de gasto: **no ar** (PR #61, migration `0026`); o interruptor conferido no iPhone (CA5). O CA1 só se prova quando o mês passar da média;
- parte (b), avisos de meta: migration `0027`, o aviso no agendador ao meio-dia, o interruptor, a política v4, os testes (933 na API com o banco local, 108 no front) e as revisões `qa` e `security`; **no ar** desde 2026-12-11 (PR #64, migration `0027`); falta conferir o CA2 no iPhone;
- parte (c), resumos da semana e do mês: migration `0028`, os dois avisos no agendador às 8h, a tela "Resumo da semana", a comparação no Início, os dois interruptores, a política v5, os testes (982 na API com o banco local, 116 no front) e as revisões `qa` e `security`; **no ar** desde 2026-12-11 (PR #65); faltam CA3 (segunda, 14/12), CA4 (1º/01) e CA5 no iPhone.

**Próxima fatura no Início** ([spec 023](specs/023-proxima-fatura-no-inicio/spec.md), ideia I8), 2026-12-11:
- feitos: a regra, a rota `GET /api/dashboard/invoices`, o bloco "Faturas" no Início, os testes (875 na API com o banco local, 106 no front) e as revisões `qa` e `security`;
- feitos em 2026-12-11: o PR #60 (merge 37f39e4) e o deploy; o bloco conferido no iPhone com um cartão de verdade (fatura de janeiro aberta);
- falta: os outros casos no navegador (CA2 a CA6, CA-a11y nos dois temas).

**Chave de acesso pessoal** ([spec 022](specs/022-chave-de-acesso-pessoal/spec.md), [ADR 0031](adr/0031-chave-de-acesso-pessoal.md)), 2026-12-11:
- feitos: banco, API, tela em `/perfil`, testes (852 no total, com o banco local) e as revisões `security` e `qa`;
- decidido: a chave lê e lança, mas não edita nem apaga movimentações;
- feitos em 2026-12-11: o `db push` da migration `0025` (conferido só lendo: ACL, RLS e grants iguais aos testes), o commit, o PR #59 e o deploy;
- CA1 provado de ponta a ponta pelo agente Hermes no Telegram (lançou uma despesa de teste, depois apagada);
- falta: o CA-a11y (a tela de chaves em 375 px, nos dois temas).

**Correção da auditoria de segurança** ([spec 021](specs/021-endurecimento-seguranca/spec.md)), a partir de 2026-12-11:
- feitos: o código (banco, API, front) e a documentação;
- feitos e no ar: o deploy, a VPS endurecida, a regra do `main` no GitHub e a LGPD ([spec 014](specs/014-lgpd-privacidade-e-termos/tasks.md));
- preparado, à espera do Pedro: o backup no repositório privado `velos-backups` (chave GPG e senha nova do banco);
- com o Pedro: o que exige painel, DNS ou senha, listado no [tasks.md](specs/021-endurecimento-seguranca/tasks.md).

**Etapa 8 — PWA** ([spec 009](specs/009-pwa/tasks.md)): T1–T5 feitas (ícones, manifest, `index.html`, service worker, instalável confirmado pelo Pedro). **Em 2026-11-03 o teste offline (CA6) saiu da lista:** virou E2E com Playwright ([ADR 0022](adr/0022-testes-e2e-com-playwright.md)) — e encontrou um bug real, já corrigido: o TanStack Query no padrão `online` pausava toda query nova sem internet, e a tela ficava em "Carregando…" eterno em vez do estado de erro. **Correção no ar desde 2026-11-03**: a sonda E2E completa passou contra a produção depois do deploy (CA9 + `aria-live` estrutural + CA6 offline, 1/1) e o `readonly` fechou 4/4. **iPhone confirmado pelo Pedro no mesmo dia (CA4/CA5: instalado na tela de início, uso diário por email)**. Faltam: **Android (CA3)**, o **login com Google no iPhone (P3)** e ouvir o `aria-live` num leitor de tela.

> **Atenção ao testar o PWA:** o navegador embutido do Claude **não registra service worker** — falha sempre com *"An unknown error occurred when fetching the script"*. Testar no Chrome de verdade. Confirmado em 2026-11-01: lá o SW chega a `activated` normalmente, com a CSP completa em toda resposta.

**Deploy:** no ar desde 2026-12-10 numa VPS da Hostinger em Campinas (SP), em Docker atrás do Caddy, em `veloswallet.com.br`.

### Critérios de aceite que nunca foram rodados

Entraram na `main` sem esse passo. Não bloqueiam nada hoje, mas são dívida:

- **T14 da [spec 002](specs/002-contas-e-categorias/tasks.md)** (Etapa 4): aceite com login real, IDOR com duas contas, CA6b/CA10 com movimentações por SQL.
- **T10 da [spec 004](specs/004-transacoes/tasks.md)** (Etapa 5): aceite com login real.

Os da Etapa 6 (CA1–CA7) e da Etapa 7 (CA1–CA8) **foram** conferidos no navegador em 2026-11-01, nos dois temas e em 375 px.

## ⬜ Pendente

| Etapa | Escopo | Depende de |
|---|---|---|
| ~~4 — Contas e categorias~~ | ✅ no código; falta T14 e PR (ver acima) | 3 |
| ~~5 — Transações~~ | ✅ no código; falta T10 e PR (ver acima) | 4 |
| ~~6 — Dashboard~~ | ✅ pronta; CA1–CA7 conferidos; falta a PR. **Em 2026-11-02 o gráfico passou de barras a rosca** ([spec 010](specs/010-rosca-de-categorias/spec.md), [ADR 0019](adr/0019-rosca-de-categorias-em-css.md)), partilhada com a vitrine da página inicial — continua sem biblioteca | 5 |
| ~~7 — Metas~~ | ✅ no código ([spec 006](specs/006-metas/spec.md)); falta a PR | 3 |
| **8 — PWA** | 🟡 em andamento ([spec 009](specs/009-pwa/spec.md)) | 6 |

### ⚠️ Decisão pendente: excluir conta ou arquivar?

A [spec 007 — Fundação](specs/007-fundacao/spec.md), escrita em 19/10 a partir da [auditoria](audit/08-implementation-roadmap.md), registra a decisão **D2: arquivar conta e bloquear exclusão com movimentos**. Isso é o oposto do [ADR 0017](adr/0017-excluir-conta-apaga-movimentacoes.md), que é o que o código da Etapa 4 faz hoje (excluir apaga as movimentações, com aviso detalhado).

As duas linhas de trabalho correram em paralelo e nenhuma sabia da outra. **O Pedro decide qual vale.** Até lá, o ADR 0017 é o que está no ar. O resto da spec 007 — Fundação já foi entregue por outros caminhos ou virou as pendências T15 e T16; o estado item a item está no topo daquela spec.

**Antes do deploy em produção** (sem etapa própria ainda — **A DEFINIR** quando entra):

### Infraestrutura já contratada (2026-11-01/02)

| O quê | Estado |
|---|---|
| **Domínio** | ✅ **`veloswallet.com.br`**, pago, no Registro.br, publicado, vence 01/11/2027. Registrado com CPF — não precisou de CNPJ. O `velos.com.br` já tinha dono |
| **DNS** | Servidores do próprio Registro.br, em **modo avançado**. A delegação real é **`a.sec.dns.br` / `c.sec.dns.br`** — o painel menciona `a.auto.dns.br`, que *não* serve a zona (ver abaixo) |
| **Resend** | ✅ Domínio adicionado, região **São Paulo (`sa-east-1`)**, **click tracking desligado** |
| **Chave de API** | ✅ Criada com permissão **Sending access** (não Full access), colada por ti no SMTP do Supabase |
| **Registros DNS** | ✅ Criados, salvos e **publicados** (conferido em 2026-11-02 nos NS reais e no `8.8.8.8`) |

**Os três registros criados na zona** (conferidos valor a valor antes de salvar):

| Tipo | Nome | Conteúdo |
|---|---|---|
| TXT | `resend._domainkey` | a chave DKIM (219 caracteres; o Registro.br põe as aspas sozinho) |
| CNAME | `rsend` | `rsend-sae1.forge.rmta.net` |
| CNAME | `send` | `send.forge.rmta.net` |

**O `MX @ → receive-sae1.forge.rmta.net` foi deixado de fora de propósito.** Ele pertence à seção *Enable receiving* do Resend, e o Velos só **envia**. Criá-lo faria todo email destinado a `@veloswallet.com.br` cair no Resend, impedindo uma caixa de verdade (Google Workspace, Zoho) nesse domínio depois.

> ✅ **O DNS publicou** — conferido em 2026-11-02. A nota anterior dizia o contrário por **consultar os servidores errados**: o `veloswallet.com.br` está delegado a **`a.sec.dns.br` / `c.sec.dns.br`**, não a `a.auto.dns.br`. O `a.auto.dns.br` responde SOA para o domínio (dizendo `NS = a.auto/b.auto`), mas não serve a zona publicada — e devolve *Non-existent domain* para tudo, o que é indistinguível de "ainda não publicou".
>
> **Ao conferir DNS, descobrir a delegação primeiro:**
> ```
> nslookup -type=NS veloswallet.com.br 8.8.8.8
> nslookup -type=CNAME send.veloswallet.com.br a.sec.dns.br
> nslookup -type=TXT resend._domainkey.veloswallet.com.br a.sec.dns.br
> ```
> Os três registros (`resend._domainkey`, `send`, `rsend`) respondem nos NS reais **e** no `8.8.8.8` público.

### O que falta, na ordem

1. ~~**Verificar o domínio no Resend**~~ ✅ **feito em 2026-11-02, 11:22**. O domínio está **Verified**, região São Paulo, e o `POST /auth/v1/recover` passou a devolver **200** — o email sai.
   > O botão *Verify DNS records* fica no **canto superior direito da página do domínio**, não na lista. Publicar o DNS **não** verifica sozinho: sem o clique o domínio fica em `Not Started` para sempre, e o Resend recusa todo envio com `550 "The veloswallet.com.br domain is not verified"`. Antes do clique, o T9 falhava com **500 `unexpected_failure`** no `/recover` e *"Não foi possível falar com o servidor de autenticação"* no front — a causa só aparecia nos **auth logs do Supabase** (lição [L39](LICOES.md)).
   >
   > Ao verificar, o **Resend Forge** passou sozinho de `Disabled` a `Enabled`. O *tracking metrics* segue **desconfigurado** (só o botão *Configure*), que é como tem de ficar: com click tracking o Resend reescreve os links e quebra o link de uso único ([L37](LICOES.md)).
2. ~~**Testar a recuperação de senha de ponta a ponta** (**T9**)~~ ✅ **feito em 2026-11-02**. Aberta desde a Etapa 3, e o primeiro teste real da correção do `recovery.html` (2026-11-01) — que fica **validada**. Timeline dos auth logs:
   >
   > | Hora (UTC) | Evento | Resultado |
   > |---|---|---|
   > | 14:29:06 | `POST /recover` | **200** — email enviado |
   > | 14:30:07 | `GET /verify` | **303**, token trocado por `?code=<uuid>` |
   > | 14:30:14 | `POST /token` | **200**, `grant_type: pkce`, `provider_type: recovery` |
   > | 14:31:13 | `PUT /user` | **200**, `user_modified` — senha trocada |
   > | 14:31:28 | `GET /verify` (reuso) | **403** `One-time token not found` |
   > | 14:33:33 | `POST /token` | **200**, `grant_type: password` — entrou com a senha nova |
   >
   > O email chegou na **caixa de entrada** (não spam), de `Velos Wallet <nao-responda@veloswallet.com.br>`. No reuso, o app encaminha para `/recuperar-senha?erro=link` e mostra *"Este link não é mais válido…"* (`ForgotPasswordForm.tsx:94`). O limite de email do Supabase subiu de `2/1h` para **30** quando o SMTP próprio entrou — era isso que mantinha o T9 parado.

3. ~~**O email de auth sai com o template padrão do Supabase, em inglês**~~ ✅ **resolvido em 2026-11-02** — ver o item 5, que é a versão certa deste mesmo assunto. Este item ficou para trás e **contradizia o 5 dentro do próprio documento** até 2026-11-07, quando os dois modelos foram conferidos no painel.

4. 🔍 **Um link de recuperação foi consumido 54 s depois do envio**, a partir do IP do Pedro, antes de alguém o abrir (`/verify` 303 com `action: login` às 14:25:10, para um email de 14:24:16). Suspeita de scanner de links — antivírus na máquina ou varredura do Gmail na entrega. **Uma única ocorrência**, e o link seguinte sobreviveu 59 s, então não está estabelecido. Se voltar a acontecer é sério: queima o link antes de o usuário clicar, e a recuperação falha sem explicação para quem tiver o mesmo antivírus.
5. ~~**Publicar os modelos** de `supabase/templates/` (passo C3)~~ ✅ **feito em 2026-11-02**: o `recovery.html` está no painel, e o email chega em português, com a logo e o botão em verde profundo. O C6 (logo no bucket) também já estava feito.
   > **Só a aba *Reset password* entrou**, e de propósito. As de *Invite*, *Magic link*, *Change email* e *Reauthentication* o app não usa. A de *Confirm signup* fica para o C1 — ver o item seguinte.

6. ~~**Religar a confirmação de email**~~ ✅ **feito em 2026-11-07** — era o passo **C1** da Revisão 1 da spec 001 e virou a **[spec 013](specs/013-confirmacao-de-email/spec.md)**.

   O diagnóstico original estava certo, e é por isso que isto não era "ligar um interruptor": o `confirmation.html` apontava para `/auth/confirm?token_hash=…`, que falha por duas razões — esse endpoint lê **só** `?code=`, e além disso é a rota da **redefinição de senha**. A spec 013 construiu a rota própria (`/auth/confirmar-cadastro`), o fluxo PKCE e as telas.

   **O fluxo foi provado ponta a ponta contra a produção** (T3-bis): a conta `…+t3bis@gmail.com` recebeu o email, confirmou e entrou. Flag *Confirm email* ligada desde 03/11, modelo publicado no painel em português, redirect URLs cobertas.

   **A correção que faltava era a mensagem** (RN9): quem se cadastra no celular e abre o email no computador — o caminho comum — caía em "Este link não é mais válido. Peça outro", pedia outro link, abria noutro navegador e repetia, com a conta já confirmada desde o primeiro clique. Agora a tela de entrar diz **"Seu email foi confirmado. É só entrar."** ([L46](LICOES.md)).

   **Falta:** rodar o E2E `probe` com a conta de sonda (T6 — ver abaixo).

   > ⚠️ **O wildcard de redirect cobre por acidente, não por desenho.** `…/auth/confirm*` casa com `confirmar-cadastro` — e com qualquer outra rota que comece por `confirm`. Se a rota for renomeada, quebra em silêncio. Vale trocar por entradas explícitas, com cuidado: `/auth/confirm` é usada pela recuperação de senha.
   >
   > ⚠️ **Premissa a verificar à mão:** que o GoTrue só devolve `code` depois de validar o token do email. É o que sustenta o recado "foi confirmado", e nenhum teste exerce o GoTrue real.

7. 🟡 ~~**Escolher o host**~~ ✅ decidido em 2026-11-02: **Fly.io `gru`** ([ADR 0020](adr/0020-host-fly-io-gru.md)). O deploy em si é a [spec 011](specs/011-deploy/spec.md), **em andamento**: `Dockerfile`, `.dockerignore`, `fly.toml` e os ajustes de produção da API (chaves do Data Protection persistidas, `ForwardedHeaders` restrito ao proxy) estão **prontos e commitados**.
   > ✅ **Tudo isto foi feito em 2026-11-02**: conta no Fly, `flyctl`, `fly launch`, volume `velos_keys`, segredos, deploy, certificado Let's Encrypt e os registros A/AAAA. O `Dockerfile` foi construído e provado — e desde então corrigido duas vezes, por faltarem `tzdata` e `icu-libs` na imagem Alpine ([LICOES](LICOES.md)). Só o domínio nu; `www` ficou de fora.

> ⚠️ **A Vercel está ligada ao repositório** e gera preview em cada PR, mas o [ADR 0013](adr/0013-api-aspnet-e-front-react-vite.md) diz que **ela não roda .NET**: o preview é só o front, sem API, e não loga. Decidir se desliga.

### Google OAuth — conferido em 2026-11-01

Projeto `peak-responder-474615-i4`, cliente "Velos Wallet (web)". Status **Testando**, tipo Externo.

- **Escopos sensíveis e restritos: zero.** O Supabase usa só `openid`, `email` e `profile`. O próprio painel diz: *"A verificação não é necessária porque seu app está no Status de teste."* **Não há verificação de semanas** — publicar é imediato.
- **Enquanto estiver em Testando, só os emails cadastrados como test users entram com Google** — e o contador mostra **0**. Vale conferir se o botão funciona para alguém além do dono.
- **O botão "Publicar app" está bloqueado** por três campos vazios no *Branding*: página inicial, política de privacidade e termos de serviço. Os três dependem do **domínio no ar** e das páginas, que são o item **L1 (LGPD)** da auditoria.
- URLs de redirect do Supabase Auth para o domínio final, **exatas e sem curinga de host** (`https://<domínio>/auth/confirm` e `https://<domínio>/auth/callback**`); Google OAuth fora do modo *Teste*
- Variáveis do host: `App__PublicOrigin=https://<domínio>`, `AllowedHosts=<domínio>`, `ConnectionStrings__Velos` com **`SSL Mode=VerifyFull`** e o certificado do Supabase (hoje `Require`, que cifra mas não valida o servidor)
- `ForwardedHeaders` restrito ao proxy do host (`KnownProxies`/`KnownNetworks`), para o limite por IP ver o IP do cliente
- Chaves do Data Protection persistidas (volume ou key vault): sem isso, reiniciar a API invalida os links de recuperação e o login com Google em andamento
- Achados da auditoria de 2026-10-17 (T15 da spec 002): **SEC-002** ⚠️ **revisado em 2026-11-01: revogar de `anon` QUEBRA O LOGIN** — o `LoginLockoutStore` chama `reserve_login_attempt` com `AsAnonAsync`, antes de o usuário se autenticar. O que protege é **conferir a Data API desligada** no painel (sem ela, a chave publicável não alcança a função por HTTP); revogar só de `authenticated` é seguro e reduz superfície; ~~**SEC-004** CSP completa~~ ✅ **feita em 2026-11-01** (`ContentSecurityPolicy.cs`: o hash do script de tema sai do `index.html` servido, no arranque, nunca escrito à mão — o repo guarda LF e o Windows traz CRLF, e os hashes diferem; **nota da spec 009 (T8): a CSP já traz `worker-src 'self'` e `manifest-src 'self'`**, então service worker e manifest passam — conferido pelo E2E `readonly` em 2026-11-03); **SEC-005** ligar a proteção contra senhas vazadas no Supabase; ~~ligar Dependabot~~ ✅ `.github/dependabot.yml` em 2026-11-01 (npm do `web`, NuGet da `api`, actions do CI e o Remotion do vídeo; agrupado por ecossistema para não encher de PR); falta **ligar o secret scanning** no GitHub (*Settings → Code security*), que é do Pedro
- ~~Modelo `supabase/templates/recovery.html` com `{{ .ConfirmationURL }}`~~ ✅ corrigido em 2026-11-01: o modelo montava `token_hash`, que o `/auth/confirm` ignora (ele lê só `?code=` do PKCE), então **todo link de recuperação caía no erro**. O teste de ponta a ponta (T9) **validou a correção em 2026-11-02**. O `confirmation.html` segue com `token_hash` de propósito — rever no C1, quando a confirmação de email voltar

## Pendências técnicas

Coisas pequenas encontradas pelo caminho. Resolver na etapa indicada ou numa PR de `chore`.

| # | Pendência | Onde | Quando |
|---|---|---|---|
| ~~T1~~ | ~~`goal_contributions` sem `updated_at`~~ | ✅ resolvida na `0013`, aplicada em 2026-10-18 | — |
| ~~T2~~ | ~~`supabase/migrations/.gitkeep` gera o aviso "Skipping migration .gitkeep"~~ | ✅ arquivo removido na limpeza de 2026-10-15 | — |
| ~~T3~~ | ~~Textos de UI sem acento~~ | ✅ resolvida na T10 da spec 001 (`web/index.html` e página provisória com acento) | — |
| ~~T4~~ | ~~`hasSupabaseEnv()` do middleware~~ | ✅ obsoleta: o middleware do Next saiu na troca de stack (ADR 0013) | — |
| ~~T5~~ | ~~Imagens padrão do create-next-app sem uso~~ | ✅ removidas na T10 da spec 001 (`e4da686`) | — |
| T7 | Fios das seções da página inicial apontam para o iPhone fixo, mas não chegam à linha exata da tela (revisor de acabamento: "parcial") | `web/src/features/landing/StepArtifacts.tsx` | **A DEFINIR** pelo Pedro |
| ~~T8~~ | ~~Botões de 32–40 px abaixo do alvo de 44 px~~ | ✅ resolvida na T8 da spec 002 (Button com 44 px ou área estendida; `--sidebar-ring` já era #197A50) | — |
| ~~T6~~ | ~~Logos originais duplicados na raiz~~ | ✅ movidos para `media/brand/` na limpeza de 2026-10-15 (`web/public/brand/` segue sendo o que o app usa) | — |
| ~~T9~~ | ~~**CA7 da spec 001**: testar a recuperação de ponta a ponta~~ ✅ validado em 2026-11-02, com o Resend a enviar: os cinco passos passaram (ver a seção do pré-deploy) | `/recuperar-senha` | — |
| ~~T10~~ | ~~Vermelho de despesa sobre o card escuro dava 3,71:1~~ | ✅ resolvida na T8 da spec 002 (`#F08084`: 4,68:1 no card; contrastes do card anotados em `globals.css`) | — |
| ~~T11~~ | ✅ resolvida nas migrations `0009`/`0010` da spec 002. ~~FK `(category_id, user_id) on delete set null` da `0001` tentaria anular também o `user_id` (que é `not null`): apagar categoria com transações falha. Corrigir com `on delete set null (category_id)`~~ | migration nova | — |
| T13 | `velos:last-account` e `velos:last-category:*` ficam no `localStorage` depois do "Sair" (o `useSignOut` faz `queryClient.clear()`, que não limpa o storage): num aparelho compartilhado o formulário do próximo usuário vem pré-preenchido com ids do anterior. Só GUIDs, sem dado financeiro, e a API rejeita — mas revela que existiu outra conta ali. Achado da revisão `security` da spec 006 | `web/src/lib/utils/last-used.ts`, `web/src/features/auth/api.ts` | `chore` ou quando mexer no logout |
| T16 | **FI-07 da auditoria:** o teto de R$ 999.999.999,99 existe só no validator da API; o banco tem `> 0` mas não o limite superior | migration nova (0014+) | `chore` |
| T15 | **FI-04 da auditoria:** `goal_contributions.date` ainda tem `default current_date` (que roda em UTC). A API sempre envia a data, então não machuca hoje | migration nova (0014+) | `chore` |
| T14 | Saldo total **negativo** aparece no cartão de verde vivo (tema escuro) com o sinal "−", mas o verde ainda lê como "positivo" num relance. O DESIGN.md diz que verde vivo é *dinheiro*, não *positivo*, então não é violação — é uma escolha a confirmar. Visto ao conferir o CA2 da spec 005 | `web/src/features/dashboard/BalanceCards.tsx` | **A DEFINIR** pelo Pedro |
| T17 | O link **"E se você cortasse um desses?"** (entrada de `/simular`) só aparece no bloco "Gastos por categoria" quando há despesa **no mês corrente**. Quem só tem gastos em meses anteriores não vê link nenhum e só chega à simulação pela URL. Visto ao conferir o CA9 da spec 012 em 2026-11-03 | `web/src/features/dashboard/CategorySpending.tsx` | **A DEFINIR** pelo Pedro |
| ~~T18~~ | ~~Deploy depois do repositório privado~~ ✅ o repositório voltou a público em 2026-12-11 (dados reais trocados por fictícios); a VPS volta a fazer `git pull` | — | — |
| ~~T19~~ | ~~Minutos do Actions no repositório privado~~ ✅ público de novo: Actions sem limite de minutos | — | — |
| T20 | **Este ROADMAP e o [ADR 0020](adr/0020-host-fly-io-gru.md) dizem Fly.io**, mas o trial do Fly acabou e a produção está na VPS (Docker + Caddy) desde dezembro. Falta um ADR da mudança e atualizar o topo deste ficheiro | `docs/adr/`, `docs/ROADMAP.md` | `docs` |
| T21 | Prévia das parcelas diz "até janeiro de 2027" (mês da **última parcela**), mas a última parcela cai na fatura de **fevereiro**: pode confundir quem pensa em faturas | `web/src/features/transactions/InstallmentsField.tsx` | **A DEFINIR** pelo Pedro |
| T12 | Detalhes da revisão `qa`: texto "10 minutos"/"5 senhas" fixo no front (`SignInForm`, `LockedNotice`) em vez de vir da API; checklist de senha marca ✕ em momentos diferentes no cadastro e na redefinição; `SignInForm.tsx` (157) e `SupabaseAuthClient.cs` (179) acima de ~150 linhas; `result.Error!` repetido; comentários sem acento | `web/src/features/auth/`, `api/` | `chore` ou quando mexer nos arquivos |
