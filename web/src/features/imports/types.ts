import type { TransactionType } from "@/features/transactions/types";

/** Spec 015, RN3 a RN5. Mesmos valores do enum da API (camelCase). */
export type ImportLineStatus =
  "new" | "alreadyImported" | "looksDuplicate" | "invalid";

export type ImportPreviewLine = {
  importId: string;
  /** "yyyy-MM-dd". */
  date: string;
  /** Sempre positivo: o sentido vem do tipo. */
  amountCents: number;
  type: Extract<TransactionType, "expense" | "income">;
  description: string | null;
  /** O nome sem data, hora e código; igual nas linhas da mesma loja. Nulo quando não há nome. */
  nameKey: string | null;
  /** Nulo para uma loja nunca vista (RN6). */
  suggestedCategoryId: string | null;
  status: ImportLineStatus;
  problem: string | null;
};

export type ImportPreview = {
  format: "ofx" | "csv";
  lines: ImportPreviewLine[];
};

export type ImportOutcome = { imported: number; skipped: number };

/** Estado de uma linha na revisão: marcada e com a categoria escolhida. */
export type ReviewLine = ImportPreviewLine & {
  selected: boolean;
  categoryId: string | null;
  /** A pessoa escolheu a categoria desta linha: a escolha de outra não a altera (RN9). */
  chosen: boolean;
};

export const MAX_FILE_BYTES = 1024 * 1024;
