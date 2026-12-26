import { CalendarClock, CircleAlert } from "lucide-react";
import { Link } from "react-router";

import { Skeleton } from "@/components/ui/skeleton";
import { ROUTES } from "@/lib/auth/routes";
import { formatCurrency, formatSignedCurrency } from "@/lib/utils/currency";

import { useFixedMonth } from "./api";
import { statusText } from "./fixed-text";
import { HOME_FIXED_COUNT, isPending, type FixedMonth } from "./types";

/**
 * Bloco "Contas fixas" do Início (spec 030): quanto falta pagar e as 3 próximas, com as do mês passado em aberto
 * primeiro. Só no mês corrente. Sem nenhuma, fica o link para cadastrar. Erro aqui não derruba o painel.
 */
export function FixedHomeBlock() {
  const fixed = useFixedMonth();

  if (fixed.isPending) return <Skeleton className="h-11 rounded-xl" />;

  if (fixed.isError) {
    return (
      <p role="alert" className="flex items-center gap-2 rounded-xl border border-border bg-card px-4 py-3 text-sm">
        <CircleAlert className="size-4 shrink-0 text-destructive" aria-hidden="true" />
        Não foi possível carregar suas contas fixas agora.
      </p>
    );
  }

  const { previous, items, inactive } = fixed.data;
  if (previous.length + items.length + inactive.length === 0) {
    return (
      <Link
        to={ROUTES.newFixedItem}
        className="flex min-h-11 items-center justify-center gap-2 rounded-xl border border-border bg-card px-3 text-sm font-medium outline-none hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
      >
        <CalendarClock className="size-4" aria-hidden="true" />
        Cadastrar contas fixas
      </Link>
    );
  }

  return <FixedSummary data={fixed.data} />;
}

function FixedSummary({ data }: { data: FixedMonth }) {
  const next = [...data.previous, ...data.items.filter(isPending)].slice(0, HOME_FIXED_COUNT);

  return (
    <section aria-labelledby="fixas-inicio" className="space-y-2">
      <div className="flex items-baseline justify-between gap-3 px-1">
        <h2 id="fixas-inicio" className="text-xs font-semibold tracking-wider text-muted-foreground uppercase">
          Contas fixas
        </h2>
        <Link
          to={ROUTES.fixedItems}
          className="-mr-2 inline-flex min-h-11 items-center rounded-lg px-2 text-sm font-medium text-foreground underline underline-offset-3 outline-none hover:text-primary focus-visible:ring-3 focus-visible:ring-ring/50"
        >
          Ver todas
          <span className="sr-only"> as contas fixas</span>
        </Link>
      </div>
      <div className="divide-y divide-border rounded-xl border border-border bg-card">
        <p className="flex flex-wrap items-baseline justify-between gap-x-3 p-3.5">
          <span className="text-sm text-muted-foreground">Falta pagar neste mês</span>
          <span className="font-semibold tabular-nums">{formatCurrency(data.toPayCents)}</span>
        </p>
        {next.length > 0 ? (
          <ul className="divide-y divide-border">
            {next.map((item) => (
              <li key={`${item.id}-${item.month}`} className="flex items-start justify-between gap-3 p-3.5">
                <div className="min-w-0">
                  <p className="truncate font-medium">{item.name}</p>
                  <p className="text-sm text-muted-foreground">{statusText(item, data.month)}</p>
                </div>
                <p className="shrink-0 text-sm font-semibold tabular-nums">
                  {formatSignedCurrency(item.amountCents, item.type === "expense" ? "out" : "in")}
                </p>
              </li>
            ))}
          </ul>
        ) : (
          <p className="p-3.5 text-sm text-muted-foreground">Tudo certo: nada em aberto neste mês.</p>
        )}
      </div>
    </section>
  );
}
