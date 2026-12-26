import { useState } from "react";
import { zodResolver } from "@hookform/resolvers/zod";
import { LoaderCircle } from "lucide-react";
import { useController, useForm, useWatch } from "react-hook-form";
import { Link, useNavigate } from "react-router";
import { cn } from "cn";

import { FormAlert } from "@/components/shared/FormAlert";
import { FormField } from "@/components/shared/FormField";
import { MoneyInput } from "@/components/shared/MoneyInput";
import { Button, buttonVariants } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import type { Account } from "@/features/accounts/types";
import type { Category } from "@/features/categories/types";
import { AccountSelect } from "@/features/transactions/AccountSelect";
import { CategoryGrid } from "@/features/transactions/TransactionFields";
import { applyServerFieldErrors, toErrorAlert, type ErrorAlert } from "@/lib/api/errors";
import { ROUTES } from "@/lib/auth/routes";
import { todayInSaoPaulo } from "@/lib/utils/date";
import { fixedItemFormSchema, type FixedItemFormInput, type FixedItemFormValues } from "@/lib/validations/fixed-items";

import { useCreateFixedItem, useUpdateFixedItem } from "./api";
import { defaultStart } from "./fixed-text";
import { OptionPicker } from "./OptionPicker";
import { ScheduleFields } from "./ScheduleFields";
import type { FixedItem } from "./types";

const serverFields = ["name", "amountCents", "dueDay", "accountId", "categoryId"] as const;

const TYPE_OPTIONS = [
  { value: "expense", label: "A pagar" },
  { value: "income", label: "A receber" },
] as const;

type FixedItemFormProps = {
  accounts: Account[];
  categories: Category[];
  /** Sem ela, é um cadastro novo. */
  item?: FixedItem;
  /** Vem da tela Assinaturas. Só preenche: nada é salvo sem a pessoa confirmar. */
  prefill?: FixedItemFormInput;
};

const EMPTY: FixedItemFormInput = { type: "expense", name: "", amountCents: 0, dueDay: null, accountId: "", categoryId: "" };

/** Cadastrar ou editar (spec 030). O tipo não muda depois de criada; o começo só se escolhe ao cadastrar (RN3). */
export function FixedItemForm({ accounts, categories, item, prefill }: FixedItemFormProps) {
  const navigate = useNavigate();
  const create = useCreateFixedItem();
  const update = useUpdateFixedItem(item?.id ?? "");
  const [alert, setAlert] = useState<ErrorAlert | null>(null);
  const [chosenStart, setChosenStart] = useState<string | null>(null);
  const isSaving = create.isPending || update.isPending;
  const today = todayInSaoPaulo();

  const { register, handleSubmit, setError, setValue, control, formState: { errors } } = useForm<
    FixedItemFormInput,
    unknown,
    FixedItemFormValues
  >({
    resolver: zodResolver(fixedItemFormSchema),
    defaultValues: item ? { ...item, categoryId: item.categoryId ?? "" } : (prefill ?? EMPTY),
    mode: "onTouched",
  });
  const amount = useController({ control, name: "amountCents" });
  const account = useController({ control, name: "accountId" });
  const category = useController({ control, name: "categoryId" });
  const type = useWatch({ control, name: "type" });
  const dueDay = useWatch({ control, name: "dueDay" });
  const startsOn = chosenStart ?? defaultStart(dueDay, today);

  const onSubmit = handleSubmit(async (values) => {
    setAlert(null);
    const body = { ...values, categoryId: values.categoryId === "" ? null : values.categoryId };
    try {
      if (item) await update.mutateAsync(body);
      else await create.mutateAsync({ ...body, startsOn });
      navigate(ROUTES.fixedItems);
    } catch (error) {
      if (!applyServerFieldErrors(error, serverFields, setError)) setAlert(toErrorAlert(error));
    }
  });

  return (
    <form onSubmit={onSubmit} noValidate className="space-y-6">
      {alert ? <FormAlert message={alert.message} /> : null}

      <OptionPicker
        id="fixa-tipo"
        label="Tipo"
        value={type}
        options={TYPE_OPTIONS}
        disabled={item !== undefined}
        hint={item ? "O tipo não muda depois de criada." : undefined}
        onChange={(next) => {
          setValue("type", next);
          // As categorias são de um tipo só.
          setValue("categoryId", "");
        }}
      />

      <FormField id="name" label="Nome" error={errors.name?.message}>
        {(field) => (
          <Input
            {...field}
            {...register("name")}
            autoComplete="off"
            maxLength={120}
            placeholder={type === "expense" ? "Academia" : "Salário"}
            className="h-11 text-base"
          />
        )}
      </FormField>

      <FormField id="amountCents" label="Valor por mês" error={errors.amountCents?.message}>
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

      <ScheduleFields
        register={register("dueDay", { setValueAs: (value) => (value === "" || value == null ? null : Number(value)) })}
        error={errors.dueDay?.message}
        // O começo só se escolhe ao cadastrar (RN3).
        start={item ? undefined : { value: startsOn, currentMonth: today.slice(0, 7), onChange: setChosenStart }}
      />

      <AccountSelect
        id="accountId"
        label="Conta ou cartão"
        accounts={accounts}
        value={account.field.value}
        onChange={account.field.onChange}
        onBlur={account.field.onBlur}
        selectRef={account.field.ref}
        error={errors.accountId?.message}
      />

      <CategoryGrid
        legend="Categoria (opcional)"
        categories={categories.filter((c) => c.type === type)}
        value={category.field.value}
        // Tocar na escolhida tira a categoria: ela é opcional.
        onChange={(id) => category.field.onChange(id === category.field.value ? "" : id)}
        error={errors.categoryId?.message}
      />

      <div className="grid grid-cols-2 gap-3 pt-2">
        <Link to={ROUTES.fixedItems} className={cn(buttonVariants({ variant: "outline" }), "h-11 text-base")}>
          Cancelar
        </Link>
        <Button type="submit" className="h-11 text-base" disabled={isSaving}>
          {isSaving ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : null}
          {isSaving ? "Salvando…" : item ? "Salvar" : "Cadastrar"}
        </Button>
      </div>
    </form>
  );
}
