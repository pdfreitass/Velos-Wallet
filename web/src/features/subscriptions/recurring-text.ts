import { formatDayMonth } from "@/lib/utils/date";

import type { SubscriptionItem } from "./types";

/** "Em 4 dos últimos 6 meses"; quando apareceu em todos, "Nos últimos 6 meses, todo mês". */
export function monthsText(item: Pick<SubscriptionItem, "months">, windowMonths: number): string {
  return item.months >= windowMonths
    ? `Nos últimos ${windowMonths} meses, todo mês`
    : `Em ${item.months} dos últimos ${windowMonths} meses`;
}

/** RN4: a próxima cobrança prevista, ou que ela já passou e não foi lançada. */
export function nextChargeText(item: Pick<SubscriptionItem, "nextChargeDate" | "isLate">): string {
  const day = formatDayMonth(item.nextChargeDate);
  return item.isLate ? `Prevista para ${day}, ainda não lançada` : `Próxima por volta de ${day}`;
}

/** O título dos totais: eles somam todas as sugestões, e a lista mostra no máximo as 50 maiores (RN7). */
export function totalsTitle(totalCount: number, shown: number): string {
  if (totalCount === 1) return "Somando a sugestão";
  const all = `Somando as ${totalCount} sugestões`;
  return totalCount > shown ? `${all} (a lista mostra as ${shown} maiores)` : all;
}

/** "Lazer · Nubank", sem o que faltar; nulo sem nenhum dos dois. */
export function originText(item: Pick<SubscriptionItem, "categoryName" | "accountName">): string | null {
  const parts = [item.categoryName, item.accountName].filter((part): part is string => Boolean(part));
  return parts.length > 0 ? parts.join(" · ") : null;
}
