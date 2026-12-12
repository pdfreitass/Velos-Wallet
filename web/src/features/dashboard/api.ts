import { keepPreviousData, useQuery } from "@tanstack/react-query";

import { api } from "@/lib/api/client";

/** Gasto de uma categoria no mês. Sem `categoryId` = "Sem categoria" (RN4 da spec 005). */
export type CategorySpending = {
  categoryId: string | null;
  name: string | null;
  color: string | null;
  icon: string | null;
  amountCents: number;
};

/** O Início (spec 005). Todos os números vêm somados do banco (RN5). */
export type Dashboard = {
  month: string;
  accountCount: number;
  creditCardCount: number;
  /** Corrente, poupança e dinheiro; o cartão fica fora (RN1). Pode ser negativo. */
  totalBalanceCents: number;
  /** Positivo quando há dívida (RN2). */
  creditCardDebtCents: number;
  incomeCents: number;
  expenseCents: number;
  /** Receitas − despesas, calculado no banco (RN3). */
  netCents: number;
  categories: CategorySpending[];
  /**
   * Spec 024 (c), RN7: as despesas do mês anterior, para a comparação. Só em mês que já fechou e quando
   * o anterior teve lançamento; senão `null`.
   */
  previousMonth: { month: string; expenseCents: number } | null;
};

/** Invalidado por toda mutação de conta, categoria e transação (invalidateMoney). */
export function useDashboard(month: string) {
  return useQuery({
    queryKey: ["dashboard", month],
    queryFn: ({ signal }) => api<Dashboard>(`/api/dashboard?month=${encodeURIComponent(month)}`, { signal }),
    placeholderData: keepPreviousData,
  });
}

/** GET /api/dashboard/week (spec 024, parte c). Somado no banco, transferências fora. */
export type WeekSummary = {
  /** A segunda e o domingo da semana, "yyyy-MM-dd". */
  start: string;
  end: string;
  /** A semana de hoje: os números vão só até hoje. */
  isCurrentWeek: boolean;
  incomeCents: number;
  expenseCents: number;
  netCents: number;
  /** Teve receita ou despesa. */
  hasEntries: boolean;
  /** As 3 categorias com mais despesa, da maior para a menor. */
  categories: CategorySpending[];
  /** As despesas da semana anterior; `null` quando ela não teve lançamento (sem comparação). */
  previousExpenseCents: number | null;
};

/** Debaixo de ["dashboard"]: um lançamento novo (invalidateMoney) recarrega também a semana. */
export function useWeekSummary(start: string) {
  return useQuery({
    queryKey: ["dashboard", "week", start],
    queryFn: ({ signal }) => api<WeekSummary>(`/api/dashboard/week?start=${encodeURIComponent(start)}`, { signal }),
    placeholderData: keepPreviousData,
  });
}
