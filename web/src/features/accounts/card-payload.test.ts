import { describe, expect, it } from "vitest";

import type { AccountFormValues } from "@/lib/validations/accounts";

import { cardFieldsRequest } from "./card-payload";
import { hasInvoiceDays, type Account } from "./types";

const values: AccountFormValues = {
  type: "creditCard",
  name: "Cresol",
  amountCents: 0,
  overdraft: false,
  creditLimitCents: 250_000,
  closingMode: "day",
  closingDay: 27,
  closingDaysBeforeDue: 11,
  dueDay: 7,
};

describe("cardFieldsRequest (spec 026, RN1)", () => {
  it("no modo do dia, manda o dia e deixa os dias antes nulos", () => {
    expect(cardFieldsRequest(values)).toEqual({
      creditLimitCents: 250_000,
      closingDay: 27,
      closingDaysBeforeDue: null,
      dueDay: 7,
    });
  });

  it("no modo antes do vencimento, manda os dias antes e deixa o dia nulo", () => {
    expect(cardFieldsRequest({ ...values, closingMode: "beforeDue" })).toEqual({
      creditLimitCents: 250_000,
      closingDay: null,
      closingDaysBeforeDue: 11,
      dueDay: 7,
    });
  });

  it("fora do cartão, tudo nulo; limite zero é sem limite", () => {
    const empty = { creditLimitCents: null, closingDay: null, closingDaysBeforeDue: null, dueDay: null };
    expect(cardFieldsRequest({ ...values, type: "checking" })).toEqual(empty);
    expect(cardFieldsRequest({ ...values, creditLimitCents: 0 }).creditLimitCents).toBeNull();
  });
});

describe("hasInvoiceDays", () => {
  const account: Account = { id: "1", name: "Cartão", type: "creditCard", initialBalanceCents: 0, balanceCents: 0 };

  it("vale com o dia do fechamento ou com os dias antes, sempre com o vencimento", () => {
    expect(hasInvoiceDays({ ...account, closingDay: 27, dueDay: 7 })).toBe(true);
    expect(hasInvoiceDays({ ...account, closingDaysBeforeDue: 11, dueDay: 7 })).toBe(true);
    expect(hasInvoiceDays({ ...account, closingDaysBeforeDue: 11 })).toBe(false);
    expect(hasInvoiceDays(account)).toBe(false);
  });
});
