import { describe, expect, it } from "vitest";

import { nextInvoiceText } from "./next-invoice";
import type { NextInvoice } from "./types";

// O Intl do pt-BR separa "R$" do número com espaço sem quebra (U+00A0).
const nbsp = " ";

const closed: NextInvoice = {
  accountId: "card-1",
  accountName: "Nubank",
  month: "2026-12",
  status: "closed",
  closingDate: "2026-11-27",
  dueDate: "2026-12-07",
  amountCents: 120_000,
  totalCents: 120_000,
  paidCents: 0,
};

const open: NextInvoice = {
  ...closed,
  month: "2027-01",
  status: "open",
  closingDate: "2026-12-27",
  dueDate: "2027-01-07",
  amountCents: 30_000,
  totalCents: 30_000,
};

describe("nextInvoiceText", () => {
  it("CA1: a fechada diz o mês e quando vence", () => {
    expect(nextInvoiceText(closed)).toEqual({
      title: "Fatura de dezembro",
      when: "vence em 7 de dezembro",
      amountCaption: "a pagar",
      paidNote: null,
    });
  });

  it("CA2: com pagamento parcial, diz quanto já foi pago", () => {
    const partial = { ...closed, amountCents: 70_000, paidCents: 50_000 };

    expect(nextInvoiceText(partial).paidNote).toBe(`Já pagou R$${nbsp}500,00 de R$${nbsp}1.200,00`);
  });

  it("CA3: a aberta diz que ainda pode crescer e quando fecha", () => {
    expect(nextInvoiceText(open)).toEqual({
      title: "Fatura de janeiro, aberta",
      when: "fecha em 27 de dezembro",
      amountCaption: "até agora",
      paidNote: null,
    });
  });
});
