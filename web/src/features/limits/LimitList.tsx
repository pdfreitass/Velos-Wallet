import { useState } from "react";

import { CategoryBadge } from "@/components/shared/CategoryBadge";
import { Button } from "@/components/ui/button";
import { formatCurrency } from "@/lib/utils/currency";

import { LimitBar } from "./LimitBar";
import { LimitDialog } from "./LimitDialog";
import { hasLimit, limitButtonId, type CategoryLimit } from "./types";

/** As categorias com limite (barra e "Mudar") e, depois, as sem limite ("Definir"). A ordem é a da API (RN4). */
export function LimitList({ items }: { items: CategoryLimit[] }) {
  // O diálogo continua montado ao fechar, senão o foco não volta ao botão. `opening` faz de cada
  // abertura um formulário novo.
  const [editing, setEditing] = useState<{ item: CategoryLimit; open: boolean; opening: number } | null>(null);
  const [savedMessage, setSavedMessage] = useState("");
  const edit = (item: CategoryLimit) => {
    setSavedMessage("");
    setEditing((last) => ({ item, open: true, opening: (last?.opening ?? 0) + 1 }));
  };
  const limited = items.filter(hasLimit);
  const free = items.filter((item) => !hasLimit(item));

  return (
    <div className="space-y-6">
      {limited.length > 0 ? (
        <LimitSection id="com-limite" title="Com limite">
          {limited.map((item) => (
            <li key={item.categoryId} className="space-y-3 p-4">
              <LimitHeader item={item} action="Mudar" onEdit={edit} />
              <LimitBar item={item} />
            </li>
          ))}
        </LimitSection>
      ) : null}

      {free.length > 0 ? (
        <LimitSection id="sem-limite" title="Sem limite">
          {free.map((item) => (
            <li key={item.categoryId} className="space-y-1 p-4">
              <LimitHeader item={item} action="Definir" onEdit={edit} />
              <p className="text-sm text-muted-foreground tabular-nums">{formatCurrency(item.spentCents)} neste mês</p>
            </li>
          ))}
        </LimitSection>
      ) : null}

      {editing ? (
        <LimitDialog
          key={editing.opening}
          item={editing.item}
          open={editing.open}
          onOpenChange={(open) => setEditing({ ...editing, open })}
          onSaved={setSavedMessage}
        />
      ) : null}
      <p role="status" className="sr-only">
        {savedMessage}
      </p>
    </div>
  );
}

function LimitSection({ id, title, children }: { id: string; title: string; children: React.ReactNode }) {
  return (
    <section aria-labelledby={id} className="space-y-2">
      <h2 id={id} className="px-1 text-xs font-semibold tracking-wider text-muted-foreground uppercase">
        {title}
      </h2>
      <ul className="divide-y divide-border rounded-2xl border border-border bg-card">{children}</ul>
    </section>
  );
}

type LimitHeaderProps = { item: CategoryLimit; action: string; onEdit: (item: CategoryLimit) => void };

function LimitHeader({ item, action, onEdit }: LimitHeaderProps) {
  return (
    <div className="flex items-center justify-between gap-3">
      <CategoryBadge name={item.name} color={item.color} icon={item.icon} className="font-medium" />
      <Button
        id={limitButtonId(item.categoryId)}
        type="button"
        variant="outline"
        className="h-11 shrink-0"
        onClick={() => onEdit(item)}
      >
        {action}
        <span className="sr-only"> limite de {item.name}</span>
      </Button>
    </div>
  );
}
