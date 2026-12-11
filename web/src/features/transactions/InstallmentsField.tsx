import type { Ref } from "react";

import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { formatCurrency } from "@/lib/utils/currency";
import { formatMonthName, shiftMonth } from "@/lib/utils/date";
import { splitInstallments } from "@/lib/utils/installments";
import { MAX_INSTALLMENTS } from "@/lib/validations/transactions";

type InstallmentsFieldProps = {
  value: number;
  onChange: (count: number) => void;
  totalCents: number;
  /** "yyyy-MM-dd" da compra: a 1ª parcela; as outras, um mês depois cada (RN7). */
  date: string;
  error?: string;
  selectRef?: Ref<HTMLButtonElement>;
};

const OPTIONS = Array.from({ length: MAX_INSTALLMENTS }, (_, index) => index + 1);

const optionLabel = (count: number) => (count === 1 ? "À vista" : `${count}x`);

/**
 * "Em quantas vezes?" (spec 016, RN5): só aparece numa despesa no cartão. A prévia mostra o valor
 * de cada parcela e o mês da última, com a mesma divisão da API.
 */
export function InstallmentsField({ value, onChange, totalCents, date, error, selectRef }: InstallmentsFieldProps) {
  const id = "installmentCount";
  const labelId = `${id}-label`;
  const errorId = `${id}-error`;
  const previewId = `${id}-preview`;
  const parts = value > 1 ? splitInstallments(totalCents, value) : [];
  const lastMonth = date ? shiftMonth(date.slice(0, 7), value - 1) : null;

  return (
    <div className="space-y-2">
      <Label id={labelId} htmlFor={id}>
        Em quantas vezes?
      </Label>
      <Select value={String(value)} onValueChange={(next) => onChange(Number(next ?? 1))}>
        <SelectTrigger
          id={id}
          ref={selectRef}
          aria-labelledby={labelId}
          aria-invalid={Boolean(error)}
          aria-describedby={[error ? errorId : null, parts.length ? previewId : null].filter(Boolean).join(" ") || undefined}
        >
          <SelectValue>{(selected: string | null) => optionLabel(Number(selected ?? 1))}</SelectValue>
        </SelectTrigger>
        <SelectContent>
          {OPTIONS.map((count) => (
            <SelectItem key={count} value={String(count)}>
              {optionLabel(count)}
            </SelectItem>
          ))}
        </SelectContent>
      </Select>
      {error ? (
        <p id={errorId} role="alert" className="text-sm text-destructive">
          {error}
        </p>
      ) : null}
      {parts.length > 0 && lastMonth ? (
        <p id={previewId} className="text-sm text-muted-foreground">
          {value}x de <strong className="font-semibold text-foreground tabular-nums">{formatCurrency(parts[1])}</strong>
          {parts[0] !== parts[1] ? <> (a 1ª de {formatCurrency(parts[0])})</> : null}, até {formatMonthName(lastMonth)}.
        </p>
      ) : null}
    </div>
  );
}
