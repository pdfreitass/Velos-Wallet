import { describe, expect, it } from "vitest";

import {
  canSelect,
  fileToBase64,
  summarize,
  toConfirmLines,
  toReviewLines,
} from "./review";
import type { ImportPreviewLine } from "./types";

const base: ImportPreviewLine = {
  importId: "csv:1",
  date: "2026-11-03",
  amountCents: 4590,
  type: "expense",
  description: "Padaria",
  suggestedCategoryId: "cat-food",
  status: "new",
  problem: null,
};

describe("revisão da importação (spec 015)", () => {
  it("marca as novas, desmarca as que parecem lançadas e começa na categoria sugerida", () => {
    const lines = toReviewLines([
      base,
      { ...base, importId: "csv:2", status: "looksDuplicate" },
      { ...base, importId: "csv:3", status: "alreadyImported" },
    ]);

    expect(lines.map((l) => l.selected)).toEqual([true, false, false]);
    expect(lines[0].categoryId).toBe("cat-food");
  });

  it("só deixa marcar novas e parecidas", () => {
    expect(canSelect(base)).toBe(true);
    expect(canSelect({ ...base, status: "looksDuplicate" })).toBe(true);
    expect(canSelect({ ...base, status: "alreadyImported" })).toBe(false);
    expect(canSelect({ ...base, status: "invalid" })).toBe(false);
  });

  it("resume só as marcadas e conta as sem categoria", () => {
    const lines = toReviewLines([
      base,
      {
        ...base,
        importId: "csv:2",
        type: "income",
        amountCents: 350000,
        suggestedCategoryId: null,
      },
      { ...base, importId: "csv:3", status: "looksDuplicate" },
    ]);

    expect(summarize(lines)).toEqual({
      selected: 2,
      expenseCents: 4590,
      incomeCents: 350000,
      missingCategory: 1,
    });
  });

  it("envia só as marcadas com categoria", () => {
    const lines = toReviewLines([
      base,
      { ...base, importId: "csv:2", status: "looksDuplicate" },
    ]);

    expect(toConfirmLines(lines)).toEqual([
      {
        importId: "csv:1",
        date: "2026-11-03",
        amountCents: 4590,
        type: "expense",
        description: "Padaria",
        categoryId: "cat-food",
      },
    ]);
  });

  it("converte o arquivo em base64 sem alterar os bytes (acentos em 1252 incluídos)", async () => {
    const bytes = new Uint8Array([0x50, 0xe3, 0x6f, 0x0a]); // "Pão\n" em Windows-1252
    expect(await fileToBase64(new Blob([bytes]))).toBe("UONvCg==");
  });
});
