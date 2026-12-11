import { ChevronLeft, ChevronRight } from "lucide-react";

import { Button } from "@/components/ui/button";
import { currentMonthKey, formatMonthLabel, formatMonthName, shiftMonth } from "@/lib/utils/date";

type MonthSwitcherProps = {
  month: string;
  onChange: (month: string) => void;
  /** Quantos meses depois do atual dá para ir. 0 no Início; nas transações, 24 (parcelas futuras, spec 016). */
  monthsAhead?: number;
};

/** ‹ Outubro de 2026 › (CA7). Não passa de `monthsAhead` meses depois do atual. */
export function MonthSwitcher({ month, onChange, monthsAhead = 0 }: MonthSwitcherProps) {
  const previous = shiftMonth(month, -1);
  const next = shiftMonth(month, 1);
  const isCurrent = month >= shiftMonth(currentMonthKey(), monthsAhead);

  return (
    <div className="flex items-center justify-between gap-2 rounded-xl border border-border bg-card p-1">
      <Button
        variant="ghost"
        size="icon"
        className="size-11"
        aria-label={`Mês anterior, ${formatMonthName(previous)}`}
        onClick={() => onChange(previous)}
      >
        <ChevronLeft className="size-5" aria-hidden="true" />
      </Button>
      <h2 className="text-base font-semibold" aria-live="polite">
        {formatMonthLabel(`${month}-01`)}
      </h2>
      <Button
        variant="ghost"
        size="icon"
        className="size-11"
        aria-label={`Próximo mês, ${formatMonthName(next)}`}
        disabled={isCurrent}
        onClick={() => onChange(next)}
      >
        <ChevronRight className="size-5" aria-hidden="true" />
      </Button>
    </div>
  );
}
