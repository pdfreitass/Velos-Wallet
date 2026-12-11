# ADR 0031 — Autenticação por chave de acesso pessoal

- **Status:** Aceita
- **Data:** 2026-12-11
- **Etapa:** pós-MVP — integrações ([spec 022](../specs/022-chave-de-acesso-pessoal/spec.md))

## Contexto

Hoje a API só aceita a sessão do navegador: um JWT do Supabase num cookie `httpOnly`, mais o
cabeçalho anti-CSRF ([ADR 0013](0013-api-aspnet-e-front-react-vite.md), [0015](0015-rotas-privadas-por-padrao.md)).
O Pedro quer que um assistente (Telegram, voz) lance gastos. Ele não pode receber a senha nem a
sessão, e precisa de uma credencial:
- que dure semanas;
- que dê para revogar;
- que não alcance o resto da conta.

Restrições que já valiam:
- a RLS do Supabase com `auth.uid()` é a última barreira;
- a API nunca tem a `service_role`;
- toda função de risco no banco roda num papel próprio ([ADR 0028](0028-privilegios-minimos-e-regras-no-banco.md));
- toda rota é privada por padrão.

## Decisão

Usamos **chaves de acesso pessoais**: `vw_pat_` mais 256 bits aleatórios.
- **Guarda:** só o SHA-256.
- **Envio:** em `Authorization: Bearer`.
- **Validação:** por um esquema de autenticação próprio da API (`VelosPat`), ao lado do JwtBearer.
  Um *policy scheme* escolhe entre os dois pelo cabeçalho.

As regras que sustentam a decisão:

1. **Mesmos claims do JWT.** A chave vira `sub` + `email` (+ `amr=pat`, `pat_id`). A partir daí
   tudo é igual à sessão do navegador: `IUserContext`, `UserDbSession` no papel `authenticated` e
   a RLS.
2. **Escopo negado por padrão, por atributo.** Só as ações marcadas com `[AllowPersonalAccessToken]`
   aceitam chave. Um portão depois da autenticação recusa o resto com 403. Ação nova nasce
   fechada, como a rota nova nasce privada no ADR 0015. A lista das ações abertas fica fixa em
   `AccessKeyScopeTests` (2026-12-11, spec 023): abrir uma ação à chave exige mudar o teste.
3. **Chave ou recusa.** Um pedido com `Bearer vw_pat_` não usa cookie, renovação nem CSRF. Por
   isso ele é aceito só se a chave for válida e a ação estiver no escopo. Uma chave inválida dá 401
   em qualquer rota, inclusive nas públicas.
4. **No banco, dois papéis próprios.**
   - `velos_pat_resolver` resolve a chave antes de haver usuário (molde do `velos_lockout`).
   - `velos_pat_issuer` cria a chave, com a sessão viva conferida em `auth.sessions` (molde do
     `velos_account_closer`).
   - `authenticated` só lê as colunas sem o hash e só revoga.
   - Pelo Data API, um access token roubado não cria chave.
5. **Gerar pede a senha atual.** Vai pelo mesmo caminho do login (bloqueio, CAPTCHA), como em
   encerrar a conta: uma sessão roubada (XSS) não vira uma credencial de um ano.
6. **Validade obrigatória** (30, 90 ou 365 dias), no máximo 5 chaves ativas e 50 guardadas.
7. **Limites antes do banco.** São 120 tentativas por minuto por IP dentro do handler, porque o
   `UseRateLimiter` roda depois da autenticação. Em IPv6, o "IP" é o bloco /64. No máximo 16
   consultas ao banco ao mesmo tempo, somando todas as origens. Some-se a isso 60 por minuto por
   chave, encadeado ANTES do teto geral de 300 por minuto por pessoa: o pedido que a chave recusa
   não gasta o teto do navegador.
8. **Conta banida no Auth não entra pela chave**, como não entra pela senha. Revogar pelo Data API
   só aceita a data de agora ou de antes.

## Alternativas consideradas

| Alternativa | Por que não |
|---|---|
| Dar ao assistente a senha ou o refresh token do Supabase | Acesso total à conta, sem revogação separada e sem escopo |
| OAuth 2 com servidor de autorização (ou o OAuth do Supabase) | Muito maior que o caso de uso de uma pessoa e um assistente; fica para quando houver apps de terceiros |
| JWT próprio assinado pela API, sem tabela | Não dá para revogar um só antes de vencer, nem mostrar o último uso |
| Hash lento (Argon2/bcrypt) da chave | Serve para senha, que tem pouca entropia. Com 256 bits aleatórios, o SHA-256 já é irreversível, e o hash lento custaria CPU em cada request |
| Escopo por lista de caminhos num middleware (rascunho do Hermes) | Comparar texto de caminho é frágil (maiúsculas, barras, rotas novas); o atributo é decidido no endpoint |
| `authenticated` inserindo direto na tabela, com RLS | Com o Data API ligado, ou com uma injeção SQL num store, um access token de 1 h viraria uma chave de 1 ano |

## Consequências

- **Positivas:**
  - integração sem senha, revogável e com escopo;
  - nenhum código de negócio muda: os handlers e a RLS não sabem se veio cookie ou chave.
- **Negativas:**
  - cada request com chave faz uma consulta a mais ao banco, por índice único;
  - ação nova que o assistente precise usar exige marcar o atributo e atualizar a spec;
  - a pessoa que entra só com o Google precisa criar uma senha para gerar uma chave.
- **Riscos que ficam:**
  - Quem tem a chave lê o painel e lança movimentações até ela ser revogada ou vencer.
  - Editar e excluir **não** abrem para a chave (decidido em 2026-12-11): com injeção de prompt no
    assistente, apagar seria sem volta e sem registro de qual chave foi. Reabrir só com lixeira ou
    auditoria por chave.
  - "Sair de todos os dispositivos" e trocar a senha **não** revogam as chaves (como no GitHub). A
    tela diz isso.
