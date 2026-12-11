import { Skeleton } from "@/components/ui/skeleton";
import { LoadError } from "@/components/shared/LoadError";
import { useReminderSettings } from "@/features/reminders/api";
import { ReminderDeviceCard } from "@/features/reminders/ReminderDeviceCard";
import { ReminderPreferencesForm } from "@/features/reminders/ReminderPreferencesForm";

/** /lembretes (spec 018). */
export function RemindersPage() {
  const settings = useReminderSettings();

  return (
    <div className="mx-auto max-w-2xl space-y-6 lg:mx-0">
      <title>Lembretes · Velos Wallet</title>
      <div className="space-y-2">
        <h1 className="text-3xl font-semibold tracking-tight">Lembretes</h1>
        <p className="text-muted-foreground">
          Um aviso no fim do dia para não esquecer de anotar os gastos. Tocar nele abre a tela de lançar.
        </p>
      </div>

      {settings.isPending ? (
        <div className="space-y-4" aria-busy="true" aria-label="Carregando lembretes">
          <Skeleton className="h-40 w-full rounded-xl" />
          <Skeleton className="h-56 w-full rounded-xl" />
        </div>
      ) : settings.isError ? (
        <LoadError
          title="Não foi possível carregar os lembretes"
          message="Confira a conexão e tente de novo."
          onRetry={() => void settings.refetch()}
          isRetrying={settings.isFetching}
        />
      ) : settings.data.publicKey === null ? (
        <p className="rounded-xl border border-border bg-card p-5 text-muted-foreground">
          Lembretes indisponíveis neste servidor.
        </p>
      ) : (
        <>
          <ReminderDeviceCard publicKey={settings.data.publicKey} />
          <ReminderPreferencesForm settings={settings.data} />
        </>
      )}
    </div>
  );
}
