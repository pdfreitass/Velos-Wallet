import { Skeleton } from "@/components/ui/skeleton";
import { LoadError } from "@/components/shared/LoadError";
import { useReminderSettings } from "@/features/reminders/api";
import { ReminderDeviceCard } from "@/features/reminders/ReminderDeviceCard";
import { ReminderPreferencesForm } from "@/features/reminders/ReminderPreferencesForm";

/** /notificacoes (specs 018 e 020): o aparelho e os três avisos. Chega-se pelo link na tela de Contas. */
export function RemindersPage() {
  const settings = useReminderSettings();

  return (
    <div className="mx-auto max-w-2xl space-y-6 lg:mx-0">
      <title>Notificações · Velos Wallet</title>
      <div className="space-y-2">
        <h1 className="text-3xl font-semibold tracking-tight">Notificações</h1>
        <p className="text-muted-foreground">
          Até três avisos por dia: o mercado de manhã, os gastos do mês à tarde e o lembrete de anotar os gastos à noite.
        </p>
      </div>

      {settings.isPending ? (
        <div className="space-y-4" aria-busy="true" aria-label="Carregando notificações">
          <Skeleton className="h-40 w-full rounded-xl" />
          <Skeleton className="h-56 w-full rounded-xl" />
        </div>
      ) : settings.isError ? (
        <LoadError
          title="Não foi possível carregar as notificações"
          message="Confira a conexão e tente de novo."
          onRetry={() => void settings.refetch()}
          isRetrying={settings.isFetching}
        />
      ) : settings.data.publicKey === null ? (
        <p className="rounded-xl border border-border bg-card p-5 text-muted-foreground">
          Notificações indisponíveis neste servidor.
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
