import { z } from "zod";

import { nameSchema } from "./auth";

/** Spec 014: o mesmo nome do cadastro (2 a 80 letras). Quem decide é a API. */
export const profileNameSchema = z.object({ name: nameSchema });

/** A palavra que a pessoa digita para encerrar a conta (RN4). A senha é o que o servidor exige. */
export const CLOSE_ACCOUNT_WORD = "ENCERRAR";

export function confirmsClosing(typed: string): boolean {
  return typed.trim().toUpperCase() === CLOSE_ACCOUNT_WORD;
}

/** Nome do arquivo no Content-Disposition, só com caracteres seguros para salvar no disco. */
export function downloadFileName(disposition: string | null, fallback: string): string {
  const match = /filename="?([^";]+)"?/i.exec(disposition ?? "");
  const name = match?.[1]?.trim();
  return name ? name.replace(/[^\w.-]/g, "_") : fallback;
}
