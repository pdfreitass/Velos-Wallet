import { ReceiptText } from "lucide-react";

import { TransactionRow } from "@/features/transactions/TransactionRow";
import type { TransactionListItem } from "@/features/transactions/types";

/** As compras do período e, à parte, os pagamentos (spec 016, CA2 e RN10). */
export function InvoiceItems({ items, payments }: { items: TransactionListItem[]; payments: TransactionListItem[] }) {
  return (
    <div className="space-y-5">
      {items.length === 0 ? (
        <div className="flex flex-col items-center gap-2 rounded-xl border border-dashed border-border bg-card px-6 py-10 text-center">
          <ReceiptText className="size-6 text-muted-foreground" aria-hidden="true" />
          <p className="font-medium">Nenhuma compra nesta fatura</p>
        </div>
      ) : (
        <ItemSection title="Compras" items={items} />
      )}
      {payments.length > 0 ? <ItemSection title="Pagamentos" items={payments} /> : null}
    </div>
  );
}

function ItemSection({ title, items }: { title: string; items: TransactionListItem[] }) {
  const headingId = `invoice-${title.toLowerCase()}`;
  return (
    <section aria-labelledby={headingId}>
      <h2 id={headingId} className="mb-2 px-1 text-xs font-semibold tracking-wider text-muted-foreground uppercase">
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
