import { LoaderCircle } from "lucide-react";
import { Link } from "react-router";
import { cn } from "cn";

import { Button, buttonVariants } from "@/components/ui/button";
import { fixedItemPath, transactionPath } from "@/lib/auth/routes";
import { toErrorAlert } from "@/lib/api/errors";
import { formatCurrency, formatSignedCurrency } from "@/lib/utils/currency";

import { useChangeFixedMonth, type FixedMonthAction } from "./api";
import { statusText } from "./fixed-text";
import { PendingActions } from "./PendingActions";
import { fixedRowId, focusAfterChange, isPending, type FixedDialogKind, type FixedItemInMonth } from "./types";

type FixedItemRowProps = {
  item: FixedItemInMonth;
  currentMonth: string;
  onOpen: (kind: FixedDialogKind, item: FixedItemInMonth) => void;
  /** O texto para o leitor de tela depois de uma mudança. */
  onSaved: (message: string) => void;
};

/** Uma conta fixa no mês (RN4): a situação em texto e o que dá para fazer com ela. */
export function FixedItemRow({ item, currentMonth, onOpen, onSaved }: FixedItemRowProps) {
  const change = useChangeFixedMonth(item);
  const cents = item.payment?.amountCents ?? item.amountCents;
  const origin = [item.category?.name, item.accountName].filter(Boolean).join(" · ");

  const run = (action: FixedMonthAction, message: string) =>
    change.mutate(action, {
      onSuccess: () => {
        onSaved(message);
        // O botão tocado some. Espera a lista nova: a linha também pode sair dela.
        requestAnimationFrame(() => focusAfterChange(item, item.month !== currentMonth)?.focus());
      },
    });

  return (
    <li className="space-y-3 p-4">
      <div className="flex items-start justify-between gap-3">
        <div className="min-w-0 space-y-0.5">
          {/* relative: sem ele, o texto do leitor de tela sai do corte do nome comprido e alarga a página. */}
          <Link
            id={fixedRowId(item)}
            to={fixedItemPath(item.id)}
            className="relative -my-2 inline-block max-w-full truncate rounded-lg py-2 align-top font-medium outline-none hover:underline focus-visible:ring-3 focus-visible:ring-ring/50"
          >
            {item.name}
            <span className="sr-only"> (editar)</span>
          </Link>
          <p className="truncate text-sm text-muted-foreground">{origin}</p>
          <p className={cn("text-sm", item.status === "late" || item.status === "today" ? "font-medium" : "text-muted-foreground")}>
            {statusText(item, currentMonth)}
          </p>
        </div>
        <p
          className={cn(
            "shrink-0 font-semibold tabular-nums",
            item.status === "skipped" ? "text-muted-foreground" : item.type === "expense" ? "text-expense" : "text-income",
          )}
        >
          {item.status === "skipped" ? formatCurrency(cents) : formatSignedCurrency(cents, item.type === "expense" ? "out" : "in")}
        </p>
      </div>

      {change.isError ? (
        <p role="alert" className="text-sm text-destructive">
          {toErrorAlert(change.error).message}
        </p>
      ) : null}

      {isPending(item) ? (
        <PendingActions item={item} isBusy={change.isPending} onOpen={onOpen} onRun={run} />
      ) : (
        <div className="flex flex-wrap items-center gap-2">
          {item.payment ? (
            <Link to={transactionPath(item.payment.transactionId)} className={cn(buttonVariants({ variant: "outline" }), "h-11 px-3")}>
              Ver lançamento
              <span className="sr-only"> de {item.name}</span>
            </Link>
          ) : null}
          <Button
            type="button"
            variant="ghost"
            className="h-11 px-3"
            disabled={change.isPending}
            onClick={() =>
              run(
                { kind: "undo" },
                `${item.name}: voltou para as que faltam.${item.payment ? " O lançamento continua em Transações." : ""}`,
              )
            }
          >
            {change.isPending ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : null}
            Desfazer
            <span className="sr-only"> {item.name}</span>
          </Button>
          {item.payment ? <p className="w-full text-sm text-muted-foreground">Desfazer não apaga o lançamento.</p> : null}
        </div>
      )}
    </li>
  );
}
