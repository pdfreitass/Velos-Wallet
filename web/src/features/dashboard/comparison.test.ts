import { describe, expect, it } from "vitest";

import { expenseComparison } from "./comparison";

// O Intl do pt-BR separa "R$" do número com espaço sem quebra (U+00A0).
const nbsp = "\u00a0";

describe("comparação das despesas (spec 024, RN7)", () => {
  it("diz em texto quanto a menos, sem depender da cor", () => {
    expect(expenseComparison(25_500, 30_000, "na semana anterior")).toBe(
      "R$" + nbsp + "45,00 a menos de despesas que na semana anterior.",
    );
  });

  it("diz quanto a mais", () => {
    expect(expenseComparison(123_456, 100_000, "em novembro")).toBe("R$" + nbsp + "234,56 a mais de despesas que em novembro.");
  });

  it("igual não tem valor", () => {
    expect(expenseComparison(5_000, 5_000, "em novembro")).toBe("As mesmas despesas que em novembro.");
  });
});
