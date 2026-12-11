import type { Ref } from "react";
import type { UseFormRegisterReturn } from "react-hook-form";

import { FormField } from "@/components/shared/FormField";
import { MoneyInput } from "@/components/shared/MoneyInput";
import { Input } from "@/components/ui/input";

type CardFieldsProps = {
  limitCents: number;
  onLimitChange: (cents: number) => void;
  limitRef: Ref<HTMLInputElement>;
  onLimitBlur: () => void;
  closingDay: UseFormRegisterReturn<"closingDay">;
  dueDay: UseFormRegisterReturn<"dueDay">;
  errors: { creditLimitCents?: string; closingDay?: string; dueDay?: string };
};

/**
 * Limite, fechamento e vencimento do cartão (spec 016, RN1). Tudo opcional; os dois dias juntos
 * ligam a tela da fatura (RN13).
 */
export function CardFields({ limitCents, onLimitChange, limitRef, onLimitBlur, closingDay, dueDay, errors }: CardFieldsProps) {
  return (
    <fieldset className="space-y-4 rounded-xl border border-border p-4">
      <legend className="px-1 text-sm font-semibold">Fatura do cartão (opcional)</legend>

      <FormField id="creditLimitCents" label="Limite do cartão" error={errors.creditLimitCents} describedBy="limit-hint">
        {(field) => (
          <MoneyInput
            {...field}
            ref={limitRef}
            name="creditLimitCents"
            value={limitCents}
            onChange={onLimitChange}
            onBlur={onLimitBlur}
          />
        )}
      </FormField>
      <p id="limit-hint" className="-mt-2 text-sm text-muted-foreground">
        Deixe em R$ 0,00 se não quiser acompanhar o limite.
      </p>

      <div className="grid grid-cols-2 gap-3">
        <DayField id="closingDay" label="Dia do fechamento" register={closingDay} error={errors.closingDay} />
        <DayField id="dueDay" label="Dia do vencimento" register={dueDay} error={errors.dueDay} />
      </div>
      <p id="days-hint" className="text-sm text-muted-foreground">
        Com os dois dias, o Velos mostra a fatura de cada mês, como no app do banco.
      </p>
    </fieldset>
  );
}

function DayField({ id, label, register, error }: { id: string; label: string; register: UseFormRegisterReturn; error?: string }) {
  return (
    <FormField id={id} label={label} error={error} describedBy="days-hint">
      {(field) => (
        <Input
          {...field}
          {...register}
          type="text"
          inputMode="numeric"
          autoComplete="off"
          maxLength={2}
          placeholder="Ex.: 27"
          className="h-11 text-base"
        />
      )}
    </FormField>
  );
}
