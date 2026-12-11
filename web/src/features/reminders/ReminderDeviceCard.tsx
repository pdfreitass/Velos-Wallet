import { useEffect, useState } from "react";
import { BellOff, BellRing, Send, Share } from "lucide-react";

import { FormAlert } from "@/components/shared/FormAlert";
import { Button } from "@/components/ui/button";
import { ApiError } from "@/lib/api/client";

import { useRemoveDevice, useSaveDevice, useSendTestPush } from "./api";
import { currentEnvironment, currentSubscription, detectSupport, subscribe, toDeviceKeys } from "./push";

type DeviceState = "checking" | "off" | "on" | "denied";

const card = "space-y-4 rounded-xl border border-border bg-card p-5";

function errorMessage(error: unknown): string {
  if (error instanceof ApiError) return error.message;
  return "Não foi possível ativar as notificações neste aparelho. Tente de novo.";
}

/**
 * "Este aparelho" (spec 018): ativar, testar e desativar as notificações NESTE navegador. Ao abrir,
 * uma inscrição que já existe é reenviada ao servidor (idempotente): se o servidor a tinha apagado
 * (aparelho expirado ou outra conta no mesmo navegador), volta a ficar certo sem ninguém perceber.
 */
export function ReminderDeviceCard({ publicKey }: { publicKey: string }) {
  const [support] = useState(() => detectSupport(currentEnvironment()));
  const [state, setState] = useState<DeviceState>("checking");
  const [error, setError] = useState<string | null>(null);
  const saveDevice = useSaveDevice();
  const removeDevice = useRemoveDevice();
  const sendTest = useSendTestPush();
  const { mutate: resync } = saveDevice;

  useEffect(() => {
    if (support !== "supported") return;
    let active = true;
    void (async () => {
      const subscription = await currentSubscription().catch(() => null);
      if (!active) return;
      if (Notification.permission === "denied") setState("denied");
      else if (subscription) {
        setState("on");
        // Se o servidor recusar, a tela não pode dizer que este aparelho recebe.
        resync(toDeviceKeys(subscription), { onError: () => setState("off") });
      } else setState("off");
    })();
    return () => {
      active = false;
    };
  }, [support, resync]);

  async function activate() {
    setError(null);
    // PRIMEIRO, ainda dentro do toque: o iPhone só mostra o pedido de permissão assim.
    const permission = await Notification.requestPermission();
    if (permission !== "granted") {
      setState(permission === "denied" ? "denied" : "off");
      return;
    }
    try {
      const subscription = await subscribe(publicKey);
      await saveDevice.mutateAsync(toDeviceKeys(subscription));
      setState("on");
    } catch (caught) {
      setError(errorMessage(caught));
    }
  }

  async function deactivate() {
    setError(null);
    try {
      const subscription = await currentSubscription();
      if (subscription) {
        const { endpoint } = subscription;
        await subscription.unsubscribe();
        await removeDevice.mutateAsync(endpoint);
      }
      setState("off");
    } catch (caught) {
      setError(errorMessage(caught));
    }
  }

  if (support === "ios-needs-install") {
    return (
      <section aria-labelledby="aparelho" className={card}>
        <h2 id="aparelho" className="text-lg font-semibold">Este aparelho</h2>
        <p className="text-muted-foreground">
          No iPhone, as notificações só funcionam com o Velos instalado. Toque em{" "}
          <Share className="inline size-4 align-text-bottom" aria-label="Compartilhar" /> e depois em{" "}
          <strong className="font-medium text-foreground">Adicionar à Tela de Início</strong>. Depois abra o Velos
          pelo ícone e volte aqui.
        </p>
      </section>
    );
  }

  if (support === "unsupported") {
    return (
      <section aria-labelledby="aparelho" className={card}>
        <h2 id="aparelho" className="text-lg font-semibold">Este aparelho</h2>
        <p className="text-muted-foreground">Este navegador não recebe notificações.</p>
      </section>
    );
  }

  const busy = saveDevice.isPending || removeDevice.isPending;

  return (
    <section aria-labelledby="aparelho" className={card}>
      <div className="flex items-start gap-3">
        <span
          className={`flex size-10 shrink-0 items-center justify-center rounded-full ${state === "on" ? "bg-primary/12 text-primary" : "bg-muted text-muted-foreground"}`}
        >
          {state === "on" ? <BellRing className="size-5" aria-hidden="true" /> : <BellOff className="size-5" aria-hidden="true" />}
        </span>
        <div className="space-y-1">
          <h2 id="aparelho" className="text-lg font-semibold">Este aparelho</h2>
          <p className="text-muted-foreground" aria-live="polite">
            {state === "checking" && "Verificando…"}
            {state === "on" && "Este aparelho recebe as notificações."}
            {state === "off" && "Este aparelho ainda não recebe as notificações."}
            {state === "denied" &&
              "As notificações estão bloqueadas para o Velos. Libere nos ajustes do aparelho (Notificações › Velos Wallet) e volte aqui."}
          </p>
        </div>
      </div>

      {error ? <FormAlert message={error} /> : null}
      {sendTest.isSuccess ? (
        <p role="status" className="text-sm text-muted-foreground">
          Notificação de teste enviada. Deve chegar em alguns segundos.
        </p>
      ) : null}
      {sendTest.isError ? <FormAlert message={errorMessage(sendTest.error)} /> : null}

      <div className="flex flex-col gap-2 sm:flex-row">
        {state === "off" ? (
          <Button className="h-11 px-5 text-base" onClick={() => void activate()} disabled={busy}>
            <BellRing aria-hidden="true" />
            Ativar neste aparelho
          </Button>
        ) : null}
        {state === "on" ? (
          <>
            <Button className="h-11 px-5 text-base" onClick={() => sendTest.mutate()} disabled={sendTest.isPending}>
              <Send aria-hidden="true" />
              {sendTest.isPending ? "Enviando…" : "Enviar teste"}
            </Button>
            <Button variant="outline" className="h-11 px-5 text-base" onClick={() => void deactivate()} disabled={busy}>
              <BellOff aria-hidden="true" />
              Desativar neste aparelho
            </Button>
          </>
        ) : null}
      </div>
    </section>
  );
}
