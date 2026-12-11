import { useState, type ReactNode } from "react";
import { zodResolver } from "@hookform/resolvers/zod";
import { LoaderCircle } from "lucide-react";
import { Controller, useController, useForm, useWatch } from "react-hook-form";
import { Link, useNavigate } from "react-router";
import { cn } from "cn";

import { FormAlert } from "@/components/shared/FormAlert";
import { FormField } from "@/components/shared/FormField";
import { Button, buttonVariants } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { ApiError } from "@/lib/api/client";
import { applyServerFieldErrors, toErrorAlert, type ErrorAlert } from "@/lib/api/errors";
import { ROUTES } from "@/lib/auth/routes";
import {
  ACCOUNT_NAME_MAX_LENGTH,
  accountFormSchema,
  type AccountFormInput,
  type AccountFormValues,
} from "@/lib/validations/accounts";

import { AccountAmountField } from "./AccountAmountField";
import { AccountTypeLocked, AccountTypePicker } from "./AccountTypeField";
import { CardFields } from "./CardFields";
import { useCreateAccount, useUpdateAccount } from "./api";
import { fromSignedCents, toSignedCents, type Account } from "./types";

const serverFields = ["name", "type", "creditLimitCents", "closingDay", "dueDay"] as const;

/** Campo de dia vazio = null; o resto vira número (o Zod recusa o que não for 1 a 31). */
const toDay = (value: unknown) => (value === "" || value == null ? null : Number(value));

/** Nova conta (sem `account`) ou edição. Na edição o tipo fica travado (RN1). */
export function AccountForm({ account, footer }: { account?: Account; footer?: ReactNode }) {
  const navigate = useNavigate();
  const create = useCreateAccount();
  const update = useUpdateAccount(account?.id ?? "");
  const [alert, setAlert] = useState<ErrorAlert | null>(null);
  const isEdit = account !== undefined;
  const isSaving = create.isPending || update.isPending;

  const { register, handleSubmit, setError, control, formState: { errors } } = useForm<
    AccountFormInput,
    unknown,
    AccountFormValues
  >({
    resolver: zodResolver(accountFormSchema),
    defaultValues: account
      ? {
          type: account.type,
          name: account.name,
          ...fromSignedCents(account.type, account.initialBalanceCents),
          creditLimitCents: account.creditLimitCents ?? 0,
          closingDay: account.closingDay ?? null,
          dueDay: account.dueDay ?? null,
        }
      : { name: "", amountCents: 0, overdraft: false, creditLimitCents: 0, closingDay: null, dueDay: null },
    mode: "onTouched",
  });
  const type = useWatch({ control, name: "type" });
  const amount = useController({ control, name: "amountCents" });
  const overdraft = useController({ control, name: "overdraft" });
  const limit = useController({ control, name: "creditLimitCents" });

  const onSubmit = handleSubmit(async (values) => {
    setAlert(null);
    const { type: accountType, name } = values;
    const initialBalanceCents = toSignedCents(accountType, values.amountCents, values.overdraft);
    const isCard = accountType === "creditCard";
    const card = {
      creditLimitCents: isCard && values.creditLimitCents > 0 ? values.creditLimitCents : null,
      closingDay: isCard ? values.closingDay : null,
      dueDay: isCard ? values.dueDay : null,
    };
    try {
      if (isEdit) await update.mutateAsync({ name, initialBalanceCents, ...card });
      else await create.mutateAsync({ name, type: accountType, initialBalanceCents, ...card });
      navigate(ROUTES.accounts);
    } catch (error) {
      const amountError = error instanceof ApiError ? error.fieldErrors.initialBalanceCents?.[0] : undefined;
      if (amountError) setError("amountCents", { type: "server", message: amountError }, { shouldFocus: true });
      if (!applyServerFieldErrors(error, serverFields, setError) && !amountError) setAlert(toErrorAlert(error));
    }
  });

  return (
    <form onSubmit={onSubmit} noValidate className="space-y-6">
      {alert ? <FormAlert message={alert.message} /> : null}

      {isEdit ? (
        <AccountTypeLocked type={account.type} />
      ) : (
        <Controller
          control={control}
          name="type"
          render={({ field }) => <AccountTypePicker value={field.value} onChange={field.onChange} error={errors.type?.message} />}
        />
      )}

      <FormField id="name" label="Nome" error={errors.name?.message} describedBy="name-hint">
        {(field) => (
          <Input {...field} {...register("name")} autoComplete="off" maxLength={80} className="h-11 text-base" />
        )}
      </FormField>
      <p id="name-hint" className="-mt-4 text-sm text-muted-foreground">
        Até {ACCOUNT_NAME_MAX_LENGTH} caracteres.
      </p>

      <AccountAmountField
        type={type}
        amountCents={amount.field.value}
        onAmountChange={amount.field.onChange}
        inputRef={amount.field.ref}
        onBlur={amount.field.onBlur}
        overdraft={overdraft.field.value}
        onOverdraftChange={overdraft.field.onChange}
        error={errors.amountCents?.message}
      />

      {type === "creditCard" ? (
        <CardFields
          limitCents={limit.field.value}
          onLimitChange={limit.field.onChange}
          limitRef={limit.field.ref}
          onLimitBlur={limit.field.onBlur}
          closingDay={register("closingDay", { setValueAs: toDay })}
          dueDay={register("dueDay", { setValueAs: toDay })}
          errors={{
            creditLimitCents: errors.creditLimitCents?.message,
            closingDay: errors.closingDay?.message,
            dueDay: errors.dueDay?.message,
          }}
        />
      ) : null}

      {footer}

      <div className="grid grid-cols-2 gap-3 pt-2">
        <Link to={ROUTES.accounts} className={cn(buttonVariants({ variant: "outline" }), "h-11 text-base")}>
          Cancelar
        </Link>
        <Button type="submit" className="h-11 text-base" disabled={isSaving}>
          {isSaving ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : null}
          {isSaving ? "Salvando…" : isEdit ? "Salvar alterações" : "Salvar conta"}
        </Button>
      </div>
    </form>
  );
}
