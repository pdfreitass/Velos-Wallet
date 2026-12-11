import { useCallback, useState } from "react";
import { useQuery } from "@tanstack/react-query";

import { api } from "@/lib/api/client";

/**
 * CAPTCHA do login, cadastro, reenvio e recuperação (spec 021, achado VW-02), com o Cloudflare
 * Turnstile. Quem confere o token é o Supabase, com o segredo guardado no painel dele; a API só
 * repassa. A chave pública vem da API (`GET /api/auth/captcha`): sem ela, o CAPTCHA fica desligado
 * e as telas funcionam como antes — nenhum script de fora é carregado e a CSP nem o permitiria.
 *
 * Uso da API do Turnstile conforme a documentação oficial ("Client-side rendering", modo
 * explícito): `api.js?render=explicit&onload=…`, `turnstile.render`, `turnstile.reset` e
 * `turnstile.remove`.
 */

const SCRIPT_URL = "https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit&onload=__velosTurnstileLoaded";

type TurnstileOptions = {
  sitekey: string;
  callback: (token: string) => void;
  "expired-callback": () => void;
  "error-callback": () => void;
};

type Turnstile = {
  render: (container: HTMLElement, options: TurnstileOptions) => string;
  reset: (widgetId: string) => void;
  remove: (widgetId: string) => void;
};

declare global {
  interface Window {
    turnstile?: Turnstile;
    __velosTurnstileLoaded?: () => void;
  }
}

let loading: Promise<Turnstile> | null = null;

/** Rede pendurada não pode deixar o botão travado sem explicação. */
const LOAD_TIMEOUT_MS = 15_000;

/**
 * Carrega o script uma vez só, no primeiro formulário que precisar dele. Qualquer falha esquece a
 * tentativa (e o `<script>`), para que "Tentar de novo" carregue do zero.
 */
export function loadTurnstile(): Promise<Turnstile> {
  if (window.turnstile) return Promise.resolve(window.turnstile);
  loading ??= new Promise<Turnstile>((resolve, reject) => {
    const script = document.createElement("script");
    const fail = (reason: string) => {
      window.clearTimeout(timer);
      loading = null;
      script.remove();
      reject(new Error(reason));
    };
    const timer = window.setTimeout(() => fail("turnstile_timeout"), LOAD_TIMEOUT_MS);
    window.__velosTurnstileLoaded = () => {
      if (!window.turnstile) {
        fail("turnstile_missing");
        return;
      }
      window.clearTimeout(timer);
      resolve(window.turnstile);
    };
    script.src = SCRIPT_URL;
    script.async = true;
    script.onerror = () => fail("turnstile_unavailable");
    document.head.appendChild(script);
  });
  return loading;
}

type CaptchaConfig = { siteKey: string | null };

export type CaptchaState = {
  /** Chave pública do widget; `null` = CAPTCHA desligado. */
  siteKey: string | null;
  /** O token resolvido, para ir no corpo do envio. */
  token: string | null;
  /** Envio liberado: configuração já lida, e CAPTCHA desligado ou já resolvido. */
  ready: boolean;
  onToken: (token: string | null) => void;
  /** O token vale uma vez só: depois de cada envio, o widget pede outro. */
  reset: () => void;
  resetSignal: number;
};

export function useCaptcha(): CaptchaState {
  const { data, isPending } = useQuery({
    queryKey: ["auth", "captcha"],
    queryFn: ({ signal }) => api<CaptchaConfig>("/api/auth/captcha", { signal }),
    staleTime: Infinity,
    retry: false,
  });
  // Enquanto a configuração não chega, o envio espera: senão o primeiro toque iria sem token e,
  // no login, ainda gastaria uma das tentativas do bloqueio. Se a API falhar, segue sem widget:
  // se o Supabase exigir o CAPTCHA, ele mesmo recusa, e a tela mostra o "captcha_failed".
  const siteKey = data?.siteKey ?? null;
  const [token, setToken] = useState<string | null>(null);
  const [resetSignal, setResetSignal] = useState(0);
  const reset = useCallback(() => {
    setToken(null);
    setResetSignal((value) => value + 1);
  }, []);

  const ready = !isPending && (siteKey === null || token !== null);
  return { siteKey, token, ready, onToken: setToken, reset, resetSignal };
}
