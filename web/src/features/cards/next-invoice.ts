import { format } from "date-fns";
import { ptBR } from "date-fns/locale";

import { formatCurrency } from "@/lib/utils/currency";
import { formatDayMonth, parseDbDate } from "@/lib/utils/date";

import type { NextInvoice } from "./types";

export type NextInvoiceText = {
  /** "Fatura de dezembro" ou "Fatura de janeiro, aberta". */
  title: string;
  /** "vence em 7 de dezembro" ou "fecha em 27 de dezembro". */
  when: string;
  /** Debaixo do valor: a fechada é o que falta pagar; a aberta ainda pode crescer. */
  amountCaption: string;
  /** Só na fechada com pagamento parcial (spec 023, RN3). */
  paidNote: string | null;
};

/** Os textos de uma linha do bloco "Faturas" do Início (spec 023, RN2 a RN4). */
export function nextInvoiceText(invoice: NextInvoice): NextInvoiceText {
  const month = format(parseDbDate(`${invoice.month}-01`), "MMMM", { locale: ptBR });

  if (invoice.status === "open") {
    return {
      title: `Fatura de ${month}, aberta`,
      when: `fecha em ${formatDayMonth(invoice.closingDate)}`,
      amountCaption: "até agora",
      paidNote: null,
    };
  }

  return {
    title: `Fatura de ${month}`,
    when: `vence em ${formatDayMonth(invoice.dueDate)}`,
    amountCaption: "a pagar",
    paidNote:
      invoice.paidCents > 0
        ? `Já pagou ${formatCurrency(invoice.paidCents)} de ${formatCurrency(invoice.totalCents)}`
        : null,
  };
}
