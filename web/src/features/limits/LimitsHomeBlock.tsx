import { CircleAlert, Gauge } from "lucide-react";
import { Link } from "react-router";

import { CategoryBadge } from "@/components/shared/CategoryBadge";
import { Skeleton } from "@/components/ui/skeleton";
import { ROUTES } from "@/lib/auth/routes";

import { useMonthLimits } from "./api";
import { LimitBar } from "./LimitBar";
import { hasLimit, HOME_LIMITS_COUNT } from "./types";

/**
 * Bloco "Limites do mês" do Início (RN4): as 3 categorias mais perto do limite. Só no mês corrente, porque não há
 * histórico de limites. Sem limite nenhum, fica só o link. Erro aqui não derruba o resto do painel.
 */
export function LimitsHomeBlock() {
  const limits = useMonthLimits();
  const top = limits.data?.items.filter(hasLimit).slice(0, HOME_LIMITS_COUNT) ?? [];

  if (limits.isPending) return <Skeleton className="h-11 rounded-xl" />;

  if (limits.isError) {
    return (
      <p role="alert" className="flex items-center gap-2 rounded-xl border border-border bg-card px-4 py-3 text-sm">
        <CircleAlert className="size-4 shrink-0 text-destructive" aria-hidden="true" />
        Não foi possível carregar seus limites agora.
      </p>
    );
  }

  if (top.length === 0) {
    return (
      <Link
        to={ROUTES.limits}
        className="flex min-h-11 items-center justify-center gap-2 rounded-xl border border-border bg-card px-3 text-sm font-medium outline-none hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
      >
        <Gauge className="size-4" aria-hidden="true" />
        Definir limites de gasto
      </Link>
    );
  }

  return (
    <section aria-labelledby="limites-inicio" className="space-y-2">
      <div className="flex items-baseline justify-between gap-3 px-1">
        <h2 id="limites-inicio" className="text-xs font-semibold tracking-wider text-muted-foreground uppercase">
          Limites do mês
        </h2>
        <Link
          to={ROUTES.limits}
          className="-mr-2 inline-flex min-h-11 items-center rounded-lg px-2 text-sm font-medium text-foreground underline underline-offset-3 outline-none hover:text-primary focus-visible:ring-3 focus-visible:ring-ring/50"
        >
          Ver todos
          <span className="sr-only"> os limites</span>
        </Link>
      </div>
      <ul className="divide-y divide-border rounded-xl border border-border bg-card">
        {top.map((item) => (
          <li key={item.categoryId} className="space-y-2 p-3.5">
            <CategoryBadge name={item.name} color={item.color} icon={item.icon} className="max-w-full font-medium" />
            <LimitBar item={item} />
          </li>
        ))}
      </ul>
    </section>
  );
}
