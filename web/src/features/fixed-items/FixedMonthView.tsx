import { useState } from "react";
import { ChevronRight } from "lucide-react";
import { Link } from "react-router";

import { fixedItemPath } from "@/lib/auth/routes";
import { formatCurrency } from "@/lib/utils/currency";
import { formatMonthName, formatMonthWord, shiftMonth } from "@/lib/utils/date";

import { FixedItemRow } from "./FixedItemRow";
import { inactiveText } from "./fixed-text";
import { LinkDialog } from "./LinkDialog";
import { SettleDialog } from "./SettleDialog";
import type { FixedDialogKind, FixedItemInMonth, FixedMonth } from "./types";

/** As contas fixas do mês: quanto falta, as do mês passado em aberto (RN9), as do mês e as que não valem agora. */
export function FixedMonthView({ data }: { data: FixedMonth }) {
  // O diálogo continua montado ao fechar, senão o foco não volta à linha. `opening` faz de cada
  // abertura um formulário novo.
  const [dialog, setDialog] = useState<{ kind: FixedDialogKind; item: FixedItemInMonth; open: boolean; opening: number } | null>(null);
  const [message, setMessage] = useState("");
  const openDialog = (kind: FixedDialogKind, item: FixedItemInMonth) => {
    setMessage("");
    setDialog((last) => ({ kind, item, open: true, opening: (last?.opening ?? 0) + 1 }));
  };
  const Dialog = dialog?.kind === "link" ? LinkDialog : SettleDialog;
  const rows = (items: FixedItemInMonth[]) =>
    items.map((item) => (
      <FixedItemRow key={item.id} item={item} currentMonth={data.month} onOpen={openDialog} onSaved={setMessage} />
    ));

  return (
    <div className="space-y-6">
      {data.previous.length > 0 ? (
        <FixedSection id="fixas-anterior" title={`Em aberto de ${formatMonthWord(shiftMonth(data.month, -1))}`}>
          {rows(data.previous)}
        </FixedSection>
      ) : null}

      <FixedTotals data={data} />

      {data.items.length > 0 ? (
        <FixedSection id="fixas-mes" title={formatMonthName(data.month)}>
          {rows(data.items)}
        </FixedSection>
      ) : (
        <p className="rounded-2xl border border-dashed border-border bg-card p-4 text-muted-foreground">
          Nenhuma conta fixa vale para {formatMonthName(data.month)}.
        </p>
      )}

      {data.inactive.length > 0 ? (
        <FixedSection id="fixas-paradas" title="Fora deste mês">
          {data.inactive.map((item) => (
            <li key={item.id}>
              <Link
                to={fixedItemPath(item.id)}
                className="flex min-h-14 items-center gap-3 rounded-2xl px-4 py-3 outline-none hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
              >
                <span className="min-w-0 flex-1">
                  <span className="block truncate font-medium">{item.name}</span>
                  <span className="block text-sm text-muted-foreground">{inactiveText(item)}</span>
                </span>
                <span className="shrink-0 tabular-nums text-muted-foreground">{formatCurrency(item.amountCents)}</span>
                <ChevronRight className="size-5 shrink-0 text-muted-foreground" aria-hidden="true" />
              </Link>
            </li>
          ))}
        </FixedSection>
      ) : null}

      {dialog ? (
        <Dialog
          key={dialog.opening}
          item={dialog.item}
          leavesList={dialog.item.month !== data.month}
          open={dialog.open}
          onOpenChange={(open) => setDialog({ ...dialog, open })}
          onSaved={setMessage}
        />
      ) : null}
      <p role="status" className="sr-only">
        {message}
      </p>
    </div>
  );
}

/** RN8. Uma coluna em telas pequenas: um valor grande não cabe em metade de 320 px. */
function FixedTotals({ data }: { data: FixedMonth }) {
  const totals = [
    { label: "Falta pagar", cents: data.toPayCents },
    { label: "Falta receber", cents: data.toReceiveCents },
  ];
  return (
    <dl className="grid grid-cols-1 gap-3 sm:grid-cols-2">
      {totals.map(({ label, cents }) => (
        <div key={label} className="flex flex-wrap items-baseline justify-between gap-x-3 rounded-2xl border border-border bg-card p-4 sm:block">
          <dt className="text-sm font-medium text-muted-foreground">{label}</dt>
          <dd className="text-xl font-semibold tabular-nums sm:mt-1 sm:text-2xl">{formatCurrency(cents)}</dd>
        </div>
      ))}
    </dl>
  );
}

function FixedSection({ id, title, children }: { id: string; title: string; children: React.ReactNode }) {
  return (
    <section aria-labelledby={id} className="space-y-2">
      <h2 id={id} className="px-1 text-xs font-semibold tracking-wider text-muted-foreground uppercase">
        {title}
      </h2>
      <ul className="divide-y divide-border rounded-2xl border border-border bg-card">{children}</ul>
    </section>
  );
}
