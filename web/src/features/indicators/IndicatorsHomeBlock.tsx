import { CircleAlert } from "lucide-react";

import { Skeleton } from "@/components/ui/skeleton";

import { useIndicators } from "./api";
import { formatIndicator } from "./format";

/**
 * Bloco "Indicadores" do Início (spec 019): Selic, CDI, IPCA e dólar, do Banco Central. Só informa,
 * nunca recomenda. Um erro aqui fica numa linha deste bloco e não derruba o resto do painel.
 */
export function IndicatorsHomeBlock() {
  const indicators = useIndicators();

  return (
    <section aria-labelledby="indicadores-inicio" className="space-y-2">
      <h2 id="indicadores-inicio" className="px-1 text-xs font-semibold tracking-wider text-muted-foreground uppercase">
        Indicadores
      </h2>

      {indicators.isPending ? (
        <div aria-busy="true" className="grid grid-cols-2 gap-2">
          <span role="status" className="sr-only">
            Carregando os indicadores…
          </span>
          {[0, 1, 2, 3].map((i) => (
            <div key={i} className="space-y-2 rounded-xl border border-border bg-card p-3.5">
              <Skeleton className="h-3 w-1/2" />
              <Skeleton className="h-5 w-3/4" />
              <Skeleton className="h-3 w-2/5" />
            </div>
          ))}
        </div>
      ) : indicators.isError || indicators.data.items.length === 0 ? (
        <p role="alert" className="flex items-center gap-2 rounded-xl border border-border bg-card px-4 py-3 text-sm">
          <CircleAlert className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
          Os indicadores não estão disponíveis agora.
        </p>
      ) : (
        <>
          <dl className="grid grid-cols-2 gap-2">
            {indicators.data.items.map((indicator) => {
              const shown = formatIndicator(indicator);
              return (
                <div key={indicator.kind} className="rounded-xl border border-border bg-card p-3.5">
                  <dt className="text-sm text-muted-foreground">{shown.label}</dt>
                  <dd className="mt-0.5 text-lg font-semibold tabular-nums">{shown.value}</dd>
                  <dd className="text-xs text-muted-foreground">{shown.detail}</dd>
                </div>
              );
            })}
          </dl>
          <p className="px-1 text-xs text-muted-foreground">Fonte: Banco Central do Brasil.</p>
        </>
      )}
    </section>
  );
}
