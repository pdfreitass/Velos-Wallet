import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { api } from "@/lib/api/client";

import type { DeviceKeys } from "./push";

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
