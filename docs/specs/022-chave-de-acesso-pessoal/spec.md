# Spec 022 — Chave de acesso pessoal (integração com assistentes)

> **O QUE** fazer e **como saber que está pronto.** O como está no [plan.md](plan.md).

- **Etapa do roadmap:** pós-MVP (integrações)
- **Status:** No ar (2026-12-11); falta o CA-a11y
- **Data:** 2026-12-11
- **Origem:** rascunho escrito por um assistente externo (Hermes) como "spec 018". Revisado contra o
  código em 2026-12-11: a numeração (018, migration 0017 e ADR 0025 já existiam), as rotas, o papel
  do banco e sete pontos de segurança mudaram. As diferenças estão em
  [Revisão do rascunho](#revisão-do-rascunho), no fim.
- **ADR:** [0031](../../adr/0031-chave-de-acesso-pessoal.md)

## Problema

Hoje o Velos só funciona pelo navegador. Toda request precisa dos cookies de sessão e do cabeçalho
anti-CSRF. Para lançar um gasto pelo Telegram ou por voz ("gastei 40 no lanche no Nubank"), um
assistente precisaria da senha da pessoa, e isso não é aceitável.

## Histórias de usuário

- Como **usuário**, quero gerar uma chave para o meu assistente lançar gastos por mim, sem lhe dar a
  minha senha.
- Como **usuário**, quero ver quando cada chave foi usada pela última vez e revogá-la na hora, se
  desconfiar de alguma coisa.

## Escopo

### Dentro
- Gerar, listar e revogar **chaves de acesso pessoais**, em `/perfil` (seção "Chaves de acesso").
- Usar a chave no cabeçalho `Authorization: Bearer vw_pat_…` para ler contas, categorias, o painel e
  a fatura, e para lançar movimentações. Editar e excluir ficam só no app (decisão de 2026-12-11,
  abaixo).

### Fora (explicitamente)
- OAuth para apps de terceiros, marketplace de integrações, webhooks.
- Escolher escopos um a um na tela: o MVP tem **um** escopo fixo (RN4).
- Chave sem validade.

## Regras de negócio

- **RN1 — Formato e guarda.** A chave é `vw_pat_` seguido de 32 bytes aleatórios em base64url
  (50 caracteres no total). Ela aparece **uma única vez**, na resposta da criação. O banco guarda só
  o **SHA-256** e os **4 últimos caracteres**, para a pessoa reconhecer a chave na lista. A chave em
  claro nunca é gravada, nem no banco nem em log.
- **RN2 — Dados de cada chave.** Nome (1 a 40 caracteres, não só espaços), criada em, último uso,
  validade e revogada em.
- **RN3 — Validade obrigatória.** A validade é de **30, 90 ou 365 dias** (padrão: 90). Não existe
  chave sem validade.
- **RN4 — Escopo fixo, negado por padrão.** A chave só abre as ações marcadas para ela:

  | Rota | Métodos |
  |---|---|
  | `/api/accounts`, `/api/accounts/{id}`, `/api/accounts/{id}/invoice` | GET |
  | `/api/categories`, `/api/categories/{id}` | GET |
  | `/api/dashboard` | GET |
  | `/api/transactions`, `/api/transactions/{id}` | GET |
  | `/api/transactions` | POST |

  Qualquer outra rota responde **403** `pat_scope_denied`. Isso inclui `/api/auth/*`, `/api/me`
  (perfil, exportação e encerramento), editar (`PUT`) e excluir (`DELETE`) movimentações,
  importação de extrato, metas, lembretes e as próprias chaves.
  Uma ação nova da API nasce **fechada** para as chaves.
- **RN5 — Falha única.** Chave malformada, inexistente, revogada ou vencida respondem igual:
  **401** `pat_invalid`. A resposta não diz qual dos casos é.
- **RN6 — Sem cookie e sem CSRF.** Uma request com `Authorization: Bearer vw_pat_…` não usa os
  cookies de sessão nem a renovação do token, e dispensa o cabeçalho anti-CSRF: um site de fora não
  consegue mandar esse cabeçalho pelo navegador. Por isso essa request **ou** é uma chave válida
  dentro do escopo, **ou** é recusada (401 ou 403) antes de chegar a qualquer rota, inclusive às
  públicas.
- **RN7 — Limites de uso.**
  - **60 requests por minuto por chave**, além do teto geral de 300 por minuto por pessoa.
  - **120 tentativas de chave por minuto por IP**, contadas **antes** de consultar o banco: chaves
    inventadas em massa não chegam a ele.
  - Excedeu: **429**.
- **RN8 — Gerar exige a senha.** Gerar uma chave pede a **senha atual**, conferida pelo mesmo
  caminho do login (bloqueio por tentativas e CAPTCHA), como em encerrar a conta. Sem isso, uma
  sessão roubada viraria uma credencial de até um ano. Gerar, listar e revogar só funcionam com a
  sessão do navegador, **nunca** com uma chave.
- **RN9 — Quantidade.**
  - No máximo **5 chaves ativas** (nem revogadas, nem vencidas). Passou disso: **409**
    `limit_reached`, com "revogue uma para gerar outra".
  - Chaves revogadas ou vencidas há mais de 30 dias são apagadas sozinhas.
  - No máximo **50 chaves guardadas**, contando as ativas e as revogadas ou vencidas ainda não
    apagadas.
- **RN10 — A RLS continua valendo.** Com uma chave, a API age como o dono dela: as mesmas policies,
  as mesmas cotas (0023) e a mesma idempotência (`Idempotency-Key`) do navegador.
- **RN11 — Último uso.** O "último uso" é atualizado no máximo uma vez por minuto por chave.
- **RN12 — Revogar é imediato.** A request seguinte com a chave revogada já recebe 401.
- **RN13 — LGPD.**
  - A exportação de dados (spec 014) inclui as chaves: nome, final, datas e status, nunca o hash.
  - A política de privacidade passa a citá-las.
  - Encerrar a conta apaga as chaves junto.

## Telas e estados

| Tela | Rota | Estados obrigatórios | Observações |
|---|---|---|---|
| Seção "Chaves de acesso" no perfil | `/perfil` | loading · vazio · erro · lista | Cada linha mostra nome, "termina em abcd", criada em, último uso ("nunca usada"), validade e status em texto (Ativa, Vencida, Revogada). Botão **Revogar** com confirmação |
| Diálogo "Gerar chave" | — | formulário · enviando · erro · chave gerada | Campos: nome, validade (30/90/365) e senha atual. Gerada: a chave em fonte mono, botão **Copiar** e o aviso "Guarde agora: ela não aparece de novo." |

Textos da interface em **português do Brasil**, com acento. Mobile-first (375 px), tema claro e escuro.

## Critérios de aceite

- [x] **CA1** — *(provado em 2026-12-11 pelo agente Hermes no Telegram, com a chave, sem cookie: despesa de teste lançada e depois apagada.)* Com `curl -H "Authorization: Bearer vw_pat_…" -X POST /api/transactions …`, sem
  cookie e sem o cabeçalho anti-CSRF, a despesa é criada (201) e aparece no painel.
  *Coberto em teste de API (lançar e ler pela chave, sem cookie nem CSRF, como o dono); a prova com
  `curl` contra o banco de verdade fica para depois do `db push` e do deploy.*
- [x] **CA2** — Depois de revogar a chave, a mesma chamada dá **401** `pat_invalid`. Com uma chave
  vencida ou inventada, também.
- [x] **CA3** — Nenhuma rota fora da RN4 responde 2xx com uma chave. Teste: `/api/me`,
  `/api/me/exportar`, `DELETE /api/me`, `/api/goals`, `/api/imports/preview`, `/api/auth/sign-out` e
  as rotas de chaves dão **403**.
- [x] **CA4** — A chave em claro não aparece no banco, em log nem em resposta alguma depois da
  criação.
- [x] **CA5** — A chave do usuário A não lê nem altera os dados do B.
- [x] **CA6** — Gerar com a senha errada dá `wrong_password`; a sexta chave ativa dá 409.
- [x] **CA-seg** — `authenticated` não insere chave nem lê o hash (nem pelo Data API); as funções do
  banco só executam nos papéis próprios (teste de catálogo).
- [ ] **CA-a11y** — Funciona em 375 px, nos dois temas, e o status não depende só da cor.
  *O status é texto ("Ativa", "Vencida", "Revogada"); falta a passada no navegador, depois do deploy.*
- [x] **CA-build** — `dotnet build api`, `dotnet test api`, `npm run typecheck`, `npm run lint` e
  `npm run build` passam.

## Perguntas em aberto

- [x] **Editar e excluir movimentações pela chave (RN4).** *Decidido em 2026-12-11: não.* Era o
  maior risco da feature: um assistente de IA enganado por uma mensagem (injeção de prompt) apagaria
  lançamentos sem volta (excluir uma parcela apaga a compra inteira) e sem registro de qual chave
  foi. Lançar errado se corrige no app; apagar, não. Volta a ser discutido se houver lixeira ou
  auditoria por chave. O Pedro deixou a escolha comigo; a revisão de segurança recomendou o mesmo.

## Revisão do rascunho

O que mudou em relação ao texto do Hermes, e por quê:

| Rascunho | Agora | Motivo |
|---|---|---|
| Spec 018, migration `0017`, ADR 0025 | Spec 022, migration `0025`, ADR 0031 | Os três números já existiam (lembretes, agendador) |
| `GET /api/cards/*/invoice*` | `GET /api/accounts/{id}/invoice` | É a rota real da fatura |
| "Configurações → Integrações" | Seção "Chaves de acesso" em `/perfil` | Não há tela de configurações |
| Função executável pelo `anon` | Papéis próprios `velos_pat_resolver` e `velos_pat_issuer` | A 0020 tirou o `anon` do bloqueio (VW-03); ADR 0028 |
| 4 policies por comando para `authenticated` | `authenticated` só lê as colunas sem o hash e só revoga; criar é por função | Com INSERT aberto, um access token roubado (1 h) viraria uma chave de 1 ano pelo Data API |
| Gerar só com a sessão | Gerar pede a senha atual (RN8) | Um XSS chamaria o POST e levaria a chave |
| Escopo por lista de caminhos | Atributo em cada ação, negado por padrão | Comparar texto de caminho é frágil; uma rota nova nasceria aberta |
| Isenção de CSRF pelo cabeçalho | Pedido com o cabeçalho ou é chave válida ou é recusado (RN6) | Uma chave inválida numa rota pública passaria sem CSRF |
| Só 60/min por chave | Mais 120 tentativas/min por IP, antes do banco | A autenticação consulta o banco antes de qualquer limite |
| Validade opcional ("nunca") | 30, 90 ou 365 dias | A chave fica guardada num assistente de terceiros |
| `last_used_at` a cada request | No máximo 1 vez por minuto | Uma escrita por leitura |
| Sem teto de linhas | 50 guardadas, limpeza após 30 dias | Criar e revogar em ciclo crescia sem fim |
| — | Exportação e política de privacidade (RN13) | Dado pessoal novo (lição L56) |
