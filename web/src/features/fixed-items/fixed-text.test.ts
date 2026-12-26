import { describe, expect, it } from "vitest";

import { actionTexts, defaultStart, inactiveText, prefillFromSubscription, statusText } from "./fixed-text";

const base = { month: "2026-12", dueDate: "2026-12-10", payment: null } as const;
const payment = { transactionId: "t", amountCents: 1, date: "2026-12-09" };

describe("statusText (spec 030, RN4)", () => {
  it.each([
    ["expense", "upcoming", "Vence dia 10"],
    ["expense", "today", "Vence hoje"],
    ["expense", "late", "Venceu dia 10"],
    ["income", "upcoming", "Previsto para dia 10"],
    ["income", "today", "Previsto para hoje"],
    ["income", "late", "Era para dia 10"],
    ["expense", "skipped", "Pulada este mês"],
  ] as const)("%s %s: %s", (type, status, text) => {
    expect(statusText({ ...base, type, status }, "2026-12")).toBe(text);
  });

  it("feita mostra a data do lançamento, e não a do vencimento", () => {
    expect(statusText({ ...base, type: "expense", status: "done", payment }, "2026-12")).toBe("Paga em 09/12");
    expect(statusText({ ...base, type: "income", status: "done", payment }, "2026-12")).toBe("Recebido em 09/12");
  });

  it("a do mês passado diz o mês", () => {
    const item = { ...base, status: "late", month: "2026-11", dueDate: "2026-11-30" } as const;
    expect(statusText({ ...item, type: "expense" }, "2026-12")).toBe("Venceu em 30 de novembro");
    expect(statusText({ ...item, type: "income" }, "2026-12")).toBe("Era para 30 de novembro");
  });
});

it("as palavras seguem o tipo", () => {
  expect(actionTexts("expense").settle).toBe("Paguei");
  expect(actionTexts("income").settle).toBe("Recebi");
});

it("diz por que não vale neste mês", () => {
  expect(inactiveText({ isPaused: true, startsOn: "2026-12", dueDay: 5 })).toBe("Pausada · todo dia 5");
  expect(inactiveText({ isPaused: false, startsOn: "2027-01", dueDay: 5 })).toBe("Começa em janeiro de 2027 · todo dia 5");
});

describe("defaultStart (RN3, a mesma conta da API)", () => {
  it.each([
    [10, "2026-12-10", "2026-12"],
    [9, "2026-12-10", "2027-01"],
    // Dia 31 num mês de 30 vence no dia 30.
    [31, "2026-11-30", "2026-11"],
    [31, "2027-02-28", "2027-02"],
    [null, "2026-12-10", "2026-12"],
    [Number.NaN, "2026-12-10", "2026-12"],
  ])("dia %s em %s começa em %s", (dueDay, today, month) => {
    expect(defaultStart(dueDay, today)).toBe(month);
  });
});

describe("prefillFromSubscription", () => {
  const item = { description: "STREAMING", amountCents: 3_990, lastDate: "2026-12-07", accountName: "Conta", categoryName: "Lazer" };
  const accounts = [{ id: "a", name: "Conta" }, { id: "b", name: "Outra" }];
  const categories = [{ id: "c", name: "Lazer", type: "expense" as const }];

  it("leva o nome, o valor, o dia, a conta e a categoria", () => {
    expect(prefillFromSubscription(item, accounts, categories)).toEqual({
      type: "expense", name: "STREAMING", amountCents: 3_990, dueDay: 7, accountId: "a", categoryId: "c",
    });
  });

  it("com o nome repetido, ou sem conta igual, a pessoa escolhe", () => {
    const twins = [...accounts, { id: "z", name: "Conta" }];
    expect(prefillFromSubscription(item, twins, []).accountId).toBe("");
    expect(prefillFromSubscription(item, twins, []).categoryId).toBe("");
  });

  it("corta o nome comprido no limite do cadastro", () => {
    expect(prefillFromSubscription({ ...item, description: "a".repeat(150) }, [], []).name).toHaveLength(100);
  });
});
