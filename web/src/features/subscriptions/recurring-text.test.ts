import { describe, expect, it } from "vitest";

import { monthsText, nextChargeText, originText, totalsTitle } from "./recurring-text";
import type { SubscriptionItem } from "./types";

const spotify: SubscriptionItem = {
  description: "Spotify",
  categoryName: "Lazer",
  accountName: "Nubank",
  amountCents: 2_190,
  yearlyCents: 26_280,
  lastDate: "2026-11-20",
  nextChargeDate: "2026-12-20",
  isLate: false,
  months: 4,
};

describe("textos do radar de assinaturas (spec 027)", () => {
  it("diz em quantos meses da janela a despesa apareceu", () => {
    expect(monthsText(spotify, 6)).toBe("Em 4 dos últimos 6 meses");
    expect(monthsText({ ...spotify, months: 6 }, 6)).toBe("Nos últimos 6 meses, todo mês");
  });

  it("diz a próxima cobrança, ou que ela já passou sem ser lançada (RN4)", () => {
    expect(nextChargeText(spotify)).toBe("Próxima por volta de 20 de dezembro");
    expect(nextChargeText({ ...spotify, nextChargeDate: "2026-12-05", isLate: true })).toBe(
      "Prevista para 5 de dezembro, ainda não lançada",
    );
  });

  it("conta todas as sugestões somadas, e avisa quando a lista mostra só as maiores (RN7)", () => {
    expect(totalsTitle(1, 1)).toBe("Somando a sugestão");
    expect(totalsTitle(4, 4)).toBe("Somando as 4 sugestões");
    expect(totalsTitle(60, 50)).toBe("Somando as 60 sugestões (a lista mostra as 50 maiores)");
  });

  it("junta a categoria e a conta, sem o que faltar", () => {
    expect(originText(spotify)).toBe("Lazer · Nubank");
    expect(originText({ ...spotify, categoryName: null })).toBe("Nubank");
    expect(originText({ ...spotify, categoryName: null, accountName: null })).toBeNull();
  });
});
