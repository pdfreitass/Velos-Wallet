import { useState } from "react";
import { zodResolver } from "@hookform/resolvers/zod";
import { LoaderCircle } from "lucide-react";
import { useController, useForm } from "react-hook-form";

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
import { formatCurrency } from "@/lib/utils/currency";
import { limitFormSchema, type LimitFormValues } from "@/lib/validations/limits";

import { useSaveLimit } from "./api";
import { limitButtonId, type CategoryLimit } from "./types";

type LimitDialogProps = {
  item: CategoryLimit;
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** Depois de gravar, o texto para o leitor de tela. */
  onSaved: (message: string) => void;
};


/** Define, muda ou tira o limite de uma categoria. A média é só uma sugestão: nunca se grava sozinha (RN5). */
export function LimitDialog({ item, open, onOpenChange, onSaved }: LimitDialogProps) {
  const save = useSaveLimit(item.categoryId);
  const [alert, setAlert] = useState<ErrorAlert | null>(null);
  const { handleSubmit, setError, control, formState: { errors } } = useForm<LimitFormValues>({
    resolver: zodResolver(limitFormSchema),
    defaultValues: { limitCents: item.limit?.limitCents ?? 0 },
    // Validar ao sair do campo mostrava o erro no meio do toque em "Usar a média" e movia o botão.
    mode: "onSubmit",
  });
  const amount = useController({ control, name: "limitCents" });
  const suggestion = item.suggestionCents;

  const submit = async (limitCents: number | null) => {
    setAlert(null);
    try {
      await save.mutateAsync(limitCents);
      onSaved(limitCents === null ? `Limite de ${item.name} retirado.` : `Limite de ${item.name} salvo.`);
      onOpenChange(false);
    } catch (error) {
      if (!applyServerFieldErrors(error, ["limitCents"] as const, setError)) setAlert(toErrorAlert(error));
    }
  };

  return (
    // Enquanto salva, Esc e o clique no fundo não fecham: o Cancelar já fica desabilitado.
    <Dialog open={open} onOpenChange={(next) => !save.isPending && onOpenChange(next)}>
      <DialogContent finalFocus={() => document.getElementById(limitButtonId(item.categoryId)) ?? true}>
        <DialogHeader>
          <DialogTitle className="break-words">Limite de {item.name}</DialogTitle>
          <DialogDescription>Vale para todos os meses, até você mudar.</DialogDescription>
        </DialogHeader>

        <form onSubmit={handleSubmit((values) => submit(values.limitCents))} noValidate className="grid grid-cols-1 gap-4">
          {alert ? <FormAlert message={alert.message} /> : null}

          <FormField id="limitCents" label="Limite por mês" error={errors.limitCents?.message}>
            {(field) => (
              <MoneyInput
                {...field}
                name={amount.field.name}
                value={amount.field.value}
                onChange={amount.field.onChange}
                onBlur={amount.field.onBlur}
                ref={amount.field.ref}
                autoFocus
              />
            )}
          </FormField>

          {suggestion !== null && suggestion > 0 ? (
            <div className="space-y-2">
              <p className="text-sm text-muted-foreground">
                Sua média nos últimos 3 meses foi <span className="tabular-nums">{formatCurrency(suggestion)}</span>.
              </p>
              <Button
                type="button"
                variant="outline"
                className="h-11 w-full"
                disabled={save.isPending}
                onClick={() => amount.field.onChange(suggestion)}
              >
                Usar a média
              </Button>
            </div>
          ) : null}

          <DialogFooter>
            <Button type="submit" className="h-11 text-base" disabled={save.isPending}>
              {save.isPending ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : null}
              {save.isPending ? "Salvando…" : "Salvar limite"}
            </Button>
            {item.limit ? (
              <Button
                type="button"
                variant="outline"
                className="h-11 text-base"
                disabled={save.isPending}
                onClick={() => void submit(null)}
              >
                Tirar limite
              </Button>
            ) : null}
            <DialogClose className="h-11 text-base" disabled={save.isPending}>
              Cancelar
            </DialogClose>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
