import { formatCurrency } from "@/lib/utils/currency";
import { shiftMonth } from "@/lib/utils/date";

import type { Invoice, InvoicePaymentStatus } from "./types";

export type InvoiceStatusText = {
  kind: InvoicePaymentStatus;
  /** "Paga", "Paga em parte · falta R$ X", "Sem pagamento lançado" ou "Nada a pagar". */
  label: string;
  /** "Já pagou R$ Y de R$ Z" (em parte) ou "Pagou R$ X a mais" (pagou além do total). */
  detail: string | null;
};

type InvoicePayment = Pick<
  Invoice,
  "totalCents" | "paymentsCents" | "paymentStatus" | "remainingCents" | "overpaidCents"
>;

/**
 * A situação da fatura fechada, em texto (spec 025, RN2 a RN4). Os valores vêm prontos da API; aqui só
 * se escreve. A aberta e as futuras não têm situação (RN3): null.
 */
export function invoiceStatusText(invoice: InvoicePayment): InvoiceStatusText | null {
  const overpaid = invoice.overpaidCents ? `Pagou ${formatCurrency(invoice.overpaidCents)} a mais` : null;

  switch (invoice.paymentStatus) {
    case "paid":
      return { kind: "paid", label: "Paga", detail: overpaid };
    case "partial":
      return {
        kind: "partial",
        label: `Paga em parte · falta ${formatCurrency(invoice.remainingCents ?? 0)}`,
        detail: `Já pagou ${formatCurrency(invoice.paymentsCents)} de ${formatCurrency(invoice.totalCents)}`,
      };
    case "unpaid":
      // Decisão 2: neutro, porque quem não lança os pagamentos no Velos veria "Vencida" em tudo.
      return { kind: "unpaid", label: "Sem pagamento lançado", detail: null };
    case "nothingDue":
      return { kind: "nothingDue", label: "Nada a pagar", detail: overpaid };
    default:
      return null;
  }
}

/**
 * RN7: "Pagar fatura" só na última fatura fechada (a do mês anterior ao da aberta) e com valor a pagar.
 * Um pagamento de hoje paga essa fatura (RN1); numa fechada mais antiga, o botão prometeria pagar uma
 * fatura que o pagamento não alcança.
 */
export function canPayInvoice(
  invoice: Pick<Invoice, "month" | "openMonth" | "paymentStatus" | "remainingCents">,
): boolean {
  const isLastClosed = invoice.month === shiftMonth(invoice.openMonth, -1);
  return isLastClosed && invoice.paymentStatus != null && (invoice.remainingCents ?? 0) > 0;
}
