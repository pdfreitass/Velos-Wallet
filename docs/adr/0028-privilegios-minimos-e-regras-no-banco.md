# ADR 0028 — Privilégios mínimos, regras e cotas no próprio banco

- **Status:** Aceita
- **Data:** 2026-12-11
- **Etapa:** [Spec 021](../specs/021-endurecimento-seguranca/spec.md) (achados VW-03, 07, 08, 09, 13, 14, 15, 33)

## Contexto

O [ADR 0013](0013-api-aspnet-e-front-react-vite.md) pôs a API como única porta do banco, e as regras
de negócio ficaram nela. A auditoria mostrou dois problemas:

- o Supabase concede, por padrão, muito mais do que o Velos usa: `anon` executa funções,
  `authenticated` tem TRUNCATE, e há *default privileges* para tudo o que for criado;
- se a API for contornada (o Data API religado por engano, a credencial `velos_api` vazada), o banco
  aceitava qualquer valor e quantidade.

## Decisão

1. **Menor privilégio** (`0020`, `0021`):
   - `anon` não executa nada;
   - `authenticated` só tem SELECT/INSERT/UPDATE/DELETE onde a RLS já filtra;
   - a função do bloqueio de login só corre como o papel novo `velos_lockout`;
   - os *default privileges* do Supabase foram revogados: **toda tabela nova precisa de GRANT
     explícito na própria migration**.
2. **Regras no banco** (`0022`):
   - CHECKs de faixa e tamanho;
   - tipo da conta imutável;
   - parcela só em despesa no cartão;
   - host do push numa lista;
   - `reminder_settings` sem DELETE;
   - `save_push_subscription` não toma o endpoint de outra pessoa.
3. **Cotas por pessoa** (`0023`):
   - trigger `before insert` com *advisory lock* por pessoa e tabela;
   - erro `54000` com o nome da tabela no HINT, que a API traduz em 409 `limit_reached`.

## Alternativas consideradas

- **Só a API validando:** é o que existia. Uma falha na API vira falha de dado. Rejeitada.
- **Cotas por contagem na API:** corrida entre dois pedidos simultâneos. O *lock* no banco resolve.
  Rejeitada.

## Consequências

- Cada migration nova com tabela precisa de `grant` explícito; está no checklist do agente
  `security` e no [ARQUITETURA](../ARQUITETURA.md).
- As cotas podem barrar um uso legítimo extremo (mais de 5 000 lançamentos num dia). Mudar o número
  é uma migration nova.
- **O que invalidaria esta decisão:** voltar a usar o Data API pelo navegador. Aí, as policies
  passam a ser o controle principal e precisam de revisão.

## Deploy de migration que tira privilégio (emenda da revisão de segurança)

Tirar um privilégio que o código em produção usa derruba a versão antiga no instante do `db push`
(ver [L53](../LICOES.md)). Regra a partir daqui:

1. Antes de escrever o `revoke`, conferir no código **que está no ar** o que ele chama e com qual papel.
2. Se a versão antiga depende do privilégio, escolher:
   - **duas fases:** a migration que dá o novo sobe primeiro, depois o deploy, e só numa migration
     seguinte o `revoke`; ou
   - **janela de segundos:** construir a imagem nova antes (`docker compose build`), `db push` e logo
     `docker compose up -d`.
3. Em qualquer caso, o SQL de volta fica escrito no `plan.md` da spec **antes** do `db push`.

Também da revisão: o padrão de EXECUTE para `PUBLIC` é global. A `0021` o revoga sem `in schema`
([L54](../LICOES.md)).
