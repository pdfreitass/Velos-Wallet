import { ApiError } from "@/lib/api/client";
import { toErrorAlert } from "@/lib/api/errors";

/**
 * O `validation_failed` da importação traz o motivo no campo (ex.: "Movimento 2: A data não pode
 * ser no futuro"); o texto genérico "Revise os campos destacados" não ajudaria, porque não há campos.
 */
export function importErrorMessage(error: unknown): string {
  if (error instanceof ApiError && error.code === "validation_failed") {
    const fields = error.fieldErrors;
    const first = fields.lines?.[0] ?? fields.accountId?.[0];
    if (first) return first;
  }
  return toErrorAlert(error).message;
}
