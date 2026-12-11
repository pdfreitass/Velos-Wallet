import { keepPreviousData, useQuery } from "@tanstack/react-query";

import { api } from "@/lib/api/client";

import type { Invoice } from "./types";

/**
 * A fatura de um cartão; `month` null = a aberta. A chave começa por "accounts": toda mutação de
 * dinheiro (invalidateMoney) já invalida "accounts", então a fatura se atualiza junto.
 */
export function useInvoice(accountId: string, month: string | null) {
  const params = month ? `?${new URLSearchParams({ month }).toString()}` : "";
  return useQuery({
    queryKey: ["accounts", accountId, "invoice", month],
    queryFn: ({ signal }) => api<Invoice>(`/api/accounts/${encodeURIComponent(accountId)}/invoice${params}`, { signal }),
    placeholderData: keepPreviousData,
  });
}
