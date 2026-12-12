import { formatCurrency } from "@/lib/utils/currency";

/**
 * Spec 024, RN7: a diferença de despesas com o período anterior, escrita em texto ("a mais" / "a
 * menos"), nunca só com cor. `period` completa a frase: "em novembro", "na semana anterior".
 */
export function expenseComparison(currentCents: number, previousCents: number, period: string): string {
  const difference = currentCents - previousCents;
  if (difference === 0) return `As mesmas despesas que ${period}.`;
  return `${formatCurrency(Math.abs(difference))} a ${difference > 0 ? "mais" : "menos"} de despesas que ${period}.`;
}
