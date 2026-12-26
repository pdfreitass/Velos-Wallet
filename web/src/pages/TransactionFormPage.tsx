import { useParams, useSearchParams } from "react-router";

import { FormPageShell, FormSkeleton } from "@/components/shared/FormPageShell";
import { LoadError } from "@/components/shared/LoadError";
import { useTransaction } from "@/features/transactions/api";
import { DeleteTransactionDialog } from "@/features/transactions/DeleteTransactionDialog";
import type { TransferPreset } from "@/features/transactions/form-values";
import { TransactionForm } from "@/features/transactions/TransactionForm";
import { NoAccounts, WithAccountsAndCategories } from "@/features/transactions/WithAccountsAndCategories";
import { ApiError } from "@/lib/api/client";
import { ROUTES } from "@/lib/auth/routes";
import { NotFoundPage } from "@/pages/NotFoundPage";

const back = { backTo: ROUTES.transactions, backLabel: "Transações" };

/** /transacoes/nova. Sem nenhuma conta, pede para cadastrar uma antes. */
export function NewTransactionPage() {
  const [params] = useSearchParams();
  const preset = readPreset(params);
  return (
    <FormPageShell title="Nova transação" {...back}>
      <WithAccountsAndCategories>
        {(accounts, categories) =>
          accounts.length === 0 ? (
            <NoAccounts
              title="Cadastre uma conta antes de lançar"
              message="Toda transação acontece numa conta: corrente, poupança, dinheiro ou cartão."
            />
          ) : (
            <TransactionForm accounts={accounts} categories={categories} preset={preset} />
          )
        }
      </WithAccountsAndCategories>
    </FormPageShell>
  );
}

/**
 * /transacoes/:id. Inexistente, de outra pessoa ou id inválido: a API responde o mesmo 404, e a
 * tela mostra o mesmo "não encontrada" (CA11), sem revelar se a transação existe.
 */
export function EditTransactionPage() {
  const { id = "" } = useParams();
  const transaction = useTransaction(id);

  if (transaction.isError && transaction.error instanceof ApiError && transaction.error.status === 404) {
    return <NotFoundPage title="Transação não encontrada" backTo={ROUTES.transactions} backLabel="Ver transações" />;
  }

  return (
    <FormPageShell title="Editar transação" {...back}>
      {transaction.isPending ? (
        <FormSkeleton label="Carregando a transação…" />
      ) : transaction.isError ? (
        <LoadError
          title="Não foi possível carregar a transação"
          message="Confira sua conexão e tente de novo em instantes."
          onRetry={() => void transaction.refetch()}
          isRetrying={transaction.isFetching}
        />
      ) : (
        <WithAccountsAndCategories>
          {(accounts, categories) => (
            <TransactionForm
              accounts={accounts}
              categories={categories}
              transaction={transaction.data}
              footer={<DeleteTransactionDialog transaction={transaction.data} />}
            />
          )}
        </WithAccountsAndCategories>
      )}
    </FormPageShell>
  );
}

/**
 * "?tipo=transferencia&para=<id>&valor=<centavos>": o botão "Pagar fatura" (spec 016, CA8) abre o
 * formulário já como transferência para o cartão. Só preenche; o usuário confere e salva.
 */
function readPreset(params: URLSearchParams): TransferPreset | undefined {
  if (params.get("tipo") !== "transferencia") return undefined;
  const to = params.get("para");
  if (!to) return undefined;
  const amount = Number(params.get("valor"));
  return { transferAccountId: to, amountCents: Number.isSafeInteger(amount) && amount > 0 ? amount : 0 };
}
