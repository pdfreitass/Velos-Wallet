import { LoaderCircle } from "lucide-react";

import { Button } from "@/components/ui/button";
import { formatCurrency } from "@/lib/utils/currency";
import { formatDate } from "@/lib/utils/date";

import type { FixedMonthAction } from "./api";
import { actionTexts } from "./fixed-text";
import type { FixedDialogKind, FixedItemInMonth } from "./types";

type PendingActionsProps = {
  item: FixedItemInMonth;
  isBusy: boolean;
  onOpen: (kind: FixedDialogKind, item: FixedItemInMonth) => void;
  onRun: (action: FixedMonthAction, message: string) => void;
};

/** O que dá para fazer com uma que falta: "É este?", "Paguei", "Já lancei" e pular (RN5 a RN7). */
export function PendingActions({ item, isBusy, onOpen, onRun }: PendingActionsProps) {
  const { suggestion } = item;
  const texts = actionTexts(item.type);
  const forItem = <span className="sr-only"> {item.name}</span>;

  return (
    <>
      {suggestion ? (
        <div className="space-y-2 rounded-xl bg-secondary p-3 text-secondary-foreground">
          <p className="text-sm font-medium">Já está nos seus lançamentos. É este?</p>
          <p className="text-sm break-words">
            {suggestion.description} · {formatDate(suggestion.date).slice(0, 5)} ·{" "}
            <span className="whitespace-nowrap tabular-nums">{formatCurrency(suggestion.amountCents)}</span>
          </p>
          <Button
            type="button"
            className="h-11 px-4"
            disabled={isBusy}
            onClick={() => onRun({ kind: "link", transactionId: suggestion.transactionId }, `${item.name}: ${texts.settled}.`)}
          >
            {isBusy ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : null}
            Sim, é este
            {forItem}
          </Button>
        </div>
      ) : null}
      {/* gap e px menores: os três cabem numa linha em 320 px. */}
      <div className="flex flex-wrap gap-1.5">
        <Button
          type="button"
          variant={suggestion ? "outline" : "default"}
          className="h-11 px-3"
          disabled={isBusy}
          onClick={() => onOpen("settle", item)}
        >
          {texts.settle}
          {forItem}
        </Button>
        <Button type="button" variant="outline" className="h-11 px-3" disabled={isBusy} onClick={() => onOpen("link", item)}>
          Já lancei
          {forItem}
        </Button>
        <Button
          type="button"
          variant="ghost"
          className="h-11 px-3"
          disabled={isBusy}
          onClick={() => onRun({ kind: "skip" }, `${item.name}: pulada este mês.`)}
        >
          Pular
          <span className="sr-only"> este mês {item.name}</span>
        </Button>
      </div>
    </>
  );
}
