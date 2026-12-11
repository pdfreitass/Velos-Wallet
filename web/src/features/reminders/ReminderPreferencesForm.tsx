import { useState, type FormEvent } from "react";

import { FormAlert } from "@/components/shared/FormAlert";
import { Button } from "@/components/ui/button";
import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { ApiError } from "@/lib/api/client";
import { REMINDER_TIMES, reminderSettingsSchema } from "@/lib/validations/reminders";

import { useSaveReminderSettings, type ReminderSettings } from "./api";

/**
 * Lembrete diário ligado e a hora (RN3). Vale para todos os aparelhos da pessoa. O estado local nasce
 * da primeira leitura e não é recriado quando a lista é recarregada depois de salvar (senão a
 * confirmação "Preferências salvas" sumiria na hora).
 */
export function ReminderPreferencesForm({ settings }: { settings: ReminderSettings }) {
  const [enabled, setEnabled] = useState(settings.enabled);
  const [time, setTime] = useState(settings.time);
  const [fieldError, setFieldError] = useState<string | null>(null);
  const save = useSaveReminderSettings();

  function submit(event: FormEvent) {
    event.preventDefault();
    const parsed = reminderSettingsSchema.safeParse({ enabled, time });
    if (!parsed.success) {
      setFieldError(parsed.error.issues[0]?.message ?? null);
      return;
    }
    setFieldError(null);
    save.mutate(parsed.data);
  }

  const saveError =
    save.error instanceof ApiError ? (save.error.fieldErrors.time?.[0] ?? save.error.message) : save.error ? "Não foi possível salvar. Tente de novo." : null;

  return (
    <form onSubmit={submit} aria-labelledby="preferencias" className="space-y-5 rounded-xl border border-border bg-card p-5" noValidate>
      <div className="space-y-1">
        <h2 id="preferencias" className="text-lg font-semibold">Lembrete diário</h2>
        <p className="text-sm text-muted-foreground">
          Todos os dias, na hora escolhida (horário de Brasília). Nunca mostra valores, e nada é enviado depois das 22:00.
        </p>
        <p className="text-sm text-muted-foreground">
          {settings.devices === 0
            ? "Nenhum aparelho recebe os lembretes ainda."
            : settings.devices === 1
              ? "1 aparelho recebe os lembretes."
              : `${settings.devices} aparelhos recebem os lembretes.`}
        </p>
      </div>

      <div className="flex items-center justify-between gap-4">
        <span id="lembrete-ligado" className="font-medium">
          Lembrar todos os dias
        </span>
        <button
          type="button"
          role="switch"
          aria-checked={enabled}
          aria-labelledby="lembrete-ligado"
          onClick={() => setEnabled((value) => !value)}
          className="inline-flex min-h-11 items-center gap-2 rounded-full px-1 outline-none focus-visible:ring-3 focus-visible:ring-ring/50"
        >
          <span
            aria-hidden="true"
            className={`relative h-7 w-12 rounded-full transition-colors ${enabled ? "bg-primary" : "bg-muted-foreground/30"}`}
          >
            <span
              className={`absolute top-0.5 size-6 rounded-full bg-background shadow transition-transform motion-reduce:transition-none ${enabled ? "translate-x-5.5" : "translate-x-0.5"}`}
            />
          </span>
          <span className="w-16 text-left text-sm text-muted-foreground">{enabled ? "Ligado" : "Desligado"}</span>
        </button>
      </div>

      <div className="space-y-2">
        <Label htmlFor="lembrete-hora">Horário</Label>
        <Select value={time} onValueChange={(next) => typeof next === "string" && setTime(next)} disabled={!enabled}>
          <SelectTrigger id="lembrete-hora" aria-invalid={fieldError ? true : undefined} className="h-11 w-full sm:w-48">
            <SelectValue>{(selected: string | null) => selected ?? time}</SelectValue>
          </SelectTrigger>
          <SelectContent>
            {REMINDER_TIMES.map((option) => (
              <SelectItem key={option} value={option}>
                {option}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        {fieldError ? <p className="text-sm text-destructive">{fieldError}</p> : null}
      </div>

      {saveError ? <FormAlert message={saveError} /> : null}
      {save.isSuccess && !save.isPending ? (
        <p role="status" className="text-sm text-muted-foreground">
          Preferências salvas.
        </p>
      ) : null}

      <Button type="submit" className="h-11 px-5 text-base" disabled={save.isPending}>
        {save.isPending ? "Salvando…" : "Salvar"}
      </Button>
    </form>
  );
}
