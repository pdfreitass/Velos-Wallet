import { ArrowLeft, Gauge } from "lucide-react";
import { Link } from "react-router";
import { cn } from "cn";

import { LoadError } from "@/components/shared/LoadError";
import { buttonVariants } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { useMonthLimits } from "@/features/limits/api";
import { LimitList } from "@/features/limits/LimitList";
import { ROUTES } from "@/lib/auth/routes";
import { formatMonthName } from "@/lib/utils/date";

/** /limites (spec 029): quanto a pessoa quer gastar por mês em cada categoria de despesa. */
export function LimitsPage() {
  const limits = useMonthLimits();

  return (
    <div className="mx-auto max-w-2xl space-y-4 lg:mx-0">
      <title>Limites de gasto · Velos Wallet</title>
      <Link
        to={ROUTES.categories}
        className="-ml-2 inline-flex min-h-11 items-center gap-2 rounded-lg px-2 text-sm font-medium text-muted-foreground outline-none hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
      >
        <ArrowLeft className="size-4" aria-hidden="true" />
        Categorias
      </Link>
      <h1 className="text-3xl font-semibold tracking-tight">Limites de gasto</h1>
      <p className="text-muted-foreground">
        Escolha quanto quer gastar por mês em cada categoria. O Velos só mostra quanto falta: nenhum gasto é bloqueado.
      </p>

      {limits.isPending ? (
        <div aria-busy="true" className="space-y-4">
          <span role="status" className="sr-only">
            Carregando seus limites…
          </span>
          <Skeleton className="h-32 rounded-2xl" />
          <Skeleton className="h-64 rounded-2xl" />
        </div>
      ) : limits.isError ? (
        <LoadError
          title="Não foi possível carregar os limites"
          message="Confira sua conexão e tente de novo em instantes."
          onRetry={() => void limits.refetch()}
          isRetrying={limits.isFetching}
        />
      ) : limits.data.items.length === 0 ? (
        <NoExpenseCategories />
      ) : (
        <>
          <p className="text-sm font-medium">Gastos de {formatMonthName(limits.data.month)}</p>
          <LimitList items={limits.data.items} />
        </>
      )}
    </div>
  );
}

function NoExpenseCategories() {
  return (
    <div className="flex flex-col items-center gap-3 rounded-2xl border border-dashed border-border bg-card px-6 py-12 text-center">
      <span className="flex size-12 items-center justify-center rounded-full bg-secondary text-secondary-foreground">
        <Gauge className="size-6" aria-hidden="true" />
      </span>
      <h2 className="text-lg font-semibold">Você não tem categorias de despesa</h2>
      <p className="max-w-sm text-muted-foreground">Crie uma categoria de despesa para poder definir um limite.</p>
      <Link to={ROUTES.newCategory} className={cn(buttonVariants(), "mt-1 h-11 px-5 text-base")}>
        Criar categoria
      </Link>
    </div>
  );
}
