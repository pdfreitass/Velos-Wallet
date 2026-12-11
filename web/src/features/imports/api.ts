import { useMutation, useQueryClient } from "@tanstack/react-query";

import { invalidateMoney } from "@/features/transactions/api";
import { api } from "@/lib/api/client";

import type { ImportOutcome, ImportPreview } from "./types";

export type PreviewImportRequest = {
  accountId: string;
  contentBase64: string;
  positiveIsExpense: boolean;
};

export type ConfirmImportRequest = {
  accountId: string;
  lines: {
    importId: string;
    date: string;
    amountCents: number;
    type: "expense" | "income";
    description: string | null;
    categoryId: string | null;
  }[];
};

/** Passo 1: a API lê o arquivo e devolve a revisão. Não grava nada. */
export function usePreviewImport() {
  return useMutation({
    mutationFn: (body: PreviewImportRequest) =>
      api<ImportPreview>("/api/imports/preview", { method: "POST", body }),
  });
}

/** Passo 2: grava as marcadas, tudo ou nada; saldos, mês e Início são buscados de novo. */
export function useConfirmImport() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: ConfirmImportRequest) =>
      api<ImportOutcome>("/api/imports", { method: "POST", body }),
    onSuccess: () => invalidateMoney(queryClient),
  });
}
