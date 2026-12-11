# Spec 021 — Endurecimento de segurança (correção da auditoria de 2026-12-11)

> **O QUE** foi corrigido e **como saber que está pronto.** O como vai no [plan.md](plan.md).

- **Etapa do roadmap:** pós-MVP, antes da divulgação.
- **Status:** Em implementação. Aprovada pelo Pedro em 2026-12-11 ("pode corrigir tudo dessa
  auditoria… deixa ele 100%").
- **Data:** 2026-12-11
- **Origem:** a auditoria `AUDITORIA_SEGURANCA_VELOS_2026-12-11.md` (achados **VW-01 a VW-43**) e o
  plano `PLANO_CORRECAO_VELOS.md`, ambos guardados fora do repositório, na pasta
  "Auditoria Velos Wallet".

## Problema

A auditoria encontrou 43 pontos: 1 crítico, 5 altos, 9 médios, 14 baixos e 14 informativos. Os mais
graves:
- backup do banco com tokens de sessão num artefato público;
- função de bloqueio de login chamável por qualquer um com a chave publicável;
- porta de outro serviço da VPS aberta para a internet;
- "Sair" que não revogava a sessão quando o token de acesso já tinha vencido.

O Velos guarda a vida financeira de pessoas. A [VISAO](../../VISAO.md) depende de confiança.

## Decisões do Pedro (2026-12-11)

| Pergunta | Resposta |
|---|---|
| Porta 32768 (container `hermes-agent`, modelo da Hostinger, fora do Velos) | Fechar para a internet; o container continua rodando e é acessado por túnel SSH |
| Reinício da VPS | Atualizar agora e reiniciar às 04:00 (derruba todos os projetos da VPS por ~2 minutos) |
| SSH | Só `X11Forwarding no` e `MaxAuthTries 3`; o root continua entrando por chave |
| O que não tem volta | **Autorizado:** apagar as 6 cópias antigas do `.env` do Velos na VPS. **Não autorizado (fica com o Pedro):** apagar os artefatos públicos de backup, tirar a chave da Anthropic do `.env`, encerrar todas as sessões |

## Regras

- **RN1.** O banco é a última barreira. Toda regra de negócio que protege dado também vive no
  Postgres (CHECK, trigger, grant), não só na API.
- **RN2.** Nenhum papel tem mais privilégio do que usa: `anon` não executa nada,
  `authenticated` não tem TRUNCATE/REFERENCES/TRIGGER, e a função do bloqueio só corre como
  `velos_lockout`.
- **RN3.** Erro de dado do cliente é 4xx com mensagem nossa, nunca 503 nem texto do Postgres.
- **RN4.** Repetir um envio (rede ruim, toque duplo) não duplica o lançamento.
- **RN5.** "Sair" revoga a sessão no Supabase sempre que houver um token de renovação, mesmo com o de
  acesso vencido.
- **RN6.** O CAPTCHA é opcional e desligado por padrão. Ligar exige três passos, nesta ordem:
  1. criar o widget no Turnstile;
  2. pôr a chave pública na VPS;
  3. ligar o CAPTCHA no painel do Supabase.

  Desligar é a ordem inversa. Fora dessa ordem, o login quebra.
- **RN7.** Nada desta spec escreve em produção para testar. Os testes de banco rodam num Postgres
  local ([ADR 0027](../../adr/0027-postgres-local-para-testes-de-banco.md)).
- **RN8.** Um CAPTCHA recusado no login **não** conta como tentativa. A tentativa continua reservada
  antes de chamar o Supabase ([ADR 0014](../../adr/0014-bloqueio-de-tentativas-de-login.md)), mas
  volta (`release_login_attempt`) quando o GoTrue responde `captcha_failed`: ele confere o CAPTCHA
  antes da senha, então nenhuma senha foi testada. Sem isso, cinco pedidos com token falso
  bloqueariam o e-mail de qualquer pessoa (revisão de segurança). Só o `velos_lockout` executa a
  devolução.
- **RN9.** A `Idempotency-Key` vale para o formulário aberto. A mesma chave com o mesmo lançamento
  (conta, tipo, valor e data) devolve o que já foi gravado. Com outro conteúdo, responde 409
  `idempotency_mismatch`, e a pessoa recarrega e confere: não se devolve o lançamento antigo como se
  fosse o novo.

## O que foi feito com cada achado

Legenda:
- ✅ corrigido;
- 🟡 corrigido em parte, e o resto depende do Pedro;
- 👤 só o Pedro pode fazer (painel, DNS, senha);
- 📘 aceito por desenho, documentado.

| Achado | Destino | Onde |
|---|---|---|
| VW-01 Backup público com tokens | 🟡 | Workflow novo pronto para um repositório **privado**, cifrado com chave pública e sem as tabelas de sessão. Até ele ser validado, o público continua, endurecido (sem as tabelas de sessão, `verify-full`), para não ficar sem backup. Gerar a chave, trocar a senha do `postgres` e apagar os artefatos antigos é do Pedro (P7, P8) |
| VW-02 Sem CAPTCHA, sem checagem de senha vazada, sem MFA | 🟡 | CAPTCHA Turnstile pronto no código e desligado até a RN6. Senha vazada é opção do painel. MFA fica para uma spec própria |
| VW-03 `reserve_login_attempt` para `anon` | ✅ | `0020_bloqueio_sem_anon.sql`: papel `velos_lockout` |
| VW-04 Porta 32768 aberta | ✅ | Regra na chain `DOCKER-USER` da VPS, persistida |
| VW-05 Sair sem revogar; sessão sem prazo | 🟡 | Sair renova e revoga (RN5). O prazo máximo de sessão é opção paga do painel |
| VW-06 Cadastro e reenvio direto no GoTrue | 🟡 | CAPTCHA (RN6) e limites do Auth no painel |
| VW-07 Banco sem limites superiores | ✅ | `0022_limites_e_regras_no_banco.sql` |
| VW-08 Sem cotas nem paginação | ✅ | `0023_cotas_por_usuario.sql`. As listas de contas e categorias ficam limitadas pelas cotas (50 e 200) |
| VW-09 `reminder_settings` apagável | ✅ | `0022`: sem DELETE para `authenticated` |
| VW-10 Actions sem SHA | ✅ | Actions fixadas por SHA; só ações permitidas no repositório |
| VW-11 VPS desatualizada | ✅ | Atualizada, reinício às 04:00, `unattended-upgrades` com reinício automático às 04:00 |
| VW-12 Sem DMARC/SPF | 👤 | DNS no Registro.br |
| VW-13 Host do push não conferido no banco | ✅ | `0022`: CHECK com os hosts dos serviços de push |
| VW-14 Privilégios padrão amplos | ✅ | `0021_privilegios_minimos.sql` |
| VW-15 Regras só na API | ✅ | `0022`: tipo da conta imutável, parcela só em cartão |
| VW-16 Importação lê tudo antes do limite | ✅ | Para na linha 501; 10 importações por minuto por pessoa |
| VW-17 Estouro de decimal | ✅ | Valor acima de R$ 1 trilhão é linha inválida |
| VW-18 Erro de dado vira 503 | ✅ | Classe 22 vira 400, 23505 vira 409 e 54000 vira 409 `limit_reached` (RN3) |
| VW-19 Sem idempotência | ✅ | `Idempotency-Key` no `POST /api/transactions` (RN4) |
| VW-20 Sem limite global de corpo | ✅ | Kestrel 64 KB e Caddy `request_body` |
| VW-21 Verifier PKCE apagado em qualquer GET | ✅ | Só uma troca certa o consome; link com erro ou código falso não interrompe o fluxo |
| VW-22 Renovação concorrente | ✅ | `RefreshCoalescer`: uma renovação por token a cada 10 s |
| VW-23 Cookies sem prefixo | ✅ | `__Host-` e `__Secure-`. Na transição, só o refresh antigo é lido (até 2027-01-11, T11); o access token antigo nunca |
| VW-24 Cabeçalhos, HSTS curto, banner | ✅ | Permissions-Policy, COOP, CORP, HSTS de 1 ano, sem `Server` |
| VW-25 Job de backup | 🟡 | Actions por SHA, `verify-full` e sem tabelas de sessão já no público. Chave pública e repositório privado dependem da chave do Pedro (P7) |
| VW-26 Container | ✅ | `cap_drop: ALL`, `no-new-privileges`, `pids_limit`, raiz só leitura |
| VW-27 Segredos sobrando na VPS | 🟡 | As 6 cópias antigas do `.env` foram apagadas. A chave da Anthropic fica com o Pedro |
| VW-28 SSH | ✅ | `X11Forwarding no`, `MaxAuthTries 3` |
| VW-29 Governança do repositório e do deploy | ✅ | Regra `main protegido` (sem apagar nem force-push, PR obrigatório, CI de API, front e banco), só Actions do GitHub, alertas de dependência, CodeQL, `SECURITY.md` |
| VW-30 Logs e alertas | 🟡 | Ver o [plan.md](plan.md). A retenção externa precisa de um serviço escolhido pelo Pedro |
| VW-31 Chave publicável no repositório | 📘 | Pública por desenho; não dá acesso com o Data API desligado |
| VW-32 `velos_api` como chave-mestra | 📘 | Mitigado pela RN2 e pelos papéis por transação; documentado no ARQUITETURA |
| VW-33 Tomada de endpoint de push | ✅ | `0022`: `save_push_subscription` não toma o endpoint de outra pessoa |
| VW-34 Ticket de troca de senha por 15 min | ✅ | 5 minutos |
| VW-35 Reset não encerra outras sessões | 📘 | O GoTrue já faz isso: `UpdatePassword` chama `LogoutAllExceptMe` (conferido no código-fonte do supabase/auth) |
| VW-36 Enumeração por tempo | 👤 | Medir exige um ambiente de staging com GoTrue; as mensagens já são neutras |
| VW-37 ClockSkew, cabeçalhos no 500, `/ready` | ✅ | ClockSkew de 30 s; cabeçalhos em toda resposta; `/ready` consulta o banco no máximo a cada 10 s |
| VW-38 Identificadores pessoais no repositório | ✅ | Commits com o e-mail `noreply` do GitHub; não se reescreve o histórico |
| VW-39 Chaves do Data Protection sem cifra | 📘 | Aceito pela auditoria; arquivo com modo 600 no volume |
| VW-40 LGPD | 🟡 | [Spec 014](../014-lgpd-privacidade-e-termos/spec.md) no código: `/privacidade`, `/termos` e `/perfil` (corrigir, baixar, encerrar a conta). Falta o Pedro: a caixa `privacidade@` (o domínio não tem MX) e o *Branding* do Google |
| VW-41 Testes escrevem em produção | ✅ | `DatabaseFact` só roda contra `localhost`; banco local em `scripts/test-db.ps1` (RN7) |
| VW-42 `pg_stat_statements` | 👤 | O Pedro roda `pg_stat_statements_reset()` depois de trocar a senha do postgres |
| VW-43 Diversos | ✅ | `security.txt`, `robots.txt`, índices de FK, *single-flight* nos indicadores e os alertas do Remotion corrigidos. Triagem dos 20 PRs do Dependabot em 2026-12-11, numa PR só (ver o [CHANGELOG](../../CHANGELOG.md)): entram os patches e minors do front e do .NET (10.0.16), o coverlet 10, o `@hookform/resolvers` 7, as três actions novas (ainda por SHA) e dois patches do vídeo. Ficam de fora o TypeScript 7 (o typescript-eslint ainda não o aceita e o lint para) e o `@types/node` 26 (o runtime é Node 24; o `dependabot.yml` passou a ignorar essa major). Outros 5 do Remotion já estavam cobertos pelo `a381165` |

## Critérios de aceite

- **CA1.** `dotnet build`/`test` e o `web` (typecheck, lint, test, build) passam. Os testes de banco
  passam no Postgres local com todas as migrations.
- **CA2.** Em produção, depois do deploy:
  - login, cadastro e sair funcionam;
  - as respostas trazem os cabeçalhos novos e nenhum `Server`;
  - um corpo acima de 64 KB é recusado.
- **CA3.** `anon` não executa nenhuma função do schema `public` (teste de catálogo).
- **CA4.** De fora da VPS, a porta 32768 não responde.
- **CA5.** Cada achado tem um destino nesta tabela, e o que é do Pedro está listado no fim do
  [tasks.md](tasks.md).
