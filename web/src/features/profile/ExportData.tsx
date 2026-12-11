import { useState } from "react";
import { Download, LoaderCircle } from "lucide-react";

import { FormAlert } from "@/components/shared/FormAlert";
import { Button } from "@/components/ui/button";
import { toErrorAlert } from "@/lib/api/errors";

import { downloadMyData, type ExportFormat } from "./api";

type State = { status: "idle" } | { status: "preparing"; format: ExportFormat } | { status: "done" } | { status: "error"; message: string };

/** Levar os dados (spec 014, RN5): JSON com tudo e CSV das movimentações para o Excel. */
export function ExportData() {
  const [state, setState] = useState<State>({ status: "idle" });
  const busy = state.status === "preparing";

  async function download(format: ExportFormat) {
    setState({ status: "preparing", format });
    try {
      await downloadMyData(format);
      setState({ status: "done" });
    } catch (error) {
      setState({ status: "error", message: toErrorAlert(error).message });
    }
  }

  return (
    <section aria-labelledby="exportar" className="space-y-4 rounded-xl border border-border bg-card p-5">
      <div className="space-y-1">
        <h2 id="exportar" className="text-lg font-semibold">
          Baixar meus dados
        </h2>
        <p className="text-sm text-muted-foreground">
          O arquivo completo (JSON) tem seu perfil, contas, categorias, movimentações, metas, aportes, preferências de
          notificação e as chaves de acesso (sem o código). O CSV tem só as movimentações e abre no Excel.
        </p>
      </div>

      <div className="flex flex-col gap-3 sm:flex-row" aria-busy={busy}>
        <ExportButton format="json" label="Baixar tudo (JSON)" state={state} onClick={download} />
        <ExportButton format="csv" label="Movimentações (CSV)" state={state} onClick={download} />
      </div>

      {state.status === "error" ? <FormAlert message={state.message} /> : null}
      <p role="status" className="text-sm text-muted-foreground">
        {state.status === "preparing" ? "Preparando o arquivo…" : state.status === "done" ? "Arquivo baixado." : ""}
      </p>
    </section>
  );
}

function ExportButton({
  format,
  label,
  state,
  onClick,
}: {
  format: ExportFormat;
  label: string;
  state: State;
  onClick: (format: ExportFormat) => Promise<void>;
}) {
  const preparing = state.status === "preparing" && state.format === format;
  return (
    <Button
      type="button"
      variant="outline"
      className="h-11 text-base"
      disabled={state.status === "preparing"}
      onClick={() => void onClick(format)}
    >
      {preparing ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : <Download aria-hidden="true" />}
      {label}
    </Button>
  );
}
