import { z } from "zod";

import { MAX_MONEY_CENTS } from "@/lib/utils/currency";
import { todayInSaoPaulo } from "@/lib/utils/date";
import { MIN_TRANSACTION_DATE } from "@/lib/validations/transactions";

/** O mesmo FixedItemRules.NameMaxLength da API. */
export const FIXED_NAME_MAX_LENGTH = 100;

const DAY_MESSAGE = "Escolha um dia de 1 a 31";

const amountCents = z
  .number()
  .int()
  .min(1, "Informe um valor maior que zero")
  .max(MAX_MONEY_CENTS, "O valor máximo é R$ 999.999.999,99");

/**
 * Conta fixa (spec 030, RN12). Quem decide é a API, com as MESMAS mensagens
 * (api/src/Velos.Application/FixedItems/SaveFixedItem.cs). `categoryId` vazio = sem categoria.
 */
export const fixedItemFormSchema = z.object({
  type: z.enum(["expense", "income"]),
  name: z
    .string()
    .trim()
    .min(1, "Informe o nome")
    .max(FIXED_NAME_MAX_LENGTH, `O nome pode ter no máximo ${FIXED_NAME_MAX_LENGTH} caracteres`),
  amountCents,
  // `null` = campo vazio.
  dueDay: z
    .number({ error: DAY_MESSAGE })
    .nullable()
    .pipe(z.number({ error: DAY_MESSAGE }).refine((day) => Number.isInteger(day) && day >= 1 && day <= 31, DAY_MESSAGE)),
  accountId: z.string().min(1, "Escolha a conta"),
  categoryId: z.string(),
});

export type FixedItemFormInput = z.input<typeof fixedItemFormSchema>;
export type FixedItemFormValues = z.output<typeof fixedItemFormSchema>;

/** "Paguei" / "Recebi" (RN5): as regras de valor e data de um lançamento. */
export const settleFormSchema = z.object({
  amountCents,
  date: z
    .string()
    .min(1, "Informe a data")
    .refine((date) => date >= MIN_TRANSACTION_DATE, "Informe uma data a partir de 2000")
    .refine((date) => date <= todayInSaoPaulo(), "A data não pode ser no futuro"),
});

export type SettleFormValues = z.output<typeof settleFormSchema>;
