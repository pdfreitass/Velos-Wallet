import { z } from "zod";

import { MAX_MONEY_CENTS } from "@/lib/utils/currency";

/**
 * Limite de gasto (spec 029, RN1). Quem decide é a API, com as MESMAS mensagens
 * (api/src/Velos.Application/Limits/SetCategoryLimit.cs).
 */
export const limitFormSchema = z.object({
  limitCents: z
    .number()
    .int()
    .min(1, "Informe um valor maior que zero")
    .max(MAX_MONEY_CENTS, "O valor máximo é R$ 999.999.999,99"),
});

export type LimitFormValues = z.output<typeof limitFormSchema>;
