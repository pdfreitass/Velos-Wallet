import { LoaderCircle } from "lucide-react";

import { FormAlert } from "@/components/shared/FormAlert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogClose,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Skeleton } from "@/components/ui/skeleton";
import { toErrorAlert } from "@/lib/api/errors";
import { formatCurrency } from "@/lib/utils/currency";
import { formatDate } from "@/lib/utils/date";

import { useChangeFixedMonth, useFixedCandidates } from "./api";
import { actionTexts } from "./fixed-text";
import type { FixedDialogProps } from "./SettleDialog";
import { focusAfterChange, type FixedItemCandidate } from "./types";

/** "Já lancei" (RN6): os lançamentos do mesmo tipo, os mais parecidos primeiro. Um toque liga. */
export function LinkDialog({ item, leavesList, open, onOpenChange, onSaved }: FixedDialogProps) {
  const candidates = useFixedCandidates(item, open);
  const change = useChangeFixedMonth(item);
  const isExpense = item.type === "expense";

  const link = (transactionId: string) =>
    change.mutate(
      { kind: "link", transactionId },
      {
        onSuccess: () => {
          onSaved(`${item.name}: ${actionTexts(item.type).settled}.`);
          onOpenChange(false);
        },
      },
    );

  return (
    <Dialog open={open} onOpenChange={(next) => !change.isPending && onOpenChange(next)}>
      <DialogContent className="grid-cols-1" finalFocus={() => focusAfterChange(item, leavesList && change.isSuccess) ?? true}>
        <DialogHeader>
          <DialogTitle className="break-words">Qual é o lançamento de {item.name}?</DialogTitle>
          <DialogDescription>
            Toque {isExpense ? "na despesa" : "na receita"} que você já lançou. Nada é lançado de novo.
          </DialogDescription>
        </DialogHeader>

        {change.isError ? <FormAlert message={toErrorAlert(change.error).message} /> : null}

        {candidates.isPending ? (
          <div aria-busy="true" className="space-y-2">
            <span role="status" className="sr-only">
              Procurando os lançamentos…
            </span>
            <Skeleton className="h-16 rounded-xl" />
            <Skeleton className="h-16 rounded-xl" />
          </div>
        ) : candidates.isError ? (
          <div className="space-y-3">
            <FormAlert message={toErrorAlert(candidates.error).message} />
            <Button variant="outline" className="h-11 w-full" onClick={() => void candidates.refetch()}>
              Tentar de novo
            </Button>
          </div>
        ) : candidates.data.length === 0 ? (
          <p className="rounded-xl border border-dashed border-border p-4 text-sm text-muted-foreground">
            Nenhuma {isExpense ? "despesa" : "receita"} sem conta fixa neste período. Se ainda não lançou, use “
            {actionTexts(item.type).settle}”.
          </p>
        ) : (
          <ul className="divide-y divide-border rounded-xl border border-border">
            {candidates.data.map((candidate) => (
              <li key={candidate.transactionId}>
                <CandidateButton candidate={candidate} disabled={change.isPending} onChoose={link} />
              </li>
            ))}
          </ul>
        )}

        <DialogFooter>
          <DialogClose className="h-11 text-base" disabled={change.isPending}>
            {change.isPending ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : null}
            Cancelar
          </DialogClose>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

type CandidateButtonProps = { candidate: FixedItemCandidate; disabled: boolean; onChoose: (transactionId: string) => void };

function CandidateButton({ candidate, disabled, onChoose }: CandidateButtonProps) {
  return (
    <button
      type="button"
      disabled={disabled}
      onClick={() => onChoose(candidate.transactionId)}
      className="flex min-h-14 w-full items-center justify-between gap-3 rounded-xl px-3 py-2.5 text-left outline-none hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50 disabled:opacity-60"
    >
      <span className="min-w-0">
        <span className="block truncate font-medium">{candidate.description ?? candidate.categoryName ?? "Sem descrição"}</span>
        <span className="block truncate text-sm text-muted-foreground">
          {formatDate(candidate.date).slice(0, 5)} · {candidate.accountName}
        </span>
        {candidate.isLikely ? <span className="block text-sm font-medium">Bem parecido</span> : null}
      </span>
      <span className="shrink-0 font-semibold tabular-nums">{formatCurrency(candidate.amountCents)}</span>
    </button>
  );
}
