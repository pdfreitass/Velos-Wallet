import { useId, useState } from "react";
import { FileUp } from "lucide-react";

import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import type { Account } from "@/features/accounts/types";
import { AccountSelect } from "@/features/transactions/AccountSelect";

import { usePreviewImport } from "./api";
import { importErrorMessage } from "./import-error";
import { fileToBase64 } from "./review";
import { MAX_FILE_BYTES, type ImportPreview } from "./types";

type ImportUploadProps = {
  accounts: Account[];
  onPreview: (accountId: string, preview: ImportPreview) => void;
};

/** Passo 1 da spec 015: conta de destino e arquivo. O arquivo vai à API e não é guardado (RN8). */
export function ImportUpload({ accounts, onPreview }: ImportUploadProps) {
  const fileId = useId();
  const invertId = useId();
  const [accountId, setAccountId] = useState(
    accounts.length === 1 ? accounts[0].id : "",
  );
  const [file, setFile] = useState<File | null>(null);
  const [positiveIsExpense, setPositiveIsExpense] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const preview = usePreviewImport();

  async function submit(event: React.FormEvent) {
    event.preventDefault();
    setError(null);
    if (!accountId)
      return setError("Escolha a conta que recebe os movimentos.");
    if (!file) return setError("Escolha o arquivo do extrato.");
    if (file.size > MAX_FILE_BYTES)
      return setError("O arquivo passa de 1 MB. Exporte um período menor.");

    try {
      const contentBase64 = await fileToBase64(file);
      const result = await preview.mutateAsync({
        accountId,
        contentBase64,
        positiveIsExpense,
      });
      onPreview(accountId, result);
    } catch (caught) {
      setError(importErrorMessage(caught));
    }
  }

  return (
    <form
      onSubmit={(event) => void submit(event)}
      className="space-y-6"
      noValidate
    >
      <p className="text-muted-foreground">
        No app ou no site do seu banco, exporte o extrato em{" "}
        <strong>OFX</strong> (às vezes chamado de “Money”) ou em{" "}
        <strong>CSV</strong>. Você revisa tudo antes de gravar, e o arquivo não
        fica guardado.
      </p>

      <AccountSelect
        id="import-account"
        label="Conta"
        accounts={accounts}
        value={accountId}
        onChange={setAccountId}
      />

      <div className="space-y-2">
        <Label htmlFor={fileId}>Arquivo do extrato</Label>
        <Input
          id={fileId}
          type="file"
          accept=".ofx,.csv,.txt,application/x-ofx,text/csv"
          onChange={(event) => setFile(event.target.files?.[0] ?? null)}
          className="h-11"
        />
      </div>

      <div className="flex items-start gap-3">
        <Checkbox
          id={invertId}
          checked={positiveIsExpense}
          onCheckedChange={(checked) => setPositiveIsExpense(checked === true)}
          className="mt-0.5"
        />
        <Label htmlFor={invertId} className="block font-normal leading-snug">
          Valores positivos são gastos
          <span className="block text-sm text-muted-foreground">
            Só para CSV de fatura de cartão que traz as compras com valor
            positivo.
          </span>
        </Label>
      </div>

      {error ? (
        <p role="alert" className="text-sm text-destructive">
          {error}
        </p>
      ) : null}

      <Button
        type="submit"
        className="h-11 w-full text-base sm:w-auto"
        disabled={preview.isPending}
      >
        <FileUp aria-hidden="true" />
        {preview.isPending ? "Lendo o arquivo…" : "Ler o extrato"}
      </Button>
    </form>
  );
}
