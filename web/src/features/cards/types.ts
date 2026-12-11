import type { TransactionListItem } from "@/features/transactions/types";
import { ROUTES } from "@/lib/auth/routes";

/** A fatura de um cartão (spec 016), como a API devolve. Meses em "yyyy-MM" (o do vencimento, RN4). */
export type Invoice = {
  accountId: string;
  accountName: string;
  month: string;
  /** A fatura que recebe as compras de hoje. */
  openMonth: string;
  /** Datas "yyyy-MM-dd": ler com parseDbDate. */
  periodStart: string;
  closingDate: string;
  dueDate: string;
  /** Compras − estornos do período (RN10), somado no banco. */
  totalCents: number;
  /** Transferências para o cartão no período. */
  paymentsCents: number;
  creditLimitCents: number | null;
  availableCents: number | null;
  items: TransactionListItem[];
  payments: TransactionListItem[];
};

/** O cartão ainda não tem fechamento e vencimento (RN13). */
export const CARD_DAYS_MISSING = "card_days_missing";

/** "transferencia": o formulário abre já como pagamento da fatura (spec 016, CA8). */
export function payInvoicePath(invoice: Invoice): string {
  const remaining = invoice.totalCents - invoice.paymentsCents;
  const params = new URLSearchParams({ tipo: "transferencia", para: invoice.accountId });
  if (remaining > 0) params.set("valor", String(remaining));
  return `${ROUTES.newTransaction}?${params.toString()}`;
}
