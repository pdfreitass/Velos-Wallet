import { useQuery } from "@tanstack/react-query";

import { api } from "@/lib/api/client";

import type { SubscriptionRadar } from "./types";

/**
 * Spec 027. A chave fica debaixo de "dashboard": o `invalidateMoney` (lançar, editar, apagar) já a
 * renova, sem mudar nada nele.
 */
export function useSubscriptionRadar() {
  return useQuery({
    queryKey: ["dashboard", "subscriptions"],
    queryFn: ({ signal }) => api<SubscriptionRadar>("/api/subscriptions", { signal }),
  });
}
