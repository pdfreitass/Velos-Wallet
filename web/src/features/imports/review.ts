import type { ImportPreviewLine, ReviewLine } from "./types";

/** Só linhas novas ou "parece lançada" podem ser marcadas (RN4, RN3). */
export function canSelect(line: ImportPreviewLine): boolean {
  return line.status === "new" || line.status === "looksDuplicate";
}

/** RN5: "parece lançada" vem desmarcada; nova vem marcada. A categoria começa na sugestão (RN6). */
export function toReviewLines(lines: ImportPreviewLine[]): ReviewLine[] {
  return lines.map((line) => ({
    ...line,
    selected: line.status === "new",
    categoryId: line.suggestedCategoryId,
  }));
}

export type ReviewSummary = {
  selected: number;
  expenseCents: number;
  incomeCents: number;
  /** Marcadas sem categoria: impedem a importação. */
  missingCategory: number;
};

export function summarize(lines: ReviewLine[]): ReviewSummary {
  const summary: ReviewSummary = {
    selected: 0,
    expenseCents: 0,
    incomeCents: 0,
    missingCategory: 0,
  };
  for (const line of lines) {
    if (!line.selected) continue;
    summary.selected += 1;
    if (line.type === "expense") summary.expenseCents += line.amountCents;
    else summary.incomeCents += line.amountCents;
    if (!line.categoryId) summary.missingCategory += 1;
  }
  return summary;
}

/** O corpo de POST /api/imports: só as marcadas. */
export function toConfirmLines(lines: ReviewLine[]) {
  return lines
    .filter((line) => line.selected && line.categoryId)
    .map((line) => ({
      importId: line.importId,
      date: line.date,
      amountCents: line.amountCents,
      type: line.type,
      description: line.description,
      categoryId: line.categoryId,
    }));
}

/** Bytes do arquivo em base64, sem o prefixo "data:...;base64,". */
export async function fileToBase64(file: Blob): Promise<string> {
  const buffer = new Uint8Array(await file.arrayBuffer());
  let binary = "";
  const chunk = 0x8000;
  for (let i = 0; i < buffer.length; i += chunk) {
    binary += String.fromCharCode(...buffer.subarray(i, i + chunk));
  }
  return btoa(binary);
}
