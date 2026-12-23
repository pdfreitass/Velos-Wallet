import { cn } from "cn";

import { formatCurrency } from "@/lib/utils/currency";

import { limitBarPercent, limitStatusText } from "./limit-text";
import type { LimitedCategory, LimitStatus } from "./types";

const BAR_COLOR: Record<LimitStatus, string> = { within: "bg-income", near: "bg-warning", over: "bg-expense" };
const TEXT_COLOR: Record<LimitStatus, string> = { within: "text-foreground", near: "text-warning", over: "text-expense" };

/**
 * Barra do domínio **limitar** (DESIGN.md → "Barras de progresso"): verde longe do limite, âmbar perto e
 * vermelho ao passar. A barra é `aria-hidden`: o "X de Y" e o texto da situação são a informação.
 */
export function LimitBar({ item }: { item: LimitedCategory }) {
  const { spentCents, limit } = item;

  return (
    <div className="space-y-1.5">
      <p className="text-sm font-semibold tabular-nums">
        {formatCurrency(spentCents)}
        <span className="font-normal text-muted-foreground"> de {formatCurrency(limit.limitCents)}</span>
      </p>
      <div aria-hidden="true" className="h-2 w-full overflow-hidden rounded-full bg-muted">
        <div
          className={cn(
            "h-full rounded-full transition-[width] duration-500 motion-reduce:transition-none",
            BAR_COLOR[limit.status],
          )}
          style={{ width: `${limitBarPercent(spentCents, limit.limitCents)}%` }}
        />
      </div>
      <p className={cn("text-sm font-medium tabular-nums", TEXT_COLOR[limit.status])}>{limitStatusText(limit)}</p>
    </div>
  );
}
