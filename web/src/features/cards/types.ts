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

/**
 * Uma linha do bloco "Faturas" do Início (spec 023). `closed` = a fatura que fechou e ainda tem valor a
 * pagar; `open` = a que recebe as compras de hoje (RN2).
 */
export type NextInvoice = {
  accountId: string;
  accountName: string;
  /** "yyyy-MM", o mês do vencimento: abre a tela daquela fatura (RN6). */
  month: string;
  status: "closed" | "open";
  /** Datas "yyyy-MM-dd": ler com parseDbDate. */
  closingDate: string;
  dueDate: string;
  /** O que falta pagar (fechada, RN3) ou o total até agora (aberta, RN4). Nunca negativo. */
  amountCents: number;
  totalCents: number;
  /** Na fechada, os pagamentos feitos depois do fechamento. */
  paidCents: number;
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
