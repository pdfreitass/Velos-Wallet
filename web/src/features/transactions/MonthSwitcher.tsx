import { ChevronLeft, ChevronRight } from "lucide-react";

import { Button } from "@/components/ui/button";
import { currentMonthKey, formatMonthLabel, formatMonthName, shiftMonth } from "@/lib/utils/date";
import { MAX_INSTALLMENTS } from "@/lib/validations/transactions";

type MonthSwitcherProps = { month: string; onChange: (month: string) => void };

/**
 * ‹ Outubro de 2026 › (CA7), no Início e nas Transações. Vai até 24 meses depois do atual: as
 * parcelas futuras de uma compra no cartão já caem lá (spec 016). Mês futuro leva o selo
 * "Previsto": só tem o que já está comprometido, sem receitas.
 */
export function MonthSwitcher({ month, onChange }: MonthSwitcherProps) {
  const previous = shiftMonth(month, -1);
  const next = shiftMonth(month, 1);
  const current = currentMonthKey();
  const isLast = month >= shiftMonth(current, MAX_INSTALLMENTS);
  const isFuture = month > current;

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
      <div className="flex flex-col items-center" aria-live="polite">
        <h2 className="text-base font-semibold">{formatMonthLabel(`${month}-01`)}</h2>
        {isFuture ? (
          <span className="rounded-full bg-secondary px-2 text-xs font-medium text-secondary-foreground">Previsto</span>
        ) : null}
      </div>
      <Button
        variant="ghost"
        size="icon"
        className="size-11"
        aria-label={`Próximo mês, ${formatMonthName(next)}`}
        disabled={isLast}
        onClick={() => onChange(next)}
      >
        <ChevronRight className="size-5" aria-hidden="true" />
      </Button>
    </div>
  );
}
