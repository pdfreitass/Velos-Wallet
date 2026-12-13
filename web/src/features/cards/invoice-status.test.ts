import { describe, expect, it } from "vitest";

import { canPayInvoice, invoiceStatusText } from "./invoice-status";
import type { Invoice } from "./types";

// O Intl do pt-BR separa "R$" do número com espaço sem quebra (U+00A0).
const nbsp = " ";

// Spec 025, CA1 a CA3: cartão que fecha dia 27 e vence dia 7, fatura de dezembro de R$ 1.200,00.
const closed = {
  accountId: "card-1",
  month: "2026-12",
  openMonth: "2027-01",
  totalCents: 120_000,
  paymentsCents: 0,
  paymentStatus: "unpaid",
  remainingCents: 120_000,
  overpaidCents: 0,
  previousDebtPaidCents: 0,
} as Invoice;

const open = {
  ...closed,
  month: "2027-01",
  paymentStatus: null,
  remainingCents: null,
  overpaidCents: null,
} as Invoice;

describe("invoiceStatusText", () => {
  it("CA1: paga", () => {
    const paid = { ...closed, paymentsCents: 120_000, paymentStatus: "paid", remainingCents: 0 } as Invoice;

    expect(invoiceStatusText(paid)).toEqual({ kind: "paid", label: "Paga", detail: null });
  });

  it("RN2: paga a mais diz quanto passou", () => {
    const overpaid = { ...closed, paymentsCents: 150_000, paymentStatus: "paid", remainingCents: 0, overpaidCents: 30_000 } as Invoice;

    expect(invoiceStatusText(overpaid)).toEqual({
      kind: "paid",
      label: "Paga",
      detail: `Pagou R$${nbsp}300,00 a mais`,
    });
  });

  it("CA2: paga em parte diz o que falta e quanto já foi pago", () => {
    const partial = { ...closed, paymentsCents: 50_000, paymentStatus: "partial", remainingCents: 70_000 } as Invoice;

    expect(invoiceStatusText(partial)).toEqual({
      kind: "partial",
      label: `Paga em parte · falta R$${nbsp}700,00`,
      detail: `Já pagou R$${nbsp}500,00 de R$${nbsp}1.200,00`,
    });
  });

  it("CA3: sem pagamento, um texto neutro (decisão 2)", () => {
    expect(invoiceStatusText(closed)).toEqual({ kind: "unpaid", label: "Sem pagamento lançado", detail: null });
  });

  it("RN3: total zero ou negativo é nada a pagar", () => {
    const nothing = { ...closed, totalCents: -5_000, paymentStatus: "nothingDue", remainingCents: 0 } as Invoice;

    expect(invoiceStatusText(nothing)).toEqual({ kind: "nothingDue", label: "Nada a pagar", detail: null });
  });

  it("nada a pagar, mas com pagamento: diz quanto passou (revisão qa)", () => {
    const nothing = {
      ...closed,
      totalCents: 0,
      paymentsCents: 10_000,
      paymentStatus: "nothingDue",
      remainingCents: 0,
      overpaidCents: 10_000,
    } as Invoice;

    expect(invoiceStatusText(nothing)?.detail).toBe(`Pagou R$${nbsp}100,00 a mais`);
  });

  it("RN9: o pagamento que cobriu uma dívida anterior do cartão não é a mais", () => {
    const firstInvoice = {
      ...closed,
      totalCents: 0,
      paymentsCents: 90_000,
      paymentStatus: "nothingDue",
      remainingCents: 0,
      previousDebtPaidCents: 90_000,
    } as Invoice;
    const both = { ...closed, paymentsCents: 150_000, paymentStatus: "paid", remainingCents: 0, previousDebtPaidCents: 30_000 } as Invoice;
    const andMore = { ...both, previousDebtPaidCents: 10_000, overpaidCents: 20_000 } as Invoice;

    expect(invoiceStatusText(firstInvoice)).toEqual({
      kind: "nothingDue",
      label: "Nada a pagar",
      detail: `Pagou R$${nbsp}900,00 que o cartão já devia`,
    });
    expect(invoiceStatusText(both)?.detail).toBe(`Pagou também R$${nbsp}300,00 que o cartão já devia`);
    expect(invoiceStatusText(andMore)?.detail).toBe(
      `Pagou também R$${nbsp}100,00 que o cartão já devia e R$${nbsp}200,00 a mais`,
    );
  });

  it("RN3: a aberta e as futuras não têm situação", () => {
    expect(invoiceStatusText(open)).toBeNull();
  });
});

describe("canPayInvoice", () => {
  it("RN7: só a fechada com valor a pagar", () => {
    const partial = { ...closed, paymentStatus: "partial", remainingCents: 70_000 } as Invoice;
    const paid = { ...closed, paymentStatus: "paid", remainingCents: 0 } as Invoice;
    const nothing = { ...closed, paymentStatus: "nothingDue", remainingCents: 0 } as Invoice;

    expect([closed, partial, paid, nothing, open].map(canPayInvoice)).toEqual([true, true, false, false, false]);
  });

  it("RN1: uma fechada antiga não, porque um pagamento de hoje paga a última fechada (revisão qa)", () => {
    const november = { ...closed, month: "2026-11" } as Invoice;
    const lastYear = { ...closed, month: "2025-12", openMonth: "2026-01" } as Invoice;

    expect([november, lastYear].map(canPayInvoice)).toEqual([false, true]);
  });
});
