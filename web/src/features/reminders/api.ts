import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { api } from "@/lib/api/client";

import { currentSubscription, type DeviceKeys } from "./push";

/** GET /api/reminders. `publicKey` nulo = servidor sem chave VAPID (lembretes indisponíveis). */
export type ReminderSettings = {
  enabled: boolean;
  time: string;
  devices: number;
  publicKey: string | null;
};

const remindersKey = ["reminders"] as const;

export function useReminderSettings() {
  return useQuery({
    queryKey: remindersKey,
    queryFn: ({ signal }) => api<ReminderSettings>("/api/reminders", { signal }),
  });
}

function useRemindersMutation<T>(request: (body: T) => Promise<unknown>) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: request,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: remindersKey }),
  });
}

export function useSaveReminderSettings() {
  return useRemindersMutation((body: { enabled: boolean; time: string }) =>
    api("/api/reminders", { method: "PUT", body }),
  );
}

export function useSaveDevice() {
  return useRemindersMutation((body: DeviceKeys) => api("/api/reminders/devices", { method: "PUT", body }));
}

export function useRemoveDevice() {
  return useRemindersMutation((endpoint: string) =>
    api("/api/reminders/devices", { method: "DELETE", body: { endpoint } }),
  );
}

export function useSendTestPush() {
  return useMutation({
    mutationFn: () => api<{ delivered: number }>("/api/reminders/test", { method: "POST" }),
  });
}

/** Tempo máximo que o "Sair" espera pelo servidor antes de sair mesmo assim. */
const RELEASE_TIMEOUT_MS = 3000;

/**
 * Ao sair (RN7): este aparelho deixa de receber os lembretes da conta. Primeiro cancela a inscrição
 * no navegador (local, não falha por rede); depois avisa o servidor. Se o servidor não responder,
 * o próximo envio leva 404/410 do serviço de push e o aparelho é apagado lá (RN8). Nunca impede a saída.
 */
export async function releaseThisDevice(): Promise<void> {
  try {
    const subscription = await currentSubscription();
    if (!subscription) return;
    const { endpoint } = subscription;
    await subscription.unsubscribe();
    await api("/api/reminders/devices", {
      method: "DELETE",
      body: { endpoint },
      signal: AbortSignal.timeout(RELEASE_TIMEOUT_MS),
    });
  } catch {
    // De propósito: sair tem de funcionar sempre; o RN8 limpa o que ficar no servidor.
  }
}
