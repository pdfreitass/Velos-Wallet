import { useState } from "react";
import { zodResolver } from "@hookform/resolvers/zod";
import { LoaderCircle } from "lucide-react";
import { useController, useForm } from "react-hook-form";

import { DatePicker } from "@/components/shared/DatePicker";
import { FormAlert } from "@/components/shared/FormAlert";
import { FormField } from "@/components/shared/FormField";
import { MoneyInput } from "@/components/shared/MoneyInput";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogClose,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { applyServerFieldErrors, toErrorAlert, type ErrorAlert } from "@/lib/api/errors";
import { todayInSaoPaulo } from "@/lib/utils/date";
import { settleFormSchema, type SettleFormValues } from "@/lib/validations/fixed-items";
import { MIN_TRANSACTION_DATE } from "@/lib/validations/transactions";

import { useSettleFixedItem } from "./api";
import { actionTexts } from "./fixed-text";
import { focusAfterChange, type FixedItemInMonth } from "./types";

export type FixedDialogProps = {
  item: FixedItemInMonth;
  /** Ao ser marcada, sai da lista: o foco não pode voltar para ela. */
  leavesList: boolean;
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** Depois de gravar, o texto para o leitor de tela. */
  onSaved: (message: string) => void;
};

/** "Paguei" / "Recebi" (RN5): o valor e a data vêm preenchidos, e a pessoa muda se for diferente. */
export function SettleDialog({ item, leavesList, open, onOpenChange, onSaved }: FixedDialogProps) {
  const settle = useSettleFixedItem(item);
  const [alert, setAlert] = useState<ErrorAlert | null>(null);
  const texts = actionTexts(item.type);
  const { handleSubmit, setError, control, formState: { errors } } = useForm<SettleFormValues>({
    resolver: zodResolver(settleFormSchema),
    defaultValues: { amountCents: item.amountCents, date: item.suggestedDate },
    mode: "onSubmit",
  });
  const amount = useController({ control, name: "amountCents" });
  const date = useController({ control, name: "date" });

  const onSubmit = handleSubmit(async (values) => {
    setAlert(null);
    try {
      await settle.mutateAsync(values);
      onSaved(`${item.name}: ${texts.settled}.`);
      onOpenChange(false);
    } catch (error) {
      if (!applyServerFieldErrors(error, ["amountCents", "date"] as const, setError)) setAlert(toErrorAlert(error));
    }
  });

  return (
    // Enquanto salva, Esc e o clique no fundo não fecham: o Cancelar já fica desabilitado.
    <Dialog open={open} onOpenChange={(next) => !settle.isPending && onOpenChange(next)}>
      <DialogContent finalFocus={() => focusAfterChange(item, leavesList && settle.isSuccess) ?? true}>
        <DialogHeader>
          <DialogTitle className="break-words">
            {texts.settle}: {item.name}
          </DialogTitle>
          <DialogDescription className="break-words">
            Vira {item.type === "expense" ? "uma despesa" : "uma receita"} em {item.accountName}.
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={onSubmit} noValidate className="grid grid-cols-1 gap-4">
          {alert ? <FormAlert message={alert.message} /> : null}

          <FormField id="amountCents" label="Valor" error={errors.amountCents?.message}>
            {(field) => (
              <MoneyInput
                {...field}
                name={amount.field.name}
                value={amount.field.value}
                onChange={amount.field.onChange}
                onBlur={amount.field.onBlur}
                ref={amount.field.ref}
              />
            )}
          </FormField>

          <FormField id="date" label="Data" error={errors.date?.message}>
            {(field) => (
              <DatePicker
                id={field.id}
                value={date.field.value}
                onChange={date.field.onChange}
                onBlur={date.field.onBlur}
                ref={date.field.ref}
                min={MIN_TRANSACTION_DATE}
                max={todayInSaoPaulo()}
                today={todayInSaoPaulo()}
                invalid={field["aria-invalid"]}
                describedBy={field["aria-describedby"]}
              />
            )}
          </FormField>

          <DialogFooter>
            <Button type="submit" className="h-11 text-base" disabled={settle.isPending}>
              {settle.isPending ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : null}
              {settle.isPending ? "Salvando…" : "Confirmar e lançar"}
            </Button>
            <DialogClose className="h-11 text-base" disabled={settle.isPending}>
              Cancelar
            </DialogClose>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
