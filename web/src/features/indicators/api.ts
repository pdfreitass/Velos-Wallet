import { useQuery } from "@tanstack/react-query";

import { api } from "@/lib/api/client";

/** Spec 019. A API devolve só os que vieram do Banco Central, sempre nesta ordem. */
export type IndicatorKind = "selic" | "cdi" | "ipca12m" | "dollar";

export type Indicator = {
  kind: IndicatorKind;
  value: number;
  /** `yyyy-MM-dd`. No IPCA, o 1.º dia do mês de referência. */
  referenceDate: string;
};

/** A API guarda os valores por uma hora; aqui, meia hora basta para não pedir a cada visita ao Início. */
const STALE_MS = 30 * 60 * 1000;

export function useIndicators() {
  return useQuery({
    queryKey: ["indicators"],
    queryFn: ({ signal }) => api<{ items: Indicator[] }>("/api/indicators", { signal }),
    staleTime: STALE_MS,
  });
}
