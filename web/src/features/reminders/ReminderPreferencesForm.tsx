import { useState, type FormEvent } from "react";

import { FormAlert } from "@/components/shared/FormAlert";
import { Button } from "@/components/ui/button";
import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { ApiError } from "@/lib/api/client";
import { REMINDER_TIMES, reminderSettingsSchema } from "@/lib/validations/reminders";

import { useSaveReminderSettings, type ReminderSettings } from "./api";
import { NoticeSwitch } from "./NoticeSwitch";

function devicesText(devices: number): string {
  if (devices === 0) return "Nenhum aparelho recebe as notificações ainda.";
  if (devices === 1) return "1 aparelho recebe as notificações.";
  return `${devices} aparelhos recebem as notificações.`;
}

/**
 * Os avisos (spec 020; o alerta de gasto, os avisos de meta e os resumos da spec 024), cada um com o seu interruptor,
 * e a hora do "lançar o dia" (spec 018, RN3). Vale para todos os aparelhos da pessoa. O estado local nasce
 * da primeira leitura e não é recriado quando a lista é recarregada depois de salvar (senão a confirmação
 * "Preferências salvas" sumiria).
 */
export function ReminderPreferencesForm({ settings }: { settings: ReminderSettings }) {
  const [weekSummaryEnabled, setWeekSummaryEnabled] = useState(settings.weekSummaryEnabled);
  const [monthSummaryEnabled, setMonthSummaryEnabled] = useState(settings.monthSummaryEnabled);
  const [marketEnabled, setMarketEnabled] = useState(settings.marketEnabled);
  const [goalEnabled, setGoalEnabled] = useState(settings.goalEnabled);
  const [spendingEnabled, setSpendingEnabled] = useState(settings.spendingEnabled);
  const [monthEnabled, setMonthEnabled] = useState(settings.monthEnabled);
  const [enabled, setEnabled] = useState(settings.enabled);
  const [time, setTime] = useState(settings.time);
  const [fieldError, setFieldError] = useState<string | null>(null);
  const save = useSaveReminderSettings();

  function submit(event: FormEvent) {
    event.preventDefault();
    const parsed = reminderSettingsSchema.safeParse({
      enabled,
      time,
      monthEnabled,
      marketEnabled,
      spendingEnabled,
      goalEnabled,
      weekSummaryEnabled,
      monthSummaryEnabled,
    });
    if (!parsed.success) {
      setFieldError(parsed.error.issues[0]?.message ?? null);
      return;
    }
    setFieldError(null);
    save.mutate(parsed.data);
  }

  const saveError =
    save.error instanceof ApiError
      ? (save.error.fieldErrors.time?.[0] ?? save.error.message)
      : save.error
        ? "Não foi possível salvar. Tente de novo."
        : null;

  return (
    <form onSubmit={submit} aria-labelledby="avisos" className="space-y-5 rounded-xl border border-border bg-card p-5" noValidate>
      <div className="space-y-1">
        <h2 id="avisos" className="text-lg font-semibold">
          Avisos
        </h2>
        <p className="text-sm text-muted-foreground">
          Horário de Brasília. Nada é enviado depois das 22:00, e seus valores nunca aparecem na tela de bloqueio.
        </p>
        <p className="text-sm text-muted-foreground">{devicesText(settings.devices)}</p>
      </div>

      <NoticeSwitch
        id="aviso-resumo-semana"
        label="Resumo da semana"
        description="Às segundas, entre 8:00 e 10:00, quando a semana passada teve lançamentos."
        checked={weekSummaryEnabled}
        onChange={setWeekSummaryEnabled}
      />
      <NoticeSwitch
        id="aviso-resumo-mes"
        label="Resumo do mês"
        description="No dia 1, entre 8:00 e 10:00, sobre o mês que fechou."
        checked={monthSummaryEnabled}
        onChange={setMonthSummaryEnabled}
      />
      <NoticeSwitch
        id="aviso-mercado"
        label="Mercado"
        description="Às 10:00, em dias úteis: dólar, Selic e inflação."
        checked={marketEnabled}
        onChange={setMarketEnabled}
      />
      <NoticeSwitch
        id="aviso-meta"
        label="Avisos de metas"
        description="Entre 12:00 e 14:00, no máximo uma vez por semana: quando uma meta estiver quase lá, com o prazo chegando ou parada."
        checked={goalEnabled}
        onChange={setGoalEnabled}
      />
      <NoticeSwitch
        id="aviso-gasto"
        label="Alerta de gastos"
        description="Entre 15:00 e 18:00, uma vez por mês: quando o mês passar da sua média mensal. Nesse dia, ele substitui o aviso das 15:00."
        checked={spendingEnabled}
        onChange={setSpendingEnabled}
      />
      <NoticeSwitch
        id="aviso-mes"
        label="Gastos do mês"
        description="Às 15:00: um convite para ver como está o mês."
        checked={monthEnabled}
        onChange={setMonthEnabled}
      />
      <NoticeSwitch
        id="aviso-dia"
        label="Anotar os gastos do dia"
        description="Na hora escolhida: já anotou os gastos de hoje?"
        checked={enabled}
        onChange={setEnabled}
      />

      <div className="space-y-2">
        <Label htmlFor="lembrete-hora">Hora do aviso para anotar os gastos</Label>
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
