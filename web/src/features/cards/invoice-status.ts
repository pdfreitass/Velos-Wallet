import { formatCurrency } from "@/lib/utils/currency";
import { shiftMonth } from "@/lib/utils/date";

import type { Invoice, InvoicePaymentStatus } from "./types";

export type InvoiceStatusText = {
  kind: InvoicePaymentStatus;
  /** "Paga", "Paga em parte · falta R$ X", "Sem pagamento lançado" ou "Nada a pagar". */
  label: string;
  /** "Já pagou R$ Y de R$ Z" (em parte), ou o que passou do total: a dívida anterior e o "a mais" (RN9). */
  detail: string | null;
};

type InvoicePayment = Pick<
  Invoice,
  "totalCents" | "paymentsCents" | "paymentStatus" | "remainingCents" | "overpaidCents" | "previousDebtPaidCents"
>;

/**
 * A situação da fatura fechada, em texto (spec 025, RN2 a RN4). Os valores vêm prontos da API; aqui só
 * se escreve. A aberta e as futuras não têm situação (RN3): null.
 */
export function invoiceStatusText(invoice: InvoicePayment): InvoiceStatusText | null {
  const excess = excessText(invoice);

  switch (invoice.paymentStatus) {
    case "paid":
      return { kind: "paid", label: "Paga", detail: excess };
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
      return { kind: "nothingDue", label: "Nada a pagar", detail: excess };
    default:
      return null;
  }
}

/**
 * RN9: o que passou do total paga primeiro o que o cartão já devia (o saldo inicial, uma fatura antiga em
 * aberto); só o resto é "a mais". O "também" só cabe quando esta fatura tinha valor a pagar.
 */
function excessText({ paymentStatus, previousDebtPaidCents, overpaidCents }: InvoicePayment): string | null {
  const more = overpaidCents ? `${formatCurrency(overpaidCents)} a mais` : null;
  if (!previousDebtPaidCents) return more ? `Pagou ${more}` : null;

  const verb = paymentStatus === "nothingDue" ? "Pagou" : "Pagou também";
  const previous = `${verb} ${formatCurrency(previousDebtPaidCents)} que o cartão já devia`;
  return more ? `${previous} e ${more}` : previous;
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
