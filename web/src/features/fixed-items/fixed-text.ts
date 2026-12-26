import type { Category } from "@/features/categories/types";
import type { SubscriptionItem } from "@/features/subscriptions/types";
import { formatDate, formatDayMonth, formatMonthName, shiftMonth } from "@/lib/utils/date";
import { FIXED_NAME_MAX_LENGTH, type FixedItemFormInput } from "@/lib/validations/fixed-items";

import type { FixedItemInMonth, FixedItemType, InactiveFixedItem } from "./types";

/** As palavras de cada tipo: a pagar ou a receber. */
const TEXTS = {
  expense: { label: "A pagar", settle: "Paguei", settled: "marcada como paga" },
  income: { label: "A receber", settle: "Recebi", settled: "marcado como recebido" },
} as const;

export const actionTexts = (type: FixedItemType) => TEXTS[type];

type StatusItem = Pick<FixedItemInMonth, "type" | "status" | "month" | "dueDate" | "payment">;

/** RN4: a situação em texto, sempre visível (nunca só a cor). Fora de `currentMonth`, a data leva o mês. */
export function statusText(item: StatusItem, currentMonth: string): string {
  const isExpense = item.type === "expense";
  const day = item.month === currentMonth ? `dia ${Number(item.dueDate.slice(8))}` : formatDayMonth(item.dueDate);
  switch (item.status) {
    case "upcoming":
      return isExpense ? `Vence ${day}` : `Previsto para ${day}`;
    case "today":
      return isExpense ? "Vence hoje" : "Previsto para hoje";
    case "late":
      if (!isExpense) return `Era para ${day}`;
      return item.month === currentMonth ? `Venceu ${day}` : `Venceu em ${day}`;
    case "done": {
      const paidOn = formatDate(item.payment?.date ?? item.dueDate).slice(0, 5);
      return isExpense ? `Paga em ${paidOn}` : `Recebido em ${paidOn}`;
    }
    case "skipped":
      return "Pulada este mês";
  }
}

export function inactiveText({ isPaused, startsOn, dueDay }: Pick<InactiveFixedItem, "isPaused" | "startsOn" | "dueDay">): string {
  return `${isPaused ? "Pausada" : `Começa em ${formatMonthName(startsOn)}`} · todo dia ${dueDay}`;
}

/** RN3: este mês, ou o próximo se o dia já passou. A API faz a mesma conta (FixedItemRules.DefaultStart). */
export function defaultStart(dueDay: number | null, today: string): string {
  const month = today.slice(0, 7);
  // Ainda sem dia (ou sem ser número): este mês.
  if (!dueDay) return month;
  const [year, monthNumber] = month.split("-").map(Number);
  const lastDay = new Date(year, monthNumber, 0).getDate();
  return Math.min(dueDay, lastDay) < Number(today.slice(8)) ? shiftMonth(month, 1) : month;
}

export type SubscriptionPrefill = Pick<
  SubscriptionItem,
  "description" | "amountCents" | "lastDate" | "accountName" | "categoryName"
>;

/** O atalho da tela Assinaturas. O radar só dá nomes: com dois iguais, ou nenhum, a pessoa escolhe. */
export function prefillFromSubscription(
  item: SubscriptionPrefill,
  accounts: { id: string; name: string }[],
  categories: Pick<Category, "id" | "name" | "type">[],
): FixedItemFormInput {
  const onlyMatch = (list: { id: string; name: string }[], name: string | null) => {
    const found = list.filter((entry) => entry.name === name);
    return found.length === 1 ? found[0].id : "";
  };
  return {
    type: "expense",
    name: item.description.slice(0, FIXED_NAME_MAX_LENGTH),
    amountCents: item.amountCents,
    dueDay: Number(item.lastDate.slice(8)),
    accountId: onlyMatch(accounts, item.accountName),
    categoryId: onlyMatch(categories.filter((category) => category.type === "expense"), item.categoryName),
  };
}
