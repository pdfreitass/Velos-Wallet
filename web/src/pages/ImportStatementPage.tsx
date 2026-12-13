import { useState } from "react";
import { CircleCheck, Wallet } from "lucide-react";
import { Link } from "react-router";
import { cn } from "cn";

import { FormSkeleton } from "@/components/shared/FormPageShell";
import { LoadError } from "@/components/shared/LoadError";
import { buttonVariants } from "@/components/ui/button";
import { useAccounts } from "@/features/accounts/api";
import { useCategories } from "@/features/categories/api";
import { ImportReview } from "@/features/imports/ImportReview";
import { ImportUpload } from "@/features/imports/ImportUpload";
import type { ImportOutcome, ImportPreview } from "@/features/imports/types";
import { ROUTES } from "@/lib/auth/routes";

type Step =
  | { kind: "upload" }
  | { kind: "review"; accountId: string; preview: ImportPreview }
  | { kind: "done"; outcome: ImportOutcome };

/** /transacoes/importar (spec 015, fase 1): arquivo → revisão → importado. */
export function ImportStatementPage() {
  const accounts = useAccounts();
  const categories = useCategories();
  const [step, setStep] = useState<Step>({ kind: "upload" });

  return (
    <div className="mx-auto max-w-2xl lg:mx-0">
      <title>Importar extrato · Velos Wallet</title>
      <Link
        to={ROUTES.transactions}
        className="-ml-2 inline-flex min-h-11 items-center rounded-lg px-2 text-muted-foreground hover:text-foreground"
      >
        ← Transações
      </Link>
      <h1 className="mt-2 mb-6 text-3xl font-semibold tracking-tight">
        Importar extrato
      </h1>

      {/* Só "data" decide: um refetch que falha com a revisão aberta não pode apagar as marcações. */}
      {accounts.data === undefined || categories.data === undefined ? (
        accounts.isError || categories.isError ? (
          <LoadError
            title="Não foi possível carregar suas contas"
            message="Confira sua conexão e tente de novo em instantes."
            onRetry={() => {
              void accounts.refetch();
              void categories.refetch();
            }}
            isRetrying={accounts.isFetching || categories.isFetching}
          />
        ) : (
          <FormSkeleton label="Carregando…" />
        )
      ) : accounts.data.length === 0 ? (
        <NoAccounts />
      ) : step.kind === "upload" ? (
        <ImportUpload
          accounts={accounts.data}
          onPreview={(accountId, preview) =>
            setStep({ kind: "review", accountId, preview })
          }
        />
      ) : step.kind === "review" ? (
        <ImportReview
          accountId={step.accountId}
          preview={step.preview}
          categories={categories.data}
          onDone={(outcome) => setStep({ kind: "done", outcome })}
          onBack={() => setStep({ kind: "upload" })}
        />
      ) : (
        <Done
          outcome={step.outcome}
          onAgain={() => setStep({ kind: "upload" })}
        />
      )}
    </div>
  );
}

function Done({
  outcome,
  onAgain,
}: {
  outcome: ImportOutcome;
  onAgain: () => void;
}) {
  return (
    <div
      role="status"
      className="flex flex-col items-center gap-3 rounded-xl border border-border bg-card px-6 py-10 text-center"
    >
      <span className="flex size-12 items-center justify-center rounded-full bg-income/10 text-income">
        <CircleCheck className="size-6" aria-hidden="true" />
      </span>
      <h2 className="text-lg font-semibold">
        {outcome.imported}{" "}
        {outcome.imported === 1
          ? "movimento importado"
          : "movimentos importados"}
      </h2>
      {outcome.skipped > 0 ? (
        <p className="text-muted-foreground">
          {outcome.skipped} já{" "}
          {outcome.skipped === 1 ? "estava importado" : "estavam importados"} e
          não {outcome.skipped === 1 ? "entrou" : "entraram"} de novo.
        </p>
      ) : null}
      <div className="flex flex-wrap justify-center gap-2">
        <Link
          to={ROUTES.transactions}
          className={cn(buttonVariants(), "h-11 px-4 text-base")}
        >
          Ver transações
        </Link>
        <button
          type="button"
          onClick={onAgain}
          className={cn(
            buttonVariants({ variant: "outline" }),
            "h-11 px-4 text-base",
          )}
        >
          Importar outro arquivo
        </button>
      </div>
      {/* Spec 027: o extrato importado é onde o radar mais acha. */}
      {outcome.imported > 0 ? (
        <Link
          to={ROUTES.subscriptions}
          className="inline-flex min-h-11 items-center rounded-lg px-2 text-sm font-medium text-foreground underline underline-offset-3 outline-none hover:text-primary focus-visible:ring-3 focus-visible:ring-ring/50"
        >
          Ver assinaturas que se repetem
        </Link>
      ) : null}
    </div>
  );
}

function NoAccounts() {
  return (
    <div className="flex flex-col items-center gap-3 rounded-xl border border-dashed border-border bg-card px-6 py-10 text-center">
      <Wallet className="size-6 text-muted-foreground" aria-hidden="true" />
      <p>
        Para importar um extrato, cadastre antes a conta que recebe os
        movimentos.
      </p>
      <Link
        to={ROUTES.newAccount}
        className={cn(buttonVariants(), "h-11 px-4 text-base")}
      >
        Cadastrar conta
      </Link>
    </div>
  );
}
