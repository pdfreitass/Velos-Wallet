import type { UseFormRegisterReturn } from "react-hook-form";

import { FormField } from "@/components/shared/FormField";
import { Input } from "@/components/ui/input";
import { formatMonthLabel, shiftMonth } from "@/lib/utils/date";

import { OptionPicker } from "./OptionPicker";

type ScheduleFieldsProps = {
  register: UseFormRegisterReturn;
  error?: string;
  /** "yyyy-MM": este mês ou o próximo. */
  start?: { value: string; currentMonth: string; onChange: (month: string) => void };
};

/** Quando a conta fixa cai (RN2) e em que mês começa (RN3). */
export function ScheduleFields({ register, error, start }: ScheduleFieldsProps) {
  return (
    <>
      <FormField id="dueDay" label="Dia do mês" error={error} describedBy="dueDay-hint">
        {(field) => (
          <Input
            {...field}
            {...register}
            type="text"
            inputMode="numeric"
            autoComplete="off"
            maxLength={2}
            placeholder="Ex.: 10"
            className="h-11 text-base"
          />
        )}
      </FormField>
      <p id="dueDay-hint" className="-mt-4 text-sm text-muted-foreground">
        Nos meses mais curtos, os dias 29, 30 e 31 viram o último dia.
      </p>

      {start ? (
        <OptionPicker
          id="fixa-comeco"
          label="Começa em"
          value={start.value}
          options={[start.currentMonth, shiftMonth(start.currentMonth, 1)].map((month) => ({
            value: month,
            label: formatMonthLabel(`${month}-01`),
          }))}
          onChange={start.onChange}
        />
      ) : null}
    </>
  );
}
