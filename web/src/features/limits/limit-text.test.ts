import { describe, expect, it } from "vitest";

import { limitBarPercent, limitStatusText } from "./limit-text";

// O Intl do pt-BR separa "R$" do número com espaço sem quebra (U+00A0).
const nbsp = "\u00a0";

describe("texto do limite (spec 029, RN3)", () => {
  it("longe do limite, diz quanto resta (CA1)", () => {
    expect(limitStatusText({ limitCents: 50_000, remainingCents: 18_000, excessCents: 0, status: "within" })).toBe(
      `Restam R$${nbsp}180,00`,
    );
  });

  it("de 80% a 100%, diz que está perto (CA2)", () => {
    expect(limitStatusText({ limitCents: 50_000, remainingCents: 0, excessCents: 0, status: "near" })).toBe(
      `Perto do limite · restam R$${nbsp}0,00`,
    );
  });

  it("depois de passar, diz quanto passou (CA2)", () => {
    expect(limitStatusText({ limitCents: 50_000, remainingCents: 0, excessCents: 1, status: "over" })).toBe(
      `Passou R$${nbsp}0,01 do limite`,
    );
  });
});

describe("largura da barra", () => {
  it.each([
    [0, 50_000, 0],
    [1, 50_000, 1],
    [32_000, 50_000, 64],
    [49_999, 50_000, 99],
    [50_000, 50_000, 100],
    [900_000, 50_000, 100],
  ])("%i de %i enche %i%%", (spent, limit, percent) => {
    expect(limitBarPercent(spent, limit)).toBe(percent);
  });
});
