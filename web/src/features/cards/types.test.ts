import { describe, expect, it } from "vitest";

import { payInvoicePath } from "./types";

describe("payInvoicePath", () => {
  it("spec 025, RN5: abre a transferência para o cartão com o que a API diz que falta", () => {
    expect(payInvoicePath({ accountId: "card-1", remainingCents: 70_000 })).toBe(
      "/transacoes/nova?tipo=transferencia&para=card-1&valor=70000",
    );
  });

  it("nada a pagar ou sem situação: abre sem valor", () => {
    expect(payInvoicePath({ accountId: "card-1", remainingCents: 0 })).toBe("/transacoes/nova?tipo=transferencia&para=card-1");
    expect(payInvoicePath({ accountId: "card-1", remainingCents: null })).toBe("/transacoes/nova?tipo=transferencia&para=card-1");
  });
});
