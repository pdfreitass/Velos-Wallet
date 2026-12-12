import type { CSSProperties } from "react";
import { ArrowLeft, CalendarX2, ChevronLeft, ChevronRight } from "lucide-react";
import { Link, useSearchParams } from "react-router";
import { cn } from "cn";

import { CategoryIcon } from "@/components/shared/CategoryBadge";
import { LoadError } from "@/components/shared/LoadError";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { categoryColorVar } from "@/features/categories/catalog";
import { useWeekSummary, type CategorySpending, type WeekSummary } from "@/features/dashboard/api";
import { expenseComparison } from "@/features/dashboard/comparison";
import { PeriodSummary } from "@/features/dashboard/PeriodSummary";
import { ROUTES } from "@/lib/auth/routes";
import { formatSignedCurrency } from "@/lib/utils/currency";
import { currentMondayInSaoPaulo, formatWeekRange, isWeekStart, shiftWeek } from "@/lib/utils/date";

/** A segunda de início vem na URL (o link da notificação de segunda leva a ela). */
const START_PARAM = "inicio";

/**
 * Resumo da semana (spec 024, parte c): receitas, despesas, resultado, as 3 categorias com mais gasto
 * e a comparação com a semana anterior. Abre na semana passada (decisão 5); › vai até a semana de
 * hoje, "Esta semana (até hoje)", nunca ao futuro.
 */
export function WeekSummaryPage() {
  const [params, setParams] = useSearchParams();
  const startParam = params.get(START_PARAM);
  const start = isWeekStart(startParam) ? startParam : shiftWeek(currentMondayInSaoPaulo(), -1);
  const week = useWeekSummary(start);
  const changeWeek = (value: string) => setParams({ [START_PARAM]: value }, { replace: true });

  return (
    <div className="mx-auto max-w-2xl space-y-4">
      <title>Resumo da semana · Velos Wallet</title>
      <Link
        to={ROUTES.home}
        className="-ml-2 inline-flex min-h-11 items-center gap-2 rounded-lg px-2 text-sm font-medium text-muted-foreground outline-none hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
      >
        <ArrowLeft className="size-4" aria-hidden="true" />
        Início
      </Link>
      <h1 className="text-3xl font-semibold tracking-tight">Resumo da semana</h1>

      <WeekSwitcher start={start} onChange={changeWeek} />

      {week.isPending ? (
        <div aria-busy="true" className="space-y-4">
          <Skeleton className="h-44 rounded-2xl" />
          <Skeleton className="h-56 rounded-2xl" />
        </div>
      ) : week.isError ? (
        <LoadError
          title="Não foi possível carregar o resumo"
          message="Confira sua conexão e tente de novo em instantes."
          onRetry={() => void week.refetch()}
          isRetrying={week.isFetching}
        />
      ) : (
        <div className={cn("space-y-4 transition-opacity", week.isPlaceholderData && "opacity-60")} aria-busy={week.isPlaceholderData}>
          {week.data.hasEntries ? <WeekContent data={week.data} /> : <EmptyWeek isCurrentWeek={week.data.isCurrentWeek} />}
        </div>
      )}
    </div>
  );
}

function WeekSwitcher({ start, onChange }: { start: string; onChange: (start: string) => void }) {
  const previous = shiftWeek(start, -1);
  const next = shiftWeek(start, 1);
  const isCurrent = start >= currentMondayInSaoPaulo();

  return (
    <div className="flex items-center justify-between gap-2 rounded-xl border border-border bg-card p-1">
      <Button
        variant="ghost"
        size="icon"
        className="size-11"
        aria-label={`Semana anterior, ${formatWeekRange(previous)}`}
        disabled={!isWeekStart(previous)}
        onClick={() => onChange(previous)}
      >
        <ChevronLeft className="size-5" aria-hidden="true" />
      </Button>
      <div className="flex min-w-0 flex-col items-center text-center" aria-live="polite">
        <h2 className="text-base font-semibold">{isCurrent ? "Esta semana (até hoje)" : formatWeekRange(start)}</h2>
        {isCurrent ? <span className="text-xs text-muted-foreground">{formatWeekRange(start)}</span> : null}
      </div>
      <Button
        variant="ghost"
        size="icon"
        className="size-11"
        aria-label={`Próxima semana, ${formatWeekRange(next)}`}
        disabled={isCurrent}
        onClick={() => onChange(next)}
      >
        <ChevronRight className="size-5" aria-hidden="true" />
      </Button>
    </div>
  );
}

