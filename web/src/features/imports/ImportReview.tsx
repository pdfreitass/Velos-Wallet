import { useMemo, useState } from "react";
import { ArrowDownLeft, ArrowUpRight } from "lucide-react";

import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import type { Category } from "@/features/categories/types";
import { formatCurrency, formatSignedCurrency } from "@/lib/utils/currency";
import { formatDate } from "@/lib/utils/date";

import { useConfirmImport } from "./api";
import { ImportCategorySelect } from "./ImportCategorySelect";
import { importErrorMessage } from "./import-error";
import { canSelect, summarize, toConfirmLines, toReviewLines } from "./review";
import type {
  ImportLineStatus,
  ImportOutcome,
  ImportPreview,
  ReviewLine,
} from "./types";

type ImportReviewProps = {
  accountId: string;
  preview: ImportPreview;
  categories: Category[];
  onDone: (outcome: ImportOutcome) => void;
  onBack: () => void;
};

const STATUS_TEXT: Record<ImportLineStatus, string | null> = {
  new: null,
  alreadyImported: "Já importada",
  looksDuplicate: "Parece já lançada",
  invalid: null,
};

/** Passo 2 da spec 015: cada movimento com caixa e categoria; nada é gravado até confirmar. */
export function ImportReview({
  accountId,
  preview,
  categories,
  onDone,
  onBack,
}: ImportReviewProps) {
  const [lines, setLines] = useState<ReviewLine[]>(() =>
    toReviewLines(preview.lines),
  );
  const [error, setError] = useState<string | null>(null);
  const confirm = useConfirmImport();
  const summary = useMemo(() => summarize(lines), [lines]);

  function update(importId: string, change: Partial<ReviewLine>) {
    setLines((current) =>
      current.map((line) =>
        line.importId === importId ? { ...line, ...change } : line,
      ),
    );
  }

  async function submit() {
    setError(null);
    try {
      onDone(
        await confirm.mutateAsync({ accountId, lines: toConfirmLines(lines) }),
      );
    } catch (caught) {
      setError(importErrorMessage(caught));
    }
  }

  const blocked = summary.selected === 0 || summary.missingCategory > 0;

  return (
    <div className="space-y-4">
      <div className="sticky top-0 z-10 -mx-1 space-y-3 rounded-xl border border-border bg-card p-4 shadow-sm">
        <p className="text-sm text-muted-foreground" aria-live="polite">
          {summary.selected} de {lines.length} marcados ·{" "}
          <span className="text-expense">
            {formatSignedCurrency(summary.expenseCents, "out")}
          </span>{" "}
          em despesas ·{" "}
          <span className="text-income">
            {formatSignedCurrency(summary.incomeCents, "in")}
          </span>{" "}
          em receitas
        </p>
        {summary.missingCategory > 0 ? (
          <p className="text-sm text-destructive">
            Escolha a categoria de {summary.missingCategory}{" "}
            {summary.missingCategory === 1 ? "movimento" : "movimentos"} marcado
            {summary.missingCategory === 1 ? "" : "s"}.
          </p>
        ) : null}
        {error ? (
          <p role="alert" className="text-sm text-destructive">
            {error}
          </p>
        ) : null}
        <div className="flex flex-wrap gap-2">
          <Button
            className="h-11 text-base"
            disabled={blocked || confirm.isPending}
            onClick={() => void submit()}
          >
            {confirm.isPending
              ? "Importando…"
              : `Importar ${summary.selected} ${summary.selected === 1 ? "movimento" : "movimentos"}`}
          </Button>
          <Button
            variant="outline"
            className="h-11 text-base"
            onClick={onBack}
            disabled={confirm.isPending}
          >
            Trocar arquivo
          </Button>
        </div>
      </div>

      <ul className="space-y-3">
        {lines.map((line) => (
          <ReviewRow
            key={line.importId}
            line={line}
            categories={categories}
            onChange={(change) => update(line.importId, change)}
          />
        ))}
      </ul>
    </div>
  );
}

function ReviewRow({
  line,
  categories,
  onChange,
}: {
  line: ReviewLine;
  categories: Category[];
  onChange: (change: Partial<ReviewLine>) => void;
}) {
  const selectable = canSelect(line);
  const isIncome = line.type === "income";
  const Icon = isIncome ? ArrowDownLeft : ArrowUpRight;
  const note =
    line.status === "invalid" ? line.problem : STATUS_TEXT[line.status];
  const labelId = `import-${line.importId}-label`;

  return (
    <li
      className={`rounded-xl border border-border bg-card p-4 ${selectable ? "" : "opacity-60"}`}
    >
      <div className="flex items-start gap-3">
        <Checkbox
          checked={line.selected}
          disabled={!selectable}
          onCheckedChange={(checked) =>
            onChange({ selected: checked === true })
          }
          aria-labelledby={labelId}
          className="mt-1"
        />
        <div className="min-w-0 flex-1 space-y-3">
          <div className="flex items-start justify-between gap-3">
            <div id={labelId} className="min-w-0">
              <p className="truncate font-medium">
                {line.description ?? "Sem descrição"}
              </p>
              <p className="text-sm text-muted-foreground">
                {formatDate(line.date)} · {isIncome ? "Receita" : "Despesa"}
                {note ? (
                  <span className="font-medium text-foreground"> · {note}</span>
                ) : null}
              </p>
            </div>
            <p
              className={`flex shrink-0 items-center gap-1 font-semibold tabular-nums ${isIncome ? "text-income" : "text-expense"}`}
            >
              <Icon className="size-4" aria-hidden="true" />
              <span className="sr-only">
                {isIncome ? "Entrada de" : "Saída de"}{" "}
              </span>
              {isIncome ? "+" : "-"}
              {formatCurrency(line.amountCents)}
            </p>
          </div>
          {selectable ? (
            <ImportCategorySelect
              type={line.type}
              categories={categories}
              value={line.categoryId}
              onChange={(categoryId) => onChange({ categoryId })}
              invalid={line.selected && !line.categoryId}
            />
          ) : null}
        </div>
      </div>
    </li>
  );
}
