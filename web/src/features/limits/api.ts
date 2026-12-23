import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { api, ApiError } from "@/lib/api/client";

import type { MonthLimits } from "./types";

/** A tela Limites e o Início usam a mesma query. O `invalidateMoney` (lançar, editar, apagar) também a renova. */
const limitsKey = ["limits"] as const;

export function useMonthLimits() {
  return useQuery({
    queryKey: limitsKey,
    queryFn: ({ signal }) => api<MonthLimits>("/api/limits", { signal }),
  });
}

/** Com um valor, grava o limite; com `null`, tira-o. */
export function useSaveLimit(categoryId: string) {
  const queryClient = useQueryClient();
  const path = `/api/categories/${encodeURIComponent(categoryId)}/limit`;
  return useMutation({
    mutationFn: (limitCents: number | null) =>
      limitCents === null ? api(path, { method: "DELETE" }) : api(path, { method: "PUT", body: { limitCents } }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: limitsKey }),
    // 404: a categoria foi excluída em outra aba. A lista nova já vem sem ela.
    onError: (error) => {
      if (error instanceof ApiError && error.status === 404) void queryClient.invalidateQueries({ queryKey: limitsKey });
    },
  });
}
