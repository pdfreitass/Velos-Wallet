import { CalendarCheck, CalendarClock, Plus } from "lucide-react";
import { Link } from "react-router";
import { cn } from "cn";

import { buttonVariants } from "@/components/ui/button";
import { formatCurrency } from "@/lib/utils/currency";
import { formatDate } from "@/lib/utils/date";

import { payInvoicePath, type Invoice } from "./types";

/** Total, datas, disponível e o botão de pagar (spec 016, CA2). */
export function InvoiceSummary({ invoice }: { invoice: Invoice }) {
  const isOpen = invoice.month === invoice.openMonth;
  const isFuture = invoice.month > invoice.openMonth;
  const status = isOpen ? "Fatura aberta" : isFuture ? "Fatura futura" : "Fatura fechada";

  return (
    <section aria-label="Resumo da fatura" className="space-y-4 rounded-xl border border-border bg-card p-4">
      <div>
        <p className="text-sm text-muted-foreground">{status}</p>
        <p className="text-3xl font-semibold tabular-nums">{formatCurrency(invoice.totalCents)}</p>
        {invoice.paymentsCents > 0 ? (
          <p className="text-sm text-muted-foreground">
            Pago neste período: <span className="tabular-nums">{formatCurrency(invoice.paymentsCents)}</span>
          </p>
        ) : null}
      </div>

      <dl className="grid grid-cols-2 gap-3 text-sm">
        <div className="flex items-start gap-2">
          <CalendarClock className="mt-0.5 size-4 text-muted-foreground" aria-hidden="true" />
          <div>
            <dt className="text-muted-foreground">Fecha em</dt>
            <dd className="font-medium">{formatDate(invoice.closingDate)}</dd>
          </div>
        </div>
        <div className="flex items-start gap-2">
          <CalendarCheck className="mt-0.5 size-4 text-muted-foreground" aria-hidden="true" />
          <div>
            <dt className="text-muted-foreground">Vence em</dt>
            <dd className="font-medium">{formatDate(invoice.dueDate)}</dd>
          </div>
        </div>
        {invoice.availableCents != null ? (
          <div className="col-span-2">
            <dt className="text-muted-foreground">Disponível no cartão</dt>
            <dd className={cn("font-medium tabular-nums", invoice.availableCents < 0 && "text-expense")}>
              {invoice.availableCents < 0
                ? `Passou do limite em ${formatCurrency(-invoice.availableCents)}`
                : formatCurrency(invoice.availableCents)}
            </dd>
          </div>
        ) : null}
      </dl>

      <Link to={payInvoicePath(invoice)} className={cn(buttonVariants(), "h-11 w-full text-base")}>
        <Plus aria-hidden="true" />
        Pagar fatura
      </Link>
    </section>
  );
}
