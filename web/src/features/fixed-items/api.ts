import { useMutation, useQuery, useQueryClient, type QueryClient } from "@tanstack/react-query";

import { invalidateMoney } from "@/features/transactions/api";
import { api, ApiError } from "@/lib/api/client";
import type { FixedItemFormValues, SettleFormValues } from "@/lib/validations/fixed-items";

import type { FixedItem, FixedItemCandidate, FixedItemInMonth, FixedMonth } from "./types";

/** A tela e o Início usam a mesma query. O `invalidateMoney` (lançar, editar, apagar) também a renova. */
const fixedKey = ["fixed-items"] as const;
const monthKey = [...fixedKey, "month"] as const;
const itemKey = (id: string) => [...fixedKey, "item", id] as const;
const itemPath = (id: string) => `/api/fixed-items/${encodeURIComponent(id)}`;

type InMonth = Pick<FixedItemInMonth, "id" | "month">;
const monthPath = ({ id, month }: InMonth) => `${itemPath(id)}/months/${encodeURIComponent(month)}`;

export function useFixedMonth() {
  return useQuery({
    queryKey: monthKey,
    queryFn: ({ signal }) => api<FixedMonth>("/api/fixed-items", { signal }),
  });
}

export function useFixedItem(id: string) {
  return useQuery({
    queryKey: itemKey(id),
    queryFn: ({ signal }) => api<FixedItem>(itemPath(id), { signal }),
  });
}

/** Os lançamentos que podem ser o deste mês (RN6). Só busca com o diálogo aberto. */
export function useFixedCandidates(item: InMonth, enabled: boolean) {
  return useQuery({
    queryKey: [...fixedKey, "candidates", item.id, item.month],
    queryFn: ({ signal }) => api<FixedItemCandidate[]>(`${monthPath(item)}/candidates`, { signal }),
    enabled,
  });
}

/** `startsOn` só ao cadastrar (RN3). */
export type SaveFixedItemRequest = Omit<FixedItemFormValues, "categoryId"> & { categoryId: string | null; startsOn?: string };

export function useCreateFixedItem() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: SaveFixedItemRequest) => api<{ id: string }>("/api/fixed-items", { method: "POST", body }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: fixedKey }),
  });
}

export function useUpdateFixedItem(id: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: SaveFixedItemRequest) => api(itemPath(id), { method: "PUT", body }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: fixedKey }),
  });
}

export function usePauseFixedItem(id: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (paused: boolean) => api(`${itemPath(id)}/paused`, { method: "PUT", body: { paused } }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: fixedKey }),
  });
}

/** A excluída sai do cache sem ser buscada de novo (daria 404 com a tela ainda aberta, L29). */
export function useDeleteFixedItem(id: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => api(itemPath(id), { method: "DELETE" }),
    onSuccess: () => {
      queryClient.removeQueries({ queryKey: itemKey(id) });
      return queryClient.invalidateQueries({ queryKey: monthKey });
    },
  });
}

/** "Paguei" / "Recebi" (RN5): cria um lançamento, por isso renova também saldos e totais. */
export function useSettleFixedItem(item: InMonth) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: SettleFormValues) => api(`${monthPath(item)}/payment`, { method: "POST", body }),
    onSuccess: () => invalidateMoney(queryClient),
    onError: (error) => refreshIfStale(queryClient, error),
  });
}

/** `link` = "Já lancei" (RN6); `skip` = pular o mês; `undo` = voltar a "falta" (o lançamento fica). */
export type FixedMonthAction = { kind: "link"; transactionId: string } | { kind: "skip" } | { kind: "undo" };

export function useChangeFixedMonth(item: InMonth) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (action: FixedMonthAction) => {
      const path = monthPath(item);
      if (action.kind === "undo") return api(path, { method: "DELETE" });
      if (action.kind === "skip") return api(`${path}/skipped`, { method: "PUT" });
      return api(`${path}/transaction`, { method: "PUT", body: { transactionId: action.transactionId } });
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: fixedKey }),
    onError: (error) => refreshIfStale(queryClient, error),
  });
}

/** 404 e 409: outra aba ou outro aparelho mudou antes (RN7). `month`: o mês virou com a tela aberta. */
function refreshIfStale(queryClient: QueryClient, error: unknown) {
  if (!(error instanceof ApiError)) return;
  if (error.status === 404 || error.status === 409 || error.fieldErrors.month) void invalidateMoney(queryClient);
}