function WeekContent({ data }: { data: WeekSummary }) {
  // Como no mês (decisão 2): a semana de hoje ainda não fechou, então não compara.
  const comparison =
    !data.isCurrentWeek && data.previousExpenseCents !== null
      ? expenseComparison(data.expenseCents, data.previousExpenseCents, "na semana anterior")
      : null;

  return (
    <>
      <PeriodSummary
        incomeCents={data.incomeCents}
        expenseCents={data.expenseCents}
        netCents={data.netCents}
        resultLabel="Resultado da semana"
        comparison={comparison}
      />
      <section aria-labelledby="top-categories" className="rounded-2xl border border-border bg-card p-5">
        <h2 id="top-categories" className="mb-3 font-semibold">
          Onde você mais gastou
        </h2>
        {data.categories.length === 0 ? (
          <p className="text-muted-foreground">Nenhuma despesa nesta semana.</p>
        ) : (
          <ol className="space-y-1">
            {data.categories.map((item) => (
              <li key={item.categoryId ?? "none"}>
                <TopCategory item={item} totalCents={data.expenseCents} />
              </li>
            ))}
          </ol>
        )}
      </section>
    </>
  );
}

function TopCategory({ item, totalCents }: { item: CategorySpending; totalCents: number }) {
  // Porcentagem só de exibição: o valor em centavos veio somado do banco.
  const percent = totalCents > 0 ? Math.round((item.amountCents * 100) / totalCents) : 0;
  const percentLabel = percent === 0 && item.amountCents > 0 ? "<1%" : `${percent}%`;
  const color = item.color ? categoryColorVar(item.color) : "var(--muted-foreground)";

  return (
    <div style={{ "--category": color } as CSSProperties} className="flex min-h-14 items-center gap-3 py-2">
      {item.icon && item.color ? (
        <CategoryIcon color={item.color} icon={item.icon} />
      ) : (
        <span
          aria-hidden="true"
          className="flex size-9 shrink-0 items-center justify-center rounded-full bg-secondary text-sm text-secondary-foreground"
        >
          ?
        </span>
      )}
      <span className="min-w-0 flex-1 space-y-1.5">
        <span className="flex items-baseline justify-between gap-3">
          <span className="truncate font-medium">{item.name ?? "Sem categoria"}</span>
          <span className="shrink-0 text-sm tabular-nums">
            <span className="font-semibold text-expense">{formatSignedCurrency(item.amountCents, "out")}</span>
            <span className="ml-2 text-muted-foreground">{percentLabel}</span>
          </span>
        </span>
        <span className="block h-2 overflow-hidden rounded-full bg-muted" aria-hidden="true">
          <span className="block h-full rounded-full bg-(--category)" style={{ width: `${Math.max(percent, 2)}%` }} />
        </span>
      </span>
    </div>
  );
}

function EmptyWeek({ isCurrentWeek }: { isCurrentWeek: boolean }) {
  return (
    <div className="flex flex-col items-center gap-3 rounded-2xl border border-dashed border-border bg-card px-6 py-12 text-center">
      <span className="flex size-12 items-center justify-center rounded-full bg-secondary text-secondary-foreground">
        <CalendarX2 className="size-6" aria-hidden="true" />
      </span>
      <h2 className="text-lg font-semibold">{isCurrentWeek ? "Nada lançado nesta semana ainda" : "Nenhum lançamento nesta semana"}</h2>
      <p className="max-w-sm text-muted-foreground">Receitas e despesas lançadas nestes dias aparecem aqui. Transferências não contam.</p>
    </div>
  );
}
