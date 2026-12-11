import { describe, expect, it } from "vitest";

import { splitInstallments } from "./installments";

describe("splitInstallments", () => {
  it("divide igual quando dá", () => {
    expect(splitInstallments(65_000, 2)).toEqual([32_500, 32_500]);
  });

  it("a sobra de centavos vai para a primeira parcela, como na API", () => {
    expect(splitInstallments(10_000, 3)).toEqual([3_334, 3_333, 3_333]);
  });

  it("soma sempre o total", () => {
    const parts = splitInstallments(123_457, 7);
    expect(parts.reduce((sum, part) => sum + part, 0)).toBe(123_457);
  });

  it("não divide valor menor que o número de parcelas", () => {
    expect(splitInstallments(5, 6)).toEqual([]);
  });
});
