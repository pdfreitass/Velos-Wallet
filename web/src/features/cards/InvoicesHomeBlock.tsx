import { ChevronRight, CircleAlert } from "lucide-react";
import { Link } from "react-router";

import { Skeleton } from "@/components/ui/skeleton";
import { invoicePath } from "@/lib/auth/routes";
import { formatCurrency } from "@/lib/utils/currency";

import { useNextInvoices } from "./api";
import { nextInvoiceText } from "./next-invoice";
import type { NextInvoice } from "./types";

/**
 * Bloco "Faturas" do Início (spec 023): uma linha por cartão com fechamento e vencimento, com a
 * fatura fechada ainda a pagar ou a aberta (RN2). Tocar abre a tela daquela fatura (RN6). Sem
 * nenhum cartão com os dias, o bloco não aparece (RN1). Erro aqui não derruba o resto do painel.
 */
export function InvoicesHomeBlock() {
  const invoices = useNextInvoices();

  if (invoices.isSuccess && invoices.data.length === 0) return null;

  return (
    <section aria-labelledby="faturas-inicio" className="space-y-2">
      <h2 id="faturas-inicio" className="px-1 text-xs font-semibold tracking-wider text-muted-foreground uppercase">
        Faturas
      </h2>

      {invoices.isPending ? (
        <InvoicesSkeleton />
      ) : invoices.isError ? (
        <p role="alert" className="flex items-center gap-2 rounded-xl border border-border bg-card px-4 py-3 text-sm">
          <CircleAlert className="size-4 shrink-0 text-destructive" aria-hidden="true" />
          Não foi possível carregar suas faturas agora.
        </p>
      ) : (
        <ul className="divide-y divide-border overflow-hidden rounded-xl border border-border bg-card">
          {invoices.data.map((invoice) => (
            <li key={invoice.accountId}>
              <InvoiceRow invoice={invoice} />
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

function InvoiceRow({ invoice }: { invoice: NextInvoice }) {
  const text = nextInvoiceText(invoice);

  return (
    <Link
      to={invoicePath(invoice.accountId, invoice.month)}
      className="flex min-h-11 items-center gap-3 px-4 py-3 text-card-foreground outline-none hover:bg-muted focus-visible:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50 focus-visible:ring-inset"
    >
      <span className="min-w-0 flex-1">
        <span className="block truncate font-medium">{invoice.accountName}</span>
        <span className="block text-sm text-muted-foreground">
          {text.title}
          <span aria-hidden="true"> · </span>
          <span className="sr-only">, </span>
          {text.when}
        </span>
        {text.paidNote ? <span className="block text-sm text-muted-foreground">{text.paidNote}</span> : null}
      </span>
      <span className="shrink-0 text-right">
        <span className="block font-semibold tabular-nums">{formatCurrency(invoice.amountCents)}</span>
        <span className="block text-xs text-muted-foreground">{text.amountCaption}</span>
      </span>
      <ChevronRight className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
    </Link>
  );
}

function InvoicesSkeleton() {
  return (
    <div aria-busy="true" className="space-y-2.5 rounded-xl border border-border bg-card p-4">
      <span role="status" className="sr-only">
        Carregando suas faturas…
      </span>
      <Skeleton className="h-4 w-2/5" />
      <Skeleton className="h-3 w-3/5" />
    </div>
  );
}
