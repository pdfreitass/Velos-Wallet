import type { Account } from "@/features/accounts/types";
import type { Category } from "@/features/categories/types";
import { lastUsed } from "@/lib/utils/last-used";
import { todayInSaoPaulo } from "@/lib/utils/date";
import type { TransactionFormInput, TransactionFormValues } from "@/lib/validations/transactions";

import type { SaveTransactionRequest } from "./api";
import type { TransactionDetail, TransactionType } from "./types";

/** Spec 016, CA8: o "Pagar fatura" abre o formulário como transferência para o cartão. */
export type TransferPreset = { transferAccountId: string; amountCents: number };

/** A última categoria usada do tipo, se ainda existir (RN6: sugerida no lançamento). */
export function suggestedCategory(type: TransactionType, categories: Category[]): string {
  if (type === "transfer") return "";
  const remembered = lastUsed.category(type);
  return categories.some((c) => c.id === remembered && c.type === type) ? (remembered ?? "") : "";
}

/**
 * Valores iniciais. Nova: despesa, hoje, a última conta usada (ou a primeira) e a última categoria
 * de despesa. Edição: o que está salvo; "Sem categoria" vem vazio para escolher (CA12).
 */
export function initialValues(
  accounts: Account[],
  categories: Category[],
  transaction?: TransactionDetail,
  preset?: TransferPreset,
): TransactionFormInput {
  if (transaction) {
    return {
      type: transaction.type,
      amountCents: transaction.amountCents,
      date: transaction.date,
      description: transaction.description ?? "",
      accountId: transaction.accountId,
      transferAccountId: transaction.transferAccountId ?? "",
      categoryId: transaction.categoryId ?? "",
      installmentCount: transaction.installmentCount ?? 1,
    };
  }

  const remembered = lastUsed.account();
  const accountId = accounts.some((a) => a.id === remembered) ? (remembered ?? "") : (accounts[0]?.id ?? "");

  if (preset && accounts.some((a) => a.id === preset.transferAccountId)) {
    // Pagar a fatura: sai de uma conta que não é cartão (a última usada, se servir).
    const payers = accounts.filter((a) => a.type !== "creditCard" && a.id !== preset.transferAccountId);
    const from = payers.some((a) => a.id === remembered) ? (remembered ?? "") : (payers[0]?.id ?? "");
    return {
      type: "transfer",
      amountCents: preset.amountCents,
      date: todayInSaoPaulo(),
      description: "Pagamento da fatura",
      accountId: from,
      transferAccountId: preset.transferAccountId,
      categoryId: "",
      installmentCount: 1,
    };
  }

  return {
    type: "expense",
    amountCents: 0,
    date: todayInSaoPaulo(),
    description: "",
    accountId,
    transferAccountId: "",
    categoryId: suggestedCategory("expense", categories),
    installmentCount: 1,
  };
}

/**
 * O corpo da API: categoria só em despesa e receita, destino só na transferência (RN1), parcelas só
 * em despesa num cartão (spec 016, RN5).
 */
export function toRequest(values: TransactionFormValues, accounts: Account[] = []): SaveTransactionRequest {
  const isTransfer = values.type === "transfer";
  const onCard = accounts.find((a) => a.id === values.accountId)?.type === "creditCard";
  const installments = values.type === "expense" && onCard && values.installmentCount > 1 ? values.installmentCount : null;
  return {
    type: values.type,
    amountCents: values.amountCents,
    date: values.date,
    description: values.description || null,
    accountId: values.accountId,
    transferAccountId: isTransfer ? values.transferAccountId : null,
    categoryId: isTransfer ? null : values.categoryId,
    installmentCount: installments,
  };
}
