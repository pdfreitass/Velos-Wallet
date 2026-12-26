import type { ReactNode } from "react";
import { Plus, Wallet } from "lucide-react";
import { Link } from "react-router";
import { cn } from "cn";

import { FormSkeleton } from "@/components/shared/FormPageShell";
import { LoadError } from "@/components/shared/LoadError";
import { buttonVariants } from "@/components/ui/button";
import { useAccounts } from "@/features/accounts/api";
import type { Account } from "@/features/accounts/types";
import { useCategories } from "@/features/categories/api";
import type { Category } from "@/features/categories/types";
import { ROUTES } from "@/lib/auth/routes";

/** O formulário precisa das contas e das categorias para montar os campos e as sugestões. */
export function WithAccountsAndCategories({ children }: { children: (accounts: Account[], categories: Category[]) => ReactNode }) {
  const accounts = useAccounts();
  const categories = useCategories();

  if (accounts.isPending || categories.isPending) return <FormSkeleton label="Carregando o formulário…" />;
  if (accounts.isError || categories.isError) {
    return (
      <LoadError
        title="Não foi possível carregar o formulário"
        message="Confira sua conexão e tente de novo em instantes."
        onRetry={() => {
          void accounts.refetch();
          void categories.refetch();
        }}
        isRetrying={accounts.isFetching || categories.isFetching}
      />
    );
  }

  return children(accounts.data, categories.data);
}

/** Sem nenhuma conta, o formulário não tem onde lançar: pede para cadastrar uma antes. */
export function NoAccounts({ title, message }: { title: string; message: string }) {
  return (
    <div className="flex flex-col items-center gap-3 rounded-xl border border-dashed border-border bg-card px-6 py-12 text-center">
      <span className="flex size-12 items-center justify-center rounded-full bg-secondary text-secondary-foreground">
        <Wallet className="size-6" aria-hidden="true" />
      </span>
      <h2 className="text-lg font-semibold">{title}</h2>
      <p className="max-w-sm text-muted-foreground">{message}</p>
      <Link to={ROUTES.newAccount} className={cn(buttonVariants(), "mt-1 h-11 px-5 text-base")}>
        <Plus aria-hidden="true" />
        Adicionar conta
      </Link>
    </div>
  );
}
