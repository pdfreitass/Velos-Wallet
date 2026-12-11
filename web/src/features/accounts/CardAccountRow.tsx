import { ChevronRight, ReceiptText, TriangleAlert } from "lucide-react";
import { Link } from "react-router";
import { cn } from "cn";

import { accountPath, invoicePath } from "@/lib/auth/routes";
import { formatCurrency } from "@/lib/utils/currency";

import { ACCOUNT_TYPE_INFO, type Account } from "./types";

/**
 * O cartão na lista de /contas (spec 016, RN9): "Usado" (a dívida, com as parcelas futuras) e, com
 * limite, "Disponível" — ou "Passou do limite", com ícone e texto (nunca só cor). O link de baixo
 * abre a fatura.
 */
export function CardAccountRow({ account }: { account: Account }) {
  const { Icon } = ACCOUNT_TYPE_INFO[account.type];
  const used = account.usedCents ?? Math.max(-account.balanceCents, 0);
  const available = account.availableCents;
  const overLimit = available != null && available < 0;

  return (
    <div>
      <Link
        to={accountPath(account.id)}
        className="flex min-h-16 items-center gap-3 px-4 py-3 text-card-foreground outline-none hover:bg-muted focus-visible:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50 focus-visible:ring-inset"
      >
        <span className="flex size-10 shrink-0 items-center justify-center rounded-xl bg-secondary text-secondary-foreground">
          <Icon className="size-5" aria-hidden="true" />
        </span>
        <span className="min-w-0 flex-1">
          <span className="block truncate font-medium">{account.name}</span>
          <span className="block text-sm text-muted-foreground">
            Usado <span className={cn("tabular-nums", used > 0 && "text-expense")}>{formatCurrency(-used)}</span>
          </span>
        </span>
        <span className="text-right text-sm">
          {available == null ? (
            <span className="text-muted-foreground">Sem limite informado</span>
          ) : overLimit ? (
            <span className="inline-flex items-center gap-1 font-semibold text-expense">
              <TriangleAlert className="size-4" aria-hidden="true" />
              Passou do limite em <span className="tabular-nums">{formatCurrency(-available)}</span>
            </span>
          ) : (
            <>
              <span className="block text-muted-foreground">Disponível</span>
              <span className="block font-semibold tabular-nums">{formatCurrency(available)}</span>
            </>
          )}
        </span>
        <ChevronRight className="size-5 shrink-0 text-muted-foreground" aria-hidden="true" />
      </Link>
      <Link
        to={invoicePath(account.id)}
        className="flex min-h-11 items-center gap-2 border-t border-border px-4 text-sm font-medium text-primary outline-none hover:bg-muted focus-visible:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50 focus-visible:ring-inset"
      >
        <ReceiptText className="size-4" aria-hidden="true" />
        Ver fatura<span className="sr-only"> de {account.name}</span>
        <ChevronRight className="ml-auto size-4 text-muted-foreground" aria-hidden="true" />
      </Link>
    </div>
  );
}
