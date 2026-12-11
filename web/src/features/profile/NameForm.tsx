import { useState, type FormEvent } from "react";

import { FormAlert } from "@/components/shared/FormAlert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { ApiError } from "@/lib/api/client";
import { toErrorAlert } from "@/lib/api/errors";
import { profileNameSchema } from "@/lib/validations/profile";

import { useUpdateName } from "./api";

/** Nome editável e email só leitura (spec 014, CA3). */
export function NameForm({ name, email }: { name: string; email: string | null }) {
  const [value, setValue] = useState(name);
  const [fieldError, setFieldError] = useState<string | null>(null);
  const update = useUpdateName();

  function submit(event: FormEvent) {
    event.preventDefault();
    const parsed = profileNameSchema.safeParse({ name: value });
    if (!parsed.success) {
      setFieldError(parsed.error.issues[0]?.message ?? null);
      return;
    }
    setFieldError(null);
    update.mutate(parsed.data.name, { onSuccess: () => setValue(parsed.data.name) });
  }

  const serverField = update.error instanceof ApiError ? update.error.fieldErrors.name?.[0] : undefined;
  const error = fieldError ?? serverField ?? null;
  const alert = update.isError && !serverField ? toErrorAlert(update.error).message : null;

  return (
    <form onSubmit={submit} aria-labelledby="dados-conta" className="space-y-5 rounded-xl border border-border bg-card p-5" noValidate>
      <h2 id="dados-conta" className="text-lg font-semibold">
        Seus dados
      </h2>

      <div className="space-y-2">
        <Label htmlFor="perfil-nome">Nome</Label>
        <Input
          id="perfil-nome"
          value={value}
          onChange={(event) => {
            setValue(event.target.value);
            if (update.isSuccess) update.reset();
          }}
          autoComplete="name"
          maxLength={160}
          aria-invalid={error ? true : undefined}
          aria-describedby={error ? "perfil-nome-erro" : undefined}
          className="h-11 text-base"
        />
        {error ? (
          <p id="perfil-nome-erro" role="alert" className="text-sm text-destructive">
            {error}
          </p>
        ) : null}
      </div>

      <div className="space-y-1">
        <p className="text-sm font-medium">Email</p>
        <p className="text-base break-all text-muted-foreground">{email ?? "Sem email"}</p>
      </div>

      {alert ? <FormAlert message={alert} /> : null}
      {/* Sempre montada: leitor de tela anuncia o texto que muda, não a região que nasce com ele. */}
      <p role="status" className="text-sm text-muted-foreground empty:hidden">
        {update.isSuccess ? "Nome salvo." : ""}
      </p>

      <Button type="submit" className="h-11 px-5 text-base" disabled={update.isPending}>
        {update.isPending ? "Salvando…" : "Salvar nome"}
      </Button>
    </form>
  );
}
