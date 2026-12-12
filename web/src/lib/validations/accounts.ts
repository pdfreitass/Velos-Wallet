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

/** Spec 026, RN1: como a fatura fecha. Só existe no formulário; a API recebe um campo ou o outro. */
export const CLOSING_MODES = ["day", "beforeDue"] as const;
export type ClosingMode = (typeof CLOSING_MODES)[number];

/** Spec 026, RN5: os mesmos limites do AccountRules.MinDaysBeforeDue/MaxDaysBeforeDue da API. */
export const MIN_DAYS_BEFORE_DUE = 1;
export const MAX_DAYS_BEFORE_DUE = 25;
const daysBeforeDueMessage = `Escolha de ${MIN_DAYS_BEFORE_DUE} a ${MAX_DAYS_BEFORE_DUE} dias`;

const cardDayMessage = "Escolha um dia de 1 a 31";

/**
 * O fechamento digitado: número, NaN (não é número) ou null (vazio). A faixa é conferida no
 * superRefine, SÓ no campo do modo escolhido: o campo que saiu da tela guarda o que a pessoa digitou
 * (volta se ela trocar de novo) e nunca trava o envio (revisão `qa` da spec 026).
 */
const typedClosing = z.union([z.number(), z.nan()]).nullable();

/** Spec 026: a mesma mensagem do AccountInputValidator, que não sabe qual modo está na tela. */
const closingMissingMessage = "Informe também o fechamento da fatura";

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
  closingMode: z.enum(CLOSING_MODES),
  closingDay: typedClosing,
  closingDaysBeforeDue: typedClosing,
  dueDay: cardDay,
}).superRefine((values, context) => {
  if (values.type !== "creditCard") return;
  // Spec 026, RN1: só o campo do modo escolhido conta (o outro some da tela e não é enviado).
  const isBeforeDue = values.closingMode === "beforeDue";
  const field = isBeforeDue ? "closingDaysBeforeDue" : "closingDay";
  const closing = values[field];
  const [min, max, rangeMessage] = isBeforeDue
    ? [MIN_DAYS_BEFORE_DUE, MAX_DAYS_BEFORE_DUE, daysBeforeDueMessage]
    : [1, 31, cardDayMessage];
  if (closing !== null && !(Number.isInteger(closing) && closing >= min && closing <= max)) {
    context.addIssue({ code: "custom", path: [field], message: rangeMessage });
  }
  if (closing !== null && values.dueDay === null) {
    context.addIssue({ code: "custom", path: ["dueDay"], message: "Informe também o dia de vencimento" });
  }
  if (values.dueDay !== null && closing === null) {
    context.addIssue({ code: "custom", path: [field], message: closingMissingMessage });
  }
});

export type AccountFormInput = z.input<typeof accountFormSchema>;
export type AccountFormValues = z.output<typeof accountFormSchema>;
