import { Link } from "react-router";

import { ROUTES } from "@/lib/auth/routes";
import { formatCurrency, formatSignedCurrency } from "@/lib/utils/currency";

import { monthsText, nextChargeText, originText, totalsTitle } from "./recurring-text";
import type { SubscriptionItem, SubscriptionRadar } from "./types";

/** Os totais de todas as sugestões (RN3). Valor neutro: é uma soma, não um lançamento. */
export function SubscriptionTotals({ data }: { data: SubscriptionRadar }) {
  return (
    <section aria-labelledby="assinaturas-total" className="rounded-2xl border border-border bg-card p-4">
      <h2 id="assinaturas-total" className="text-sm font-medium text-muted-foreground">
        {totalsTitle(data.totalCount, data.items.length)}
      </h2>
      <p className="mt-1 text-2xl font-semibold tabular-nums">
        {formatCurrency(data.monthlyTotalCents)} <span className="whitespace-nowrap text-base font-normal text-muted-foreground">por mês</span>
      </p>
      <p className="tabular-nums text-muted-foreground">{formatCurrency(data.yearlyTotalCents)} por ano</p>
    </section>
  );
}

/** As sugestões, da maior para a menor (RN7). O valor leva o sinal "−", não só a cor. */
export function SubscriptionList({ items, windowMonths }: { items: SubscriptionItem[]; windowMonths: number }) {
  return (
    <ul className="divide-y divide-border rounded-2xl border border-border bg-card" aria-label="Despesas que se repetem">
      {items.map((item, index) => {
        const origin = originText(item);
        return (
          <li key={`${item.description}-${index}`} className="p-4">
            <div className="flex items-start justify-between gap-3">
              <div className="min-w-0 space-y-0.5">
                <p className="truncate font-medium">{item.description}</p>
                {origin ? <p className="truncate text-sm text-muted-foreground">{origin}</p> : null}
                <p className="text-sm text-muted-foreground">{monthsText(item, windowMonths)}</p>
                <p className={item.isLate ? "text-sm font-medium" : "text-sm text-muted-foreground"}>{nextChargeText(item)}</p>
              </div>
              <div className="shrink-0 text-right">
                <p className="font-semibold tabular-nums text-expense">{formatSignedCurrency(item.amountCents, "out")}</p>
                <p className="text-xs tabular-nums text-muted-foreground">{formatCurrency(item.yearlyCents)} por ano</p>
              </div>
            </div>
            {/* Spec 030: pelo state, e não pelo endereço, para o nome não ficar no histórico nem em registros. */}
            <Link
              to={ROUTES.newFixedItem}
              state={{ subscription: item }}
              className="mt-1 -ml-2 inline-flex min-h-11 items-center rounded-lg px-2 text-sm font-medium underline underline-offset-3 outline-none hover:text-primary focus-visible:ring-3 focus-visible:ring-ring/50"
            >
              Cadastrar como conta fixa
              <span className="sr-only">: {item.description}</span>
            </Link>
          </li>
        );
      })}
    </ul>
  );
}
