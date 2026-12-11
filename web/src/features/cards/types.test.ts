import { describe, expect, it } from "vitest";

import { payInvoicePath, type Invoice } from "./types";

const invoice = (totalCents: number, paymentsCents: number) =>
  ({ accountId: "card-1", totalCents, paymentsCents }) as Invoice;

describe("payInvoicePath", () => {
  it("abre a transferência para o cartão com o que falta pagar", () => {
    expect(payInvoicePath(invoice(120_241, 20_000))).toBe("/transacoes/nova?tipo=transferencia&para=card-1&valor=100241");
  });

  it("fatura já paga: abre sem valor", () => {
    expect(payInvoicePath(invoice(10_000, 10_000))).toBe("/transacoes/nova?tipo=transferencia&para=card-1");
  });
});
