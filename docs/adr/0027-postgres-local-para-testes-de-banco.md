# ADR 0027 — Testes de banco num Postgres local, nunca em produção

- **Status:** Aceita
- **Data:** 2026-12-11
- **Etapa:** [Spec 021](../specs/021-endurecimento-seguranca/spec.md) (achado VW-41)

## Contexto

Os testes de integração liam a connection string de uma variável de ambiente e rodavam contra
qualquer banco que ela apontasse. Na prática, contra o Supabase de produção, criando e apagando
linhas de um usuário de teste. A auditoria de 2026-12-11 classificou isso como risco de processo:
um teste com defeito apaga dado real, e o usuário de teste vive no banco real.

## Decisão

1. **`scripts/test-db.ps1`** sobe um `postgres:17-alpine` no Docker em `127.0.0.1:54329`. Ele aplica
   um *shim* com o mínimo do Supabase (`scripts/test-db-shim.sql`: schema `auth`, `auth.uid()`,
   papéis `anon`, `authenticated` e `service_role`), roda **todas** as migrations de
   `supabase/migrations/` em ordem e executa os testes.
2. **`DatabaseFact` só roda contra `localhost`/`127.0.0.1`.** Com qualquer outro host, o teste é
   ignorado com o motivo escrito.
3. O CI pode usar o mesmo script (Docker existe nos runners do GitHub).

## Alternativas consideradas

- **Supabase CLI local (`supabase start`):** sobe GoTrue, Storage, Studio e outros, ~2 GB de imagens,
  quando os testes só precisam do Postgres. Rejeitada por agora.
- **Projeto Supabase de staging:** custa um projeto pago e continua sendo um banco remoto. Fica para
  quando houver staging (achado VW-36).

## Consequências

- As migrations passam a ser testadas do zero a cada execução: uma migration que só funciona no banco
  de produção aparece aqui.
- O *shim* não é o Supabase inteiro. O que depende do GoTrue (tempo de resposta, CAPTCHA) não é
  testado aqui.
- **O que invalidaria esta decisão:** testes que precisem do GoTrue de verdade. Aí, `supabase start`.
