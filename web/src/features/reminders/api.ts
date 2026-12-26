import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { api } from "@/lib/api/client";
import type { ReminderSettingsValues } from "@/lib/validations/reminders";

import { currentSubscription, type DeviceKeys } from "./push";

/** GET /api/reminders. `publicKey` nulo = servidor sem chave VAPID (notificações indisponíveis). */
export type ReminderSettings = {
  /** "Anotar os gastos do dia" (spec 018). */
  enabled: boolean;
  time: string;
  /** Spec 020: 15h e 10h. */
  monthEnabled: boolean;
  marketEnabled: boolean;
  /** Spec 024: o alerta de gasto acima da média. */
  spendingEnabled: boolean;
  /** Spec 024: os avisos de meta, ao meio-dia. */
  goalEnabled: boolean;
  /** Spec 024: os resumos da semana (segunda) e do mês (dia 1), às 8h. */
  weekSummaryEnabled: boolean;
  monthSummaryEnabled: boolean;
  /** Spec 029: os avisos de limite por categoria, das 18h às 20h. */
  limitEnabled: boolean;
  devices: number;
  publicKey: string | null;
};

const remindersKey = ["reminders"] as const;

/** `enabled: false` não pede nada (o cartão de ativação só pergunta quando pode aparecer). */
export function useReminderSettings({ enabled = true }: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: remindersKey,
    queryFn: ({ signal }) => api<ReminderSettings>("/api/reminders", { signal }),
    enabled,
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
  return useRemindersMutation((body: ReminderSettingsValues) => api("/api/reminders", { method: "PUT", body }));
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

/**
 * Ao encerrar a conta (spec 014): o servidor já apagou as inscrições, e a sessão já não existe.
 * Só o navegador deixa de esperar notificações; não há chamada à API (daria 401).
 */
export async function forgetThisDevice(): Promise<void> {
  try {
    await (await currentSubscription())?.unsubscribe();
  } catch {
    // De propósito: a conta já foi encerrada no servidor.
  }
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
