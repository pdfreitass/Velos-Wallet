import { ArrowDownLeft, ArrowUpRight, Scale } from "lucide-react";
import { cn } from "cn";

import { formatSignedCurrency } from "@/lib/utils/currency";

type PeriodSummaryProps = {
  incomeCents: number;
  expenseCents: number;
  /** Receitas − despesas, calculado no banco. */
  netCents: number;
  /** "Resultado do mês" ou "Resultado da semana". */
  resultLabel: string;
  /** Spec 024, RN7: a comparação com o período anterior, já em texto; sem ela, a linha não aparece. */
  comparison?: string | null;
};

/**
 * RN3 da spec 005: receitas, despesas e o resultado do período (transferências fora), no Início e no
 * Resumo da semana (spec 024). Cada valor tem sinal e ícone; as barras comparam os dois lados, e o
 * número continua sendo a informação (a barra é só apoio).
 */
export function PeriodSummary({ incomeCents, expenseCents, netCents, resultLabel, comparison }: PeriodSummaryProps) {
  const max = Math.max(incomeCents, expenseCents, 1);
  const isPositive = netCents >= 0;

  return (
    <div className="space-y-4 rounded-2xl border border-border bg-card p-5">
      <Line
        label="Receitas"
        Icon={ArrowDownLeft}
        value={formatSignedCurrency(incomeCents, "in")}
        tone="text-income"
        bar="bg-income"
        width={(incomeCents / max) * 100}
      />
      <Line
        label="Despesas"
        Icon={ArrowUpRight}
        value={formatSignedCurrency(expenseCents, "out")}
        tone="text-expense"
        bar="bg-expense"
        width={(expenseCents / max) * 100}
      />
      <div className="flex items-center justify-between gap-3 border-t border-border pt-4">
        <span className="flex items-center gap-2 font-medium">
          <Scale className="size-4 text-muted-foreground" aria-hidden="true" />
          {resultLabel}
        </span>
        <span className={cn("text-lg font-semibold tabular-nums", isPositive ? "text-income" : "text-expense")}>
          {formatSignedCurrency(Math.abs(netCents), isPositive ? "in" : "out")}
        </span>
      </div>
      {comparison ? <p className="text-sm text-muted-foreground">{comparison}</p> : null}
    </div>
  );
}

type LineProps = {
  label: string;
  Icon: typeof ArrowDownLeft;
  value: string;
  tone: string;
  bar: string;
  width: number;
};

function Line({ label, Icon, value, tone, bar, width }: LineProps) {
  return (
    <div className="space-y-1.5">
      <div className="flex items-center justify-between gap-3">
        <span className="flex items-center gap-2 text-sm text-muted-foreground">
          <Icon className={cn("size-4", tone)} aria-hidden="true" />
          {label}
        </span>
        <span className={cn("font-semibold tabular-nums", tone)}>{value}</span>
      </div>
      <div className="h-2 overflow-hidden rounded-full bg-muted" aria-hidden="true">
        <div className={cn("h-full rounded-full", bar)} style={{ width: `${width}%` }} />
      </div>
    </div>
  );
}
