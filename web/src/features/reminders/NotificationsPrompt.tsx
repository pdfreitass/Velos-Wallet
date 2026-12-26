import { useEffect, useState } from "react";
import { BellRing } from "lucide-react";
import { useLocation } from "react-router";

import { FormAlert } from "@/components/shared/FormAlert";
import { Button } from "@/components/ui/button";
import { ROUTES } from "@/lib/auth/routes";

import { useReminderSettings, useSaveDevice } from "./api";
import { decidePrompt } from "./promptDecision";
import { currentEnvironment, currentSubscription, detectSupport, subscribe, toDeviceKeys } from "./push";

/** "Agora não" vale para este aparelho, para sempre (RN6 da spec 020). */
const DISMISSED_KEY = "velos:convite-notificacoes";

/** Quanto tempo a confirmação fica no lugar do cartão. */
const CONFIRMATION_MS = 4000;

type PromptState = "checking" | "ask" | "done" | "hidden";

/** Só no app instalado (no iPhone, a única forma de receber) e num navegador que recebe push. */
function isEligible(): boolean {
  const env = currentEnvironment();
  return env.isStandalone && detectSupport(env) === "supported";
}

function wasDismissed(): boolean {
  try {
    return localStorage.getItem(DISMISSED_KEY) !== null;
  } catch {
    return false;
  }
}

/**
 * O pedido de notificações ao abrir o app instalado (spec 020, RN6 e RN7), no Início. O iPhone só mostra
 * o pedido do sistema depois de um toque, então este cartão é esse toque. Se este aparelho já recebe,
 * regrava-o em nome de quem está logado (RN7) e não mostra nada.
 */
export function NotificationsPrompt() {
  const [eligible] = useState(isEligible);
  const [state, setState] = useState<PromptState>(() => (eligible ? "checking" : "hidden"));
  const [error, setError] = useState<string | null>(null);
  const { pathname } = useLocation();
  const settings = useReminderSettings({ enabled: eligible && state === "ask" });
  const saveDevice = useSaveDevice();
  const { mutate: resync } = saveDevice;

  useEffect(() => {
    if (!eligible) return;
    let active = true;
    void (async () => {
      const subscription = await currentSubscription().catch(() => null);
      if (!active) return;
      const decision = decidePrompt({
        eligible,
        hasSubscription: subscription !== null,
        permission: Notification.permission,
        dismissed: wasDismissed(),
      });
      if (decision === "resync" && subscription) resync(toDeviceKeys(subscription));
      setState(decision === "ask" ? "ask" : "hidden");
    })();
    return () => {
      active = false;
    };
  }, [eligible, resync]);

  useEffect(() => {
    if (state !== "done") return;
    const timer = window.setTimeout(() => setState("hidden"), CONFIRMATION_MS);
    return () => window.clearTimeout(timer);
  }, [state]);

  const publicKey = settings.data?.publicKey;
  // Só no Início (onde o app instalado abre): não empurra os formulários das outras telas.
  if (pathname !== ROUTES.home || state === "checking" || state === "hidden") return null;
  if (state === "ask" && !publicKey) return null;

  async function activate() {
    setError(null);
    // PRIMEIRO, ainda dentro do toque: o iPhone só mostra o pedido de permissão assim.
    const permission = await Notification.requestPermission();
    if (permission !== "granted") {
      setState("hidden");
      return;
    }
    try {
      const subscription = await subscribe(publicKey!);
      await saveDevice.mutateAsync(toDeviceKeys(subscription));
      setState("done");
    } catch {
      setError("Não foi possível ativar agora. Tente de novo ou use o link Notificações, na tela de Contas.");
    }
  }

  function dismiss() {
    try {
      localStorage.setItem(DISMISSED_KEY, new Date().toISOString());
    } catch {
      // Sem armazenamento (modo privado): o cartão volta na próxima abertura, e é só isso.
    }
    setState("hidden");
  }

  return (
    <div className="mx-auto mb-6 max-w-2xl lg:mx-0 lg:max-w-5xl">
      {/* A região que anuncia a confirmação existe desde o início: entrar já com o texto nem sempre é lido. */}
      <p role="status" className={state === "done" ? "flex items-center gap-3 rounded-xl border border-border bg-card p-4 font-medium" : "sr-only"}>
        {state === "done" ? (
          <>
            <BellRing className="size-5 shrink-0 text-primary" aria-hidden="true" />
            Pronto! As notificações estão ativas neste aparelho.
          </>
        ) : null}
      </p>
      {state === "ask" ? (
        <section aria-labelledby="convite-notificacoes" className="space-y-4 rounded-xl border border-border bg-card p-4">
          <div className="flex items-start gap-3">
            <span className="flex size-10 shrink-0 items-center justify-center rounded-full bg-primary/12 text-primary">
              <BellRing className="size-5" aria-hidden="true" />
            </span>
            <div className="space-y-1">
              <h2 id="convite-notificacoes" className="font-semibold">
                Quer receber os avisos do Velos?
              </h2>
              <p className="text-sm text-muted-foreground">
                Às 10h, o mercado (em dias úteis); às 15h, seus gastos do mês; às 21h, um lembrete para anotar
                os gastos do dia. Há outros, como os de metas, de limites e os resumos: você escolhe quais em
                Notificações, na tela Contas. Seus valores nunca aparecem na tela de bloqueio.
              </p>
            </div>
          </div>
          {error ? <FormAlert message={error} /> : null}
          <div className="flex flex-col gap-2 sm:flex-row">
            <Button className="h-11 px-5 text-base" onClick={() => void activate()} disabled={saveDevice.isPending}>
              <BellRing aria-hidden="true" />
              Ativar notificações
            </Button>
            <Button variant="ghost" className="h-11 px-5 text-base" onClick={dismiss}>
              Agora não
            </Button>
          </div>
        </section>
      ) : null}
    </div>
  );
}
