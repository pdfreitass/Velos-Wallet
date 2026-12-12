import { CalendarCheck, CalendarClock, Circle, CircleCheck, CircleDashed, CircleMinus, Plus, type LucideIcon } from "lucide-react";
import { Link } from "react-router";
import { cn } from "cn";

import { buttonVariants } from "@/components/ui/button";
import { formatCurrency } from "@/lib/utils/currency";
import { formatDate } from "@/lib/utils/date";

import { canPayInvoice, invoiceStatusText, type InvoiceStatusText } from "./invoice-status";
import { payInvoicePath, type Invoice, type InvoicePaymentStatus } from "./types";

/**
 * Total, situação de pagamento, datas, disponível e o botão de pagar (spec 016, CA2; spec 025). O botão
 * só aparece na fatura fechada com valor a pagar (RN7) e já vem com o que falta (RN5).
 */
export function InvoiceSummary({ invoice }: { invoice: Invoice }) {
  const isOpen = invoice.month === invoice.openMonth;
  const isFuture = invoice.month > invoice.openMonth;
  const status = isOpen ? "Fatura aberta" : isFuture ? "Fatura futura" : "Fatura fechada";
  const payment = invoiceStatusText(invoice);

  return (
    <section aria-label="Resumo da fatura" className="space-y-4 rounded-xl border border-border bg-card p-4">
      <div>
        <p className="text-sm text-muted-foreground">{status}</p>
        <p className="text-3xl font-semibold tabular-nums">{formatCurrency(invoice.totalCents)}</p>
        {payment ? <PaymentStatusLine payment={payment} /> : null}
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

      {canPayInvoice(invoice) ? (
        <Link to={payInvoicePath(invoice)} className={cn(buttonVariants(), "h-11 w-full text-base")}>
          <Plus aria-hidden="true" />
          Pagar fatura
        </Link>
      ) : null}
    </section>
  );
}

const STATUS_ICONS: Record<InvoicePaymentStatus, LucideIcon> = {
  paid: CircleCheck,
  partial: CircleDashed,
  unpaid: Circle,
  nothingDue: CircleMinus,
};

/** RN2: a situação em texto, com ícone; nunca só pela cor. */
function PaymentStatusLine({ payment }: { payment: InvoiceStatusText }) {
  const Icon = STATUS_ICONS[payment.kind];
  return (
    <div className="mt-1 text-sm">
      <p className="flex items-center gap-1.5 font-medium">
        <Icon className="size-4 shrink-0" aria-hidden="true" />
        <span className="tabular-nums">{payment.label}</span>
      </p>
      {payment.detail ? <p className="text-muted-foreground tabular-nums">{payment.detail}</p> : null}
    </div>
  );
}
