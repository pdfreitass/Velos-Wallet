# Tasks — Spec 022: Chave de acesso pessoal

> Uma por vez. Ao terminar cada uma: build e testes, depois marcar.

## Preparação
- [x] **T1** — Revisar o rascunho contra o código e ajustar a spec (seção "Revisão do rascunho").
- [x] **T2** — `plan.md`, `tasks.md` e o [ADR 0031](../../adr/0031-chave-de-acesso-pessoal.md).

## Banco
- [x] **T3** — Migration `0025_chaves_de_acesso.sql`:
  - a tabela e a RLS;
  - os grants por coluna;
  - os papéis `velos_pat_resolver` e `velos_pat_issuer`;
  - as duas funções.

  Mais a fixture da sessão do usuário de teste em `scripts/test-db.ps1`. **Sem `db push`**: o
  Pedro autoriza.

## Servidor
- [x] **T4** — Domain: `AccessKeyFormat` e `AccessKeyRules`, com testes.
- [x] **T5** — Application: os handlers, o validador e a extração do `PasswordProof`, com testes.
- [x] **T6** — Infrastructure:
  - `AccessKeyStore` e `AccessKeyResolver`;
  - os papéis no `UserDbSession`;
  - as cotas no `StoreGuard`;
  - as chaves na exportação.
- [x] **T7** — Api:
  - o esquema `VelosPat` e o policy scheme;
  - o portão e o atributo nas 9 ações (eram 11; editar e excluir saíram depois da revisão);
  - a isenção de CSRF e da renovação;
  - os limites;
  - o controller.
- [x] **T8** — Testes de integração (banco local):
  - a chave lança sob a RLS e preenche o `last_used_at`;
  - revogada ou vencida não resolve;
  - A não vê B;
  - `authenticated` não insere nem lê o hash;
  - o catálogo.

  Testes de API:
  - escopo 403;
  - 401;
  - sem CSRF → 201;
  - criar e revogar pela chave → 403;
  - limites.

## Interface
- [x] **T9** — Seção "Chaves de acesso" em `/perfil`:
  - a lista;
  - o diálogo de gerar (senha, chave uma vez, copiar);
  - revogar com confirmação;
  - os estados loading, vazio e erro.

  Mais a frase na política de privacidade (versão 2) e as chaves no texto da exportação e do encerramento.

## Fechamento
- [x] **T10** — `dotnet build api`, `dotnet test api` e `typecheck`, `lint` e `build` do `web`.
  Em 2026-12-11, com o banco local (`scripts/test-db.ps1 -All`), depois das revisões: 278 Domain, 330
  Application, 124 Api e 120 Integração; no `web`, 103 testes, typecheck, lint e build limpos.
- [x] **T11** — Revisões `security` e `qa`; corrigir o que for crítico ou alto.
  Nenhum crítico nem alto. Corrigidos os médios e os baixos (diálogo da chave fecha só em "Já
  guardei"; foco e anúncio ao revogar; ordem do limitador encadeado; IPv6 por /64 e 16 consultas
  simultâneas; JwtBearer sem ler o cabeçalho; conta banida; revogação sem data futura). O médio de
  segurança (editar e excluir pela chave) foi decidido: saíram do escopo.

## Registro
- [x] **T12** — ROADMAP, CHANGELOG e LICOES (L60 a L64). O `db push` foi feito em 2026-12-11 com a autorização do Pedro; o deploy foi feito no mesmo dia (PR #59, merge 2cff2b7).
