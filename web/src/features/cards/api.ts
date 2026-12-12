import { keepPreviousData, useQuery } from "@tanstack/react-query";

import { api } from "@/lib/api/client";

import type { Invoice, NextInvoice } from "./types";

/**
 * A fatura de um cartão; `month` null = a que a API escolhe (spec 025, RN8: a fechada a pagar ou a
 * aberta). A chave começa por "accounts": toda mutação de dinheiro (invalidateMoney) já invalida
 * "accounts", então a fatura se atualiza junto.
 */
export function useInvoice(accountId: string, month: string | null) {
  const params = month ? `?${new URLSearchParams({ month }).toString()}` : "";
  return useQuery({
    queryKey: ["accounts", accountId, "invoice", month],
    queryFn: ({ signal }) => api<Invoice>(`/api/accounts/${encodeURIComponent(accountId)}/invoice${params}`, { signal }),
    placeholderData: keepPreviousData,
  });
}

/**
 * O bloco "Faturas" do Início (spec 023). A chave começa por "dashboard": as mutações de transação
 * (invalidateMoney) e de conta já a invalidam, então o bloco se atualiza sem recarregar (CA6).
 */
export function useNextInvoices() {
  return useQuery({
    queryKey: ["dashboard", "invoices"],
    queryFn: ({ signal }) => api<NextInvoice[]>("/api/dashboard/invoices", { signal }),
  });
}
