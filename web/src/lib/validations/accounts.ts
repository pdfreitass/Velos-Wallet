import { z } from "zod";

import { ACCOUNT_TYPES } from "@/features/accounts/types";
import { MAX_MONEY_CENTS } from "@/lib/utils/currency";

/** RN2: o mesmo limite do AccountRules.NameMaxLength da API. */
export const ACCOUNT_NAME_MAX_LENGTH = 40;

/** Dia do fechamento ou do vencimento (1 a 31); `null` = vazio. O campo entrega número ou null. */
const cardDay = z
  .number({ error: "Escolha um dia de 1 a 31" })
  .int("Escolha um dia de 1 a 31")
  .min(1, "Escolha um dia de 1 a 31")
  .max(31, "Escolha um dia de 1 a 31")
  .nullable();

/**
 * Formulário de conta (spec 002, RN1–RN3). Só experiência do usuário: quem decide é a API, com
 * as MESMAS mensagens (api/src/Velos.Application/Accounts/AccountInput.cs).
 * O valor é sempre positivo aqui; o sinal é aplicado no envio (toSignedCents).
 */
export const accountFormSchema = z.object({
  type: z.enum(ACCOUNT_TYPES, { error: "Escolha o tipo da conta" }),
  name: z
    .string()
    .trim()
    .min(1, "Informe o nome da conta")
    .max(ACCOUNT_NAME_MAX_LENGTH, `O nome pode ter no máximo ${ACCOUNT_NAME_MAX_LENGTH} caracteres`),
  amountCents: z.number().int().min(0).max(MAX_MONEY_CENTS, "O valor máximo é R$ 999.999.999,99"),
  overdraft: z.boolean(),
  // Spec 016, RN1 (só no cartão). Limite 0 = não informado.
  creditLimitCents: z.number().int().min(0).max(MAX_MONEY_CENTS, "O limite vai de R$ 0,01 a R$ 999.999.999,99"),
  closingDay: cardDay,
  dueDay: cardDay,
}).superRefine((values, context) => {
  if (values.type !== "creditCard") return;
  if (values.closingDay !== null && values.dueDay === null) {
    context.addIssue({ code: "custom", path: ["dueDay"], message: "Informe também o dia de vencimento" });
  }
  if (values.dueDay !== null && values.closingDay === null) {
    context.addIssue({ code: "custom", path: ["closingDay"], message: "Informe também o dia de fechamento" });
  }
});

export type AccountFormInput = z.input<typeof accountFormSchema>;
export type AccountFormValues = z.output<typeof accountFormSchema>;
