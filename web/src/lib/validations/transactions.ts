import { z } from "zod";

import { TRANSACTION_TYPES } from "@/features/transactions/types";
import { MAX_MONEY_CENTS } from "@/lib/utils/currency";
import { todayInSaoPaulo } from "@/lib/utils/date";

/** RN5: o mesmo limite do TransactionRules.DescriptionMaxLength da API. */
export const DESCRIPTION_MAX_LENGTH = 100;

/** O mesmo TransactionRules.MinDate da API: a lista do mês só lê de 2000 em diante. */
export const MIN_TRANSACTION_DATE = "2000-01-01";

/** O mesmo Installments.MaxCount da API (spec 016, RN5). */
export const MAX_INSTALLMENTS = 24;

/**
 * Formulário de transação (spec 004, RN1–RN6). Só experiência do usuário: quem decide é a API,
 * com as MESMAS mensagens (api/src/Velos.Application/Transactions/TransactionInput.cs).
 * Os ids vazios ("") são "não escolhido".
 */
export const transactionFormSchema = z
  .object({
    type: z.enum(TRANSACTION_TYPES, { error: "Escolha o tipo da transação" }),
    amountCents: z
      .number()
      .int()
      .min(1, "Informe um valor maior que zero")
      .max(MAX_MONEY_CENTS, "O valor máximo é R$ 999.999.999,99"),
    // "yyyy-MM-dd" comparado como texto: a ordem do texto é a ordem das datas.
    date: z
      .string()
      .min(1, "Informe a data")
      .refine((date) => date >= MIN_TRANSACTION_DATE, "Informe uma data a partir de 2000")
      .refine((date) => date <= todayInSaoPaulo(), "A data não pode ser no futuro"),
    description: z
      .string()
      .trim()
      .max(DESCRIPTION_MAX_LENGTH, `A descrição pode ter no máximo ${DESCRIPTION_MAX_LENGTH} caracteres`),
    accountId: z.string().min(1, "Escolha a conta"),
    transferAccountId: z.string(),
    categoryId: z.string(),
    /** Spec 016: 1 = à vista; 2 a 24 parcelas só em despesa no cartão (a tela só oferece aí). */
    installmentCount: z.number().int().min(1).max(MAX_INSTALLMENTS, "Escolha de 2 a 24 parcelas"),
  })
  .superRefine((value, ctx) => {
    if (value.type === "transfer") {
      if (!value.transferAccountId) {
        ctx.addIssue({ code: "custom", path: ["transferAccountId"], message: "Escolha a conta de destino" });
      } else if (value.transferAccountId === value.accountId) {
        ctx.addIssue({ code: "custom", path: ["transferAccountId"], message: "Escolha uma conta diferente da de origem" });
      }
      return;
    }

    if (value.type === "expense" && value.installmentCount > 1 && value.amountCents < value.installmentCount) {
      ctx.addIssue({ code: "custom", path: ["installmentCount"], message: "O valor é pequeno demais para tantas parcelas" });
    }

    if (!value.categoryId) {
      ctx.addIssue({
        code: "custom",
        path: ["categoryId"],
        message: value.type === "income" ? "Escolha uma categoria de receita" : "Escolha uma categoria de despesa",
      });
    }
  });

export type TransactionFormInput = z.input<typeof transactionFormSchema>;
export type TransactionFormValues = z.output<typeof transactionFormSchema>;
