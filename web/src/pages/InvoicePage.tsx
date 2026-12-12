import { ChevronLeft, ChevronRight, Settings2 } from "lucide-react";
import { Link, useParams, useSearchParams } from "react-router";
import { cn } from "cn";

import { LoadError } from "@/components/shared/LoadError";
import { Button, buttonVariants } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { useInvoice } from "@/features/cards/api";
import { InvoiceItems } from "@/features/cards/InvoiceItems";
import { InvoiceSummary } from "@/features/cards/InvoiceSummary";
import { CARD_DAYS_MISSING, type Invoice } from "@/features/cards/types";
import { ApiError } from "@/lib/api/client";
import { accountPath, ROUTES } from "@/lib/auth/routes";
import { formatMonthLabel, formatMonthName, isMonthKey, shiftMonth } from "@/lib/utils/date";
import { MAX_INSTALLMENTS } from "@/lib/validations/transactions";
import { NotFoundPage } from "@/pages/NotFoundPage";

/**
 * /contas/:id/fatura?mes=yyyy-MM (spec 016). Sem `mes`, a mesma fatura que o Início mostra (spec 025,
 * RN8): a fechada enquanto falta pagar e não venceu; depois, a aberta. Inexistente, de outra pessoa ou
 * que não é cartão: o mesmo "não encontrado".
 */
export function InvoicePage() {
  const { id = "" } = useParams();
  const [params, setParams] = useSearchParams();
  const monthParam = params.get("mes");
  const invoice = useInvoice(id, isMonthKey(monthParam) ? monthParam : null);
  const error = invoice.error instanceof ApiError ? invoice.error : null;

  if (error?.status === 404) {
    return <NotFoundPage title="Cartão não encontrado" backTo={ROUTES.accounts} backLabel="Ver minhas contas" />;
  }

  return (
    <div className="mx-auto max-w-lg space-y-6 lg:mx-0">
      <title>Fatura · Velos Wallet</title>
      <div>
        <Link
          to={ROUTES.accounts}
          className="-ml-2 inline-flex min-h-11 items-center gap-1 rounded-lg px-2 text-muted-foreground outline-none hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
        >
          <ChevronLeft className="size-5" aria-hidden="true" />
          Contas
        </Link>
        <h1 className="mt-2 text-3xl font-semibold tracking-tight">
          Fatura{invoice.data ? <span className="block text-lg text-muted-foreground">{invoice.data.accountName}</span> : null}
        </h1>
      </div>

      {invoice.isPending ? (
        <InvoiceSkeleton />
      ) : error?.code === CARD_DAYS_MISSING ? (
        <DaysMissing accountId={id} />
      ) : invoice.isError ? (
        <LoadError
          title="Não foi possível carregar a fatura"
          message="Confira sua conexão e tente de novo em instantes."
          onRetry={() => void invoice.refetch()}
          isRetrying={invoice.isFetching}
        />
      ) : (
        <div className={cn("space-y-6 transition-opacity", invoice.isPlaceholderData && "opacity-60")} aria-busy={invoice.isPlaceholderData}>
          <InvoiceMonthSwitcher invoice={invoice.data} onChange={(month) => setParams({ mes: month }, { replace: true })} />
          <InvoiceSummary invoice={invoice.data} />
          <InvoiceItems items={invoice.data.items} payments={invoice.data.payments} />
        </div>
      )}
    </div>
  );
}

/** ‹ Fatura de janeiro de 2027 ›, até 24 meses depois da aberta (as parcelas futuras). */
function InvoiceMonthSwitcher({ invoice, onChange }: { invoice: Invoice; onChange: (month: string) => void }) {
  const previous = shiftMonth(invoice.month, -1);
  const next = shiftMonth(invoice.month, 1);
  const isLast = invoice.month >= shiftMonth(invoice.openMonth, MAX_INSTALLMENTS);

  return (
    <div className="flex items-center justify-between gap-2 rounded-xl border border-border bg-card p-1">
      <Button variant="ghost" size="icon" className="size-11" aria-label={`Fatura de ${formatMonthName(previous)}`} onClick={() => onChange(previous)}>
        <ChevronLeft className="size-5" aria-hidden="true" />
      </Button>
      <h2 className="text-base font-semibold" aria-live="polite">
        {formatMonthLabel(`${invoice.month}-01`)}
      </h2>
      <Button
        variant="ghost"
        size="icon"
        className="size-11"
        aria-label={`Fatura de ${formatMonthName(next)}`}
        disabled={isLast}
        onClick={() => onChange(next)}
      >
        <ChevronRight className="size-5" aria-hidden="true" />
      </Button>
    </div>
  );
}

function DaysMissing({ accountId }: { accountId: string }) {
  return (
    <div className="flex flex-col items-center gap-3 rounded-xl border border-dashed border-border bg-card px-6 py-12 text-center">
      <span className="flex size-12 items-center justify-center rounded-full bg-secondary text-secondary-foreground">
        <Settings2 className="size-6" aria-hidden="true" />
      </span>
      <h2 className="text-lg font-semibold">Falta o fechamento e o vencimento</h2>
      <p className="max-w-sm text-muted-foreground">
        Informe os dois dias do cartão para o Velos montar a fatura de cada mês.
      </p>
      <Link to={accountPath(accountId)} className={cn(buttonVariants(), "mt-1 h-11 px-5 text-base")}>
        Configurar o cartão
      </Link>
    </div>
  );
}

function InvoiceSkeleton() {
  return (
    <div aria-busy="true" className="space-y-4">
      <span role="status" className="sr-only">
        Carregando a fatura…
      </span>
      <Skeleton className="h-13 w-full rounded-xl" />
      <Skeleton className="h-48 w-full rounded-xl" />
      <Skeleton className="h-32 w-full rounded-xl" />
    </div>
  );
}
