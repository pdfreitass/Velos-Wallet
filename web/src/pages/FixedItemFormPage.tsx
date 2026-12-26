import { useLocation, useParams } from "react-router";

import { FormPageShell, FormSkeleton } from "@/components/shared/FormPageShell";
import { LoadError } from "@/components/shared/LoadError";
import { useFixedItem } from "@/features/fixed-items/api";
import { prefillFromSubscription, type SubscriptionPrefill } from "@/features/fixed-items/fixed-text";
import { FixedItemForm } from "@/features/fixed-items/FixedItemForm";
import { ManageFixedItem } from "@/features/fixed-items/ManageFixedItem";
import { NoAccounts, WithAccountsAndCategories } from "@/features/transactions/WithAccountsAndCategories";
import { ApiError } from "@/lib/api/client";
import { ROUTES } from "@/lib/auth/routes";
import { NotFoundPage } from "@/pages/NotFoundPage";

const back = { backTo: ROUTES.fixedItems, backLabel: "Contas fixas" };

/** /contas-fixas/nova. Vinda da tela Assinaturas, chega preenchida; nada é salvo sem confirmar. */
export function NewFixedItemPage() {
  const { state } = useLocation() as { state: { subscription?: SubscriptionPrefill } | null };
  const subscription = state?.subscription;

  return (
    <FormPageShell title="Nova conta fixa" {...back}>
      <WithAccountsAndCategories>
        {(accounts, categories) =>
          accounts.length === 0 ? (
            <NoAccounts
              title="Cadastre uma conta antes"
              message="Toda conta fixa sai de uma conta, ou entra nela: corrente, poupança, dinheiro ou cartão."
            />
          ) : (
            <FixedItemForm
              accounts={accounts}
              categories={categories}
              prefill={subscription ? prefillFromSubscription(subscription, accounts, categories) : undefined}
            />
          )
        }
      </WithAccountsAndCategories>
    </FormPageShell>
  );
}

/** /contas-fixas/:id. Inexistente, de outra pessoa ou id inválido: a mesma tela de "não encontrada" (CA-seg). */
export function EditFixedItemPage() {
  const { id = "" } = useParams();
  const item = useFixedItem(id);

  if (item.isError && item.error instanceof ApiError && item.error.status === 404) {
    return <NotFoundPage title="Conta fixa não encontrada" backTo={ROUTES.fixedItems} backLabel="Ver contas fixas" />;
  }

  return (
    <FormPageShell title="Editar conta fixa" {...back}>
      {item.isPending ? (
        <FormSkeleton label="Carregando a conta fixa…" />
      ) : item.isError ? (
        <LoadError
          title="Não foi possível carregar a conta fixa"
          message="Confira sua conexão e tente de novo em instantes."
          onRetry={() => void item.refetch()}
          isRetrying={item.isFetching}
        />
      ) : (
        <WithAccountsAndCategories>
          {(accounts, categories) => (
            <>
              <FixedItemForm accounts={accounts} categories={categories} item={item.data} />
              <ManageFixedItem item={item.data} />
            </>
          )}
        </WithAccountsAndCategories>
      )}
    </FormPageShell>
  );
}
