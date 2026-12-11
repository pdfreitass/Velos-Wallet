import { describe, expect, it } from "vitest";

import { formatIndicator } from "./format";

describe("formatIndicator (spec 019)", () => {
  it("mostra os números em pt-BR com a data de referência", () => {
    expect(formatIndicator({ kind: "selic", value: 13.75, referenceDate: "2026-12-11" })).toEqual({
      label: "Selic",
      value: "13,75% a.a.",
      detail: "meta do Copom",
    });
    expect(formatIndicator({ kind: "cdi", value: 13.65, referenceDate: "2026-12-09" }).detail).toBe("em 09/12");
    expect(formatIndicator({ kind: "ipca12m", value: 4.63, referenceDate: "2026-10-01" })).toEqual({
      label: "IPCA 12 meses",
      value: "4,63%",
      detail: "até out/2026",
    });
  });

  it("arredonda o dólar a duas casas e diz de que dia é a PTAX", () => {
    expect(formatIndicator({ kind: "dollar", value: 5.7344, referenceDate: "2026-12-10" })).toEqual({
      label: "Dólar",
      value: "R$ 5,73",
      detail: "PTAX de 10/12",
    });
  });

  it("aceita inflação negativa", () => {
    expect(formatIndicator({ kind: "ipca12m", value: -0.21, referenceDate: "2026-01-01" }).value).toBe("-0,21%");
  });
});
