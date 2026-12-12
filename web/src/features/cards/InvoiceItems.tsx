import { ReceiptText } from "lucide-react";

import { TransactionRow } from "@/features/transactions/TransactionRow";
import type { TransactionListItem } from "@/features/transactions/types";

/**
 * As compras do período e, à parte, os pagamentos desta fatura (spec 016, CA2 e RN10): os feitos depois
 * do fechamento, até o fechamento seguinte (spec 025, RN1).
 */
export function InvoiceItems({ items, payments }: { items: TransactionListItem[]; payments: TransactionListItem[] }) {
  return (
    <div className="space-y-5">
      {items.length === 0 ? (
        <div className="flex flex-col items-center gap-2 rounded-xl border border-dashed border-border bg-card px-6 py-10 text-center">
          <ReceiptText className="size-6 text-muted-foreground" aria-hidden="true" />
          <p className="font-medium">Nenhuma compra nesta fatura</p>
        </div>
      ) : (
        <ItemSection id="invoice-compras" title="Compras" items={items} />
      )}
      {payments.length > 0 ? <ItemSection id="invoice-pagamentos" title="Pagamentos desta fatura" items={payments} /> : null}
    </div>
  );
}

function ItemSection({ id, title, items }: { id: string; title: string; items: TransactionListItem[] }) {
  return (
    <section aria-labelledby={id}>
      <h2 id={id} className="mb-2 px-1 text-xs font-semibold tracking-wider text-muted-foreground uppercase">
        {title}
      </h2>
      <ul className="divide-y divide-border overflow-hidden rounded-xl border border-border bg-card">
        {items.map((item) => (
          <li key={item.id}>
            <TransactionRow item={item} />
          </li>
        ))}
      </ul>
    </section>
  );
}
