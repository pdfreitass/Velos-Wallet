import { useController, useWatch, type UseFormRegisterReturn, type UseFormReturn } from "react-hook-form";

import { FormField } from "@/components/shared/FormField";
import { MoneyInput } from "@/components/shared/MoneyInput";
import { Input } from "@/components/ui/input";
import type { AccountFormInput, AccountFormValues, ClosingMode } from "@/lib/validations/accounts";

import { ClosingModePicker } from "./ClosingModePicker";

/** Campo de dia vazio = null; o resto vira número (o Zod recusa o que estiver fora da faixa). */
const toDay = (value: unknown) => (value === "" || value == null ? null : Number(value));

type AccountForm = UseFormReturn<AccountFormInput, unknown, AccountFormValues>;

/**
 * Limite, fechamento e vencimento do cartão (spec 016, RN1). Tudo opcional; o vencimento com um modo
 * de fechar liga a tela da fatura (RN13). O fechamento é um dia do mês ou N dias antes do vencimento
 * (spec 026); o Zod só confere o campo do modo escolhido, e o payload só envia esse.
 */
export function CardFields({ form }: { form: AccountForm }) {
  const { control, register, setValue, clearErrors, formState: { errors } } = form;
  const limit = useController({ control, name: "creditLimitCents" });
  const mode = useWatch({ control, name: "closingMode" });

  // O campo que sai da tela guarda o valor (volta se a pessoa trocar de novo); só o erro dele some.
  const changeMode = (next: ClosingMode) => {
    setValue("closingMode", next);
    clearErrors(next === "beforeDue" ? "closingDay" : "closingDaysBeforeDue");
  };

  return (
    <fieldset className="space-y-4 rounded-xl border border-border p-4">
      <legend className="px-1 text-sm font-semibold">Fatura do cartão (opcional)</legend>

      <FormField id="creditLimitCents" label="Limite do cartão" error={errors.creditLimitCents?.message} describedBy="limit-hint">
        {(field) => (
          <MoneyInput
            {...field}
            ref={limit.field.ref}
            name="creditLimitCents"
            value={limit.field.value}
            onChange={limit.field.onChange}
            onBlur={limit.field.onBlur}
          />
        )}
      </FormField>
      <p id="limit-hint" className="-mt-2 text-sm text-muted-foreground">
        Deixe em R$ 0,00 se não quiser acompanhar o limite.
      </p>

      <ClosingModePicker value={mode} onChange={changeMode} />

      {/* Subgrid: rótulo, campo e erro em linhas comuns, para os campos ficarem alinhados quando só um rótulo quebra. */}
      <div className="grid grid-cols-2 gap-x-3 gap-y-2 *:row-span-3 *:grid *:grid-rows-subgrid *:space-y-0 [&>*>:first-child]:self-end">
        {mode === "beforeDue" ? (
          <DayField
            id="closingDaysBeforeDue"
            label="Dias antes do vencimento"
            placeholder="Ex.: 11"
            register={register("closingDaysBeforeDue", { setValueAs: toDay })}
            error={errors.closingDaysBeforeDue?.message}
          />
        ) : (
          <DayField
            id="closingDay"
            label="Dia do fechamento"
            register={register("closingDay", { setValueAs: toDay })}
            error={errors.closingDay?.message}
          />
        )}
        <DayField id="dueDay" label="Dia do vencimento" register={register("dueDay", { setValueAs: toDay })} error={errors.dueDay?.message} />
      </div>
      <p id="days-hint" className="text-sm text-muted-foreground">
        Com o fechamento e o vencimento, o Velos mostra a fatura de cada mês, como no app do banco.
      </p>
    </fieldset>
  );
}

type DayFieldProps = { id: string; label: string; register: UseFormRegisterReturn; error?: string; placeholder?: string };

function DayField({ id, label, register, error, placeholder = "Ex.: 27" }: DayFieldProps) {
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
          placeholder={placeholder}
          className="h-11 text-base"
        />
      )}
    </FormField>
  );
}
