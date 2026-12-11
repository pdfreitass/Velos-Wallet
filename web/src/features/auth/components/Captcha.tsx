import { useEffect, useRef, useState } from "react";

import { Button } from "@/components/ui/button";
import { loadTurnstile, type CaptchaState } from "@/features/auth/captcha";

type Problem = "load" | "challenge" | null;

const MESSAGES: Record<Exclude<Problem, null>, string> = {
  load: "Não foi possível carregar a verificação anti-robô. Confira sua internet.",
  challenge: "A verificação anti-robô falhou.",
};

/** O widget em si. Sem chave pública, não desenha nada. */
export function CaptchaWidget({ captcha }: { captcha: CaptchaState }) {
  const { siteKey, onToken, resetSignal } = captcha;
  const container = useRef<HTMLDivElement>(null);
  const widgetId = useRef<string | null>(null);
  const [problem, setProblem] = useState<Problem>(null);
  // Muda a cada "Tentar de novo" depois de o script não carregar: refaz o efeito do zero.
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    if (siteKey === null) return undefined;
    let cancelled = false;
    loadTurnstile()
      .then((turnstile) => {
        if (cancelled || container.current === null) return;
        widgetId.current = turnstile.render(container.current, {
          sitekey: siteKey,
          callback: (token) => {
            setProblem(null);
            onToken(token);
          },
          "expired-callback": () => onToken(null),
          "error-callback": () => {
            onToken(null);
            setProblem("challenge");
          },
        });
      })
      .catch(() => {
        if (!cancelled) setProblem("load");
      });

    return () => {
      cancelled = true;
      if (widgetId.current !== null) window.turnstile?.remove(widgetId.current);
      widgetId.current = null;
    };
  }, [siteKey, onToken, attempt]);

  useEffect(() => {
    if (resetSignal > 0 && widgetId.current !== null) window.turnstile?.reset(widgetId.current);
  }, [resetSignal]);

  if (siteKey === null) return null;

  function retry() {
    setProblem(null);
    if (widgetId.current !== null) window.turnstile?.reset(widgetId.current);
    else setAttempt((value) => value + 1);
  }

  return (
    <div className="space-y-2">
      <div ref={container} />
      {problem ? (
        <div role="alert" className="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-destructive">
          <span>{MESSAGES[problem]}</span>
          <Button type="button" variant="outline" size="sm" onClick={retry}>
            Tentar de novo
          </Button>
        </div>
      ) : null}
    </div>
  );
}
