import { ArrowLeft, CalendarClock, Plus } from "lucide-react";
import { Link } from "react-router";
import { cn } from "cn";

import { LoadError } from "@/components/shared/LoadError";
import { buttonVariants } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { useFixedMonth } from "@/features/fixed-items/api";
import { FixedMonthView } from "@/features/fixed-items/FixedMonthView";
import { FIXED_TITLE_ID } from "@/features/fixed-items/types";
import { ROUTES } from "@/lib/auth/routes";

/** /contas-fixas (spec 030): o que se repete todo mês, o que já foi feito e o que ainda falta. */
export function FixedItemsPage() {
  const fixed = useFixedMonth();
  const isEmpty = fixed.isSuccess && fixed.data.previous.length + fixed.data.items.length + fixed.data.inactive.length === 0;

  return (
    <div className="mx-auto max-w-2xl space-y-4 lg:mx-0">
      <title>Contas fixas · Velos Wallet</title>
      <Link
        to={ROUTES.home}
        className="-ml-2 inline-flex min-h-11 items-center gap-2 rounded-lg px-2 text-sm font-medium text-muted-foreground outline-none hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
      >
        <ArrowLeft className="size-4" aria-hidden="true" />
        Início
      </Link>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 id={FIXED_TITLE_ID} tabIndex={-1} className="rounded-lg text-3xl font-semibold tracking-tight outline-none focus-visible:ring-3 focus-visible:ring-ring/50">Contas fixas</h1>
        {isEmpty ? null : (
          <Link to={ROUTES.newFixedItem} className={cn(buttonVariants(), "h-11 px-4 text-base")}>
            <Plus aria-hidden="true" />
            Nova
            <span className="sr-only"> conta fixa</span>
          </Link>
        )}
      </div>
      <p className="text-muted-foreground">
        O que se repete todo mês. Só entra no saldo quando você confirma: o Velos nunca lança nem paga sozinho.
      </p>

      {fixed.isPending ? (
        <div aria-busy="true" className="space-y-4">
          <span role="status" className="sr-only">
            Carregando suas contas fixas…
          </span>
          <Skeleton className="h-24 rounded-2xl" />
          <Skeleton className="h-64 rounded-2xl" />
        </div>
      ) : fixed.isError ? (
        <LoadError
          title="Não foi possível carregar as contas fixas"
          message="Confira sua conexão e tente de novo em instantes."
          onRetry={() => void fixed.refetch()}
          isRetrying={fixed.isFetching}
        />
      ) : isEmpty ? (
        <NoFixedItems />
      ) : (
        <FixedMonthView data={fixed.data} />
      )}
    </div>
  );
}

function NoFixedItems() {
  return (
    <div className="flex flex-col items-center gap-3 rounded-2xl border border-dashed border-border bg-card px-6 py-12 text-center">
      <span className="flex size-12 items-center justify-center rounded-full bg-secondary text-secondary-foreground">
        <CalendarClock className="size-6" aria-hidden="true" />
      </span>
      <h2 className="text-lg font-semibold">Nenhuma conta fixa ainda</h2>
      <p className="max-w-sm text-muted-foreground">
        Cadastre uma vez a academia, o aluguel ou o salário e veja todo mês o que ainda falta.
      </p>
      <Link to={ROUTES.newFixedItem} className={cn(buttonVariants(), "mt-1 h-11 px-5 text-base")}>
        <Plus aria-hidden="true" />
        Cadastrar conta fixa
      </Link>
      <Link
        to={ROUTES.subscriptions}
        className="inline-flex min-h-11 items-center rounded-lg px-2 text-sm font-medium underline underline-offset-3 outline-none hover:text-primary focus-visible:ring-3 focus-visible:ring-ring/50"
      >
        Ver o que já se repete nos meus gastos
      </Link>
    </div>
  );
}
