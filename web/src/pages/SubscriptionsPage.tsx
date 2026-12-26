import { ArrowLeft, Repeat } from "lucide-react";
import { Link } from "react-router";

import { LoadError } from "@/components/shared/LoadError";
import { Skeleton } from "@/components/ui/skeleton";
import { useSubscriptionRadar } from "@/features/subscriptions/api";
import { SubscriptionList, SubscriptionTotals } from "@/features/subscriptions/SubscriptionList";
import { ROUTES } from "@/lib/auth/routes";

/**
 * Radar de assinaturas (spec 027): as despesas que se repetem todo mês nos últimos 6 meses, com o
 * total por mês e por ano. Só sugere (RN5); o atalho para as contas fixas é da spec 030.
 */
export function SubscriptionsPage() {
  const radar = useSubscriptionRadar();

  return (
    <div className="mx-auto max-w-2xl space-y-4">
      <title>Assinaturas · Velos Wallet</title>
      <Link
        to={ROUTES.home}
        className="-ml-2 inline-flex min-h-11 items-center gap-2 rounded-lg px-2 text-sm font-medium text-muted-foreground outline-none hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
      >
        <ArrowLeft className="size-4" aria-hidden="true" />
        Início
      </Link>
      <h1 className="text-3xl font-semibold tracking-tight">Assinaturas</h1>
      <p className="text-muted-foreground">
        O Velos procura despesas que se repetem todo mês com o mesmo nome e quase o mesmo valor. É só uma
        sugestão: só vira conta fixa se você cadastrar.
      </p>

      {radar.isPending ? (
        <div aria-busy="true" className="space-y-4">
          <Skeleton className="h-28 rounded-2xl" />
          <Skeleton className="h-64 rounded-2xl" />
        </div>
      ) : radar.isError ? (
        <LoadError
          title="Não foi possível carregar as assinaturas"
          message="Confira sua conexão e tente de novo em instantes."
          onRetry={() => void radar.refetch()}
          isRetrying={radar.isFetching}
        />
      ) : radar.data.items.length === 0 ? (
        <EmptyRadar windowMonths={radar.data.windowMonths} />
      ) : (
        <div className="space-y-4">
          <SubscriptionTotals data={radar.data} />
          <SubscriptionList items={radar.data.items} windowMonths={radar.data.windowMonths} />
        </div>
      )}
    </div>
  );
}

function EmptyRadar({ windowMonths }: { windowMonths: number }) {
  return (
    <div className="flex flex-col items-center gap-3 rounded-2xl border border-dashed border-border bg-card px-6 py-12 text-center">
      <span className="flex size-12 items-center justify-center rounded-full bg-secondary text-secondary-foreground">
        <Repeat className="size-6" aria-hidden="true" />
      </span>
      <h2 className="text-lg font-semibold">Nenhuma despesa se repetiu nos últimos {windowMonths} meses</h2>
      <p className="max-w-sm text-muted-foreground">
        Quando uma despesa com o mesmo nome aparecer em 3 meses ou mais, com quase o mesmo valor, ela
        aparece aqui.
      </p>
    </div>
  );
}
