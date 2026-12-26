import { CalendarRange, Plus, Repeat } from "lucide-react";
import { Link, useSearchParams } from "react-router";
import { cn } from "cn";

import { LoadError } from "@/components/shared/LoadError";
import { buttonVariants } from "@/components/ui/button";
import { useCurrentUser } from "@/features/auth/api";
import { InvoicesHomeBlock } from "@/features/cards/InvoicesHomeBlock";
import { useDashboard, type Dashboard } from "@/features/dashboard/api";
import { BalanceCards } from "@/features/dashboard/BalanceCards";
import { CategorySpending } from "@/features/dashboard/CategorySpending";
import { DashboardSkeleton, FirstSteps } from "@/features/dashboard/DashboardStates";
import { FixedHomeBlock } from "@/features/fixed-items/FixedHomeBlock";
import { GoalsHomeBlock } from "@/features/goals/GoalsHomeBlock";
import { IndicatorsHomeBlock } from "@/features/indicators/IndicatorsHomeBlock";
import { LimitsHomeBlock } from "@/features/limits/LimitsHomeBlock";
import { expenseComparison } from "@/features/dashboard/comparison";
import { PeriodSummary } from "@/features/dashboard/PeriodSummary";
import { MonthSwitcher } from "@/features/transactions/MonthSwitcher";
import { MONTH_PARAM } from "@/features/transactions/types";
import { ROUTES } from "@/lib/auth/routes";
import { currentMonthKey, formatMonthWord, isMonthKey } from "@/lib/utils/date";

/**
 * Início = dashboard (spec 005). Saldos de hoje à esquerda; o mês (com ‹ › e `?mes=`) e os gastos
 * por categoria à direita no desktop. A casca (navegação, tema e Sair) vem do AppLayout.
 */
export function PanelPage() {
  const me = useCurrentUser();
  const firstName = me.data?.name.split(" ")[0] ?? "";
  const [params, setParams] = useSearchParams();
  const monthParam = params.get(MONTH_PARAM);
  const month = isMonthKey(monthParam) ? monthParam : currentMonthKey();
  const dashboard = useDashboard(month);
  const changeMonth = (value: string) => setParams({ [MONTH_PARAM]: value }, { replace: true });
  const greeting = firstName ? `Olá, ${firstName}` : "Olá";

  return (
    <div className="mx-auto max-w-2xl lg:mx-0 lg:max-w-5xl">
      <title>Início · Velos Wallet</title>
      <div className="mb-6 flex items-center justify-between gap-4">
        <h1 className="text-3xl font-semibold tracking-tight">{greeting}</h1>
        <Link to={ROUTES.newTransaction} className={cn(buttonVariants(), "h-11 px-4 text-base lg:hidden")}>
          <Plus aria-hidden="true" />
          Lançar
          <span className="sr-only"> nova transação</span>
        </Link>
      </div>

      {dashboard.isPending ? (
        <DashboardSkeleton />
      ) : dashboard.isError ? (
        // O seletor de mês continua na tela: se um mês falhar, dá para voltar a outro.
        <div className="space-y-3 lg:max-w-[calc(50%-0.75rem)] lg:ml-auto">
          <MonthSwitcher month={month} onChange={changeMonth} />
          <LoadError
            title="Não foi possível carregar o resumo"
            message="Confira sua conexão e tente de novo em instantes."
            onRetry={() => void dashboard.refetch()}
            isRetrying={dashboard.isFetching}
          />
        </div>
      ) : dashboard.data.accountCount + dashboard.data.creditCardCount === 0 ? (
        <FirstSteps />
      ) : (
        <DashboardContent
          data={dashboard.data}
          month={month}
          isStale={dashboard.isPlaceholderData}
          onMonthChange={changeMonth}
        />
      )}
    </div>
  );
}

type DashboardContentProps = {
  data: Dashboard;
  month: string;
  isStale: boolean;
  onMonthChange: (month: string) => void;
};

/** Spec 024 (c), RN7: "R$ X a menos de despesas que em outubro"; a API só manda o mês anterior em mês fechado. */
function monthComparison(data: Dashboard): string | null {
  if (!data.previousMonth) return null;
  return expenseComparison(
    data.expenseCents,
    data.previousMonth.expenseCents,
    `em ${formatMonthWord(data.previousMonth.month)}`,
  );
}

function DashboardContent({ data, month, isStale, onMonthChange }: DashboardContentProps) {
  return (
    <div className="grid grid-cols-1 gap-6 lg:grid-cols-2 lg:items-start">
      <div className="space-y-6">
        <BalanceCards data={data} />
        {/* Spec 023: a próxima fatura de cada cartão. Só monta com cartão, para não piscar o esqueleto. */}
        {data.creditCardCount > 0 ? <InvoicesHomeBlock /> : null}
        {/* RN9 da spec 006: as metas ficam junto dos saldos, no que é "hoje" (o mês fica à direita). */}
        <GoalsHomeBlock />
        {/* Spec 019: informação pública do mercado, depois do que é da pessoa. */}
        <IndicatorsHomeBlock />
      </div>
      <div className={cn("space-y-3 transition-opacity", isStale && "opacity-60")} aria-busy={isStale}>
        <MonthSwitcher month={month} onChange={onMonthChange} />
        <PeriodSummary
          incomeCents={data.incomeCents}
          expenseCents={data.expenseCents}
          netCents={data.netCents}
          resultLabel="Resultado do mês"
          comparison={monthComparison(data)}
        />
        {/* Spec 030: o que ainda falta pagar; só no mês corrente. */}
        {month === currentMonthKey() ? <FixedHomeBlock /> : null}
        {/* Spec 029: só no mês corrente, porque não há histórico de limites. */}
        {month === currentMonthKey() ? <LimitsHomeBlock /> : null}
        <Link
          to={ROUTES.weekSummary}
          className="flex min-h-11 items-center justify-center gap-2 rounded-xl border border-border bg-card px-3 text-sm font-medium outline-none hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
        >
          <CalendarRange className="size-4" aria-hidden="true" />
          Ver resumo da semana
        </Link>
        {/* Spec 027: o radar de assinaturas. */}
        <Link
          to={ROUTES.subscriptions}
          className="flex min-h-11 items-center justify-center gap-2 rounded-xl border border-border bg-card px-3 text-sm font-medium outline-none hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
        >
          <Repeat className="size-4" aria-hidden="true" />
          Ver assinaturas que se repetem
        </Link>
        <CategorySpending data={data} />
      </div>
    </div>
  );
}
