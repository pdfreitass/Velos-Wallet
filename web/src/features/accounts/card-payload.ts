import type { AccountFormValues } from "@/lib/validations/accounts";

import type { CardFieldsRequest } from "./api";

/**
 * Os campos do cartão que vão para a API (spec 016, RN1; spec 026, RN1): fora do cartão, tudo nulo;
 * limite zero é "sem limite"; só o campo do modo de fechamento escolhido segue, o outro vai nulo.
 */
export function cardFieldsRequest(values: AccountFormValues): CardFieldsRequest {
  if (values.type !== "creditCard") {
    return { creditLimitCents: null, closingDay: null, closingDaysBeforeDue: null, dueDay: null };
  }
  const isBeforeDue = values.closingMode === "beforeDue";
  return {
    creditLimitCents: values.creditLimitCents > 0 ? values.creditLimitCents : null,
    closingDay: isBeforeDue ? null : values.closingDay,
    closingDaysBeforeDue: isBeforeDue ? values.closingDaysBeforeDue : null,
    dueDay: values.dueDay,
  };
}
