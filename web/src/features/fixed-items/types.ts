/** Contas fixas (spec 030). Valores em centavos, somados no banco; datas "yyyy-MM-dd" e meses "yyyy-MM". */
export type FixedItemType = "expense" | "income";

export type FixedItemStatus = "upcoming" | "today" | "late" | "done" | "skipped";

/** O lançamento ligado: o valor e a data são os dele, não os do cadastro. */
export type FixedItemPayment = { transactionId: string; amountCents: number; date: string };

export type FixedItemCandidate = {
  transactionId: string;
  amountCents: number;
  date: string;
  description: string | null;
  accountName: string;
  categoryName: string | null;
  /** Mesmo nome e quase o mesmo valor. */
  isLikely: boolean;
};

export type FixedItemInMonth = {
  id: string;
  type: FixedItemType;
  name: string;
  amountCents: number;
  accountName: string;
  category: { name: string; color: string; icon: string } | null;
  month: string;
  dueDate: string;
  status: FixedItemStatus;
  /** A data que "Paguei" já traz (RN5). */
  suggestedDate: string;
  payment: FixedItemPayment | null;
  /** Só na que falta e tem um lançamento bem parecido: "É este?" (RN6). */
  suggestion: FixedItemCandidate | null;
};

/** Pausada, ou que ainda não começou. */
export type InactiveFixedItem = {
  id: string;
  type: FixedItemType;
  name: string;
  amountCents: number;
  dueDay: number;
  isPaused: boolean;
  startsOn: string;
};

export type FixedMonth = {
  month: string;
  toPayCents: number;
  toReceiveCents: number;
  /** RN9: as do mês passado ainda em aberto. Fora dos totais. */
  previous: FixedItemInMonth[];
  /** As que faltam, por vencimento; depois as feitas e as puladas. */
  items: FixedItemInMonth[];
  inactive: InactiveFixedItem[];
};

/** Uma conta fixa no formulário de edição. */
export type FixedItem = {
  id: string;
  type: FixedItemType;
  name: string;
  amountCents: number;
  dueDay: number;
  accountId: string;
  categoryId: string | null;
  startsOn: string;
  isPaused: boolean;
};

export const isPending = (item: Pick<FixedItemInMonth, "status">) => item.status !== "done" && item.status !== "skipped";

/** O Início mostra só as próximas. */
export const HOME_FIXED_COUNT = 3;

export type FixedDialogKind = "settle" | "link";

/** O nome na lista, para onde o foco volta: os botões da linha mudam depois de marcada. */
export const fixedRowId = (item: Pick<FixedItemInMonth, "id" | "month">) => `fixa-${item.id}-${item.month}`;

/** O título da página, que nunca sai da tela. */
export const FIXED_TITLE_ID = "contas-fixas-titulo";

/** Onde fica o foco depois de marcar. A do mês passado sai da lista ao ser marcada (`leavesList`). */
export function focusAfterChange(item: Pick<FixedItemInMonth, "id" | "month">, leavesList: boolean): HTMLElement | null {
  return (leavesList ? null : document.getElementById(fixedRowId(item))) ?? document.getElementById(FIXED_TITLE_ID);
}
