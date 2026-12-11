# ADR 0029 — CAPTCHA opcional pelo Supabase e cookies com prefixo `__Host-`

- **Status:** Aceita
- **Data:** 2026-12-11
- **Etapa:** [Spec 021](../specs/021-endurecimento-seguranca/spec.md) (achados VW-02, VW-06, VW-23)

## Contexto

O cadastro, o reenvio e a recuperação de senha mandam e-mails, e o login testa senhas. Sem CAPTCHA,
um script abusa dos dois, inclusive chamando o GoTrue direto com a chave publicável (VW-06). Os
cookies de sessão não tinham prefixo: um subdomínio comprometido poderia plantar um cookie com o
mesmo nome (VW-23).

## Decisão

1. **CAPTCHA:**
   - Cloudflare Turnstile, conferido **pelo Supabase** (Auth → Bot Protection), não pela API;
   - a API só repassa o token em `gotrue_meta_security.captcha_token`, formato lido no código-fonte
     do `supabase/auth` (`internal/api/middleware.go`);
   - assim, chamar o GoTrue direto também exige o CAPTCHA, e a API não guarda o segredo do
     Turnstile.
2. **Opcional por configuração.** Sem `Captcha:TurnstileSiteKey`:
   - a tela não mostra o widget;
   - a CSP não abre `challenges.cloudflare.com`;
   - o front não carrega script de fora.

   Ligar segue a ordem da RN6 da spec: chave na VPS primeiro, Supabase depois.
3. **Script carregado dinamicamente**, sem pacote npm, no modo explícito documentado pela Cloudflare
   (`render=explicit`, `turnstile.render/reset/remove`).
4. **Cookies:**
   - prefixo `__Host-` (Secure, Path `/`, sem Domain) para os de Path `/`;
   - `__Secure-` para os de Path restrito (`velos_rt` e o ticket de senha, em `/api`);
   - na transição, a API lê o nome antigo, grava só o novo e apaga o antigo, então ninguém é
     deslogado pelo deploy.

## Alternativas consideradas

- **hCaptcha:** também suportado pelo GoTrue. O Turnstile não pede interação na maioria dos casos e
  não usa cookies de rastreio.
- **API conferindo o Turnstile:** exigiria guardar o segredo na VPS e deixaria o GoTrue direto
  desprotegido. Rejeitada.

## Consequências

- Ligar o CAPTCHA no Supabase antes de a chave estar na VPS **quebra o login**. A ordem está na spec,
  no `CaptchaSettings` e no tasks.
- Os testes E2E e as sondas precisam de uma chave de teste do Turnstile quando o CAPTCHA estiver
  ligado (a Cloudflare publica chaves que sempre passam).
- A leitura dos nomes antigos de cookie pode sair numa versão futura, depois que todas as sessões
  antigas vencerem.
