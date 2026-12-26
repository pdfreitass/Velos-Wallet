import { z } from "zod";

/** RN3 da spec 018: de 08:00 a 21:30, de 30 em 30 minutos (o mesmo do ReminderRules da API). */
export const REMINDER_TIMES: readonly string[] = Array.from({ length: 28 }, (_, index) => {
  const minutes = 8 * 60 + index * 30;
  return `${String(Math.floor(minutes / 60)).padStart(2, "0")}:${String(minutes % 60).padStart(2, "0")}`;
});

export const DEFAULT_REMINDER_TIME = "21:00";

/** As MESMAS mensagens da API (ReminderSettingsInputValidator). */
export const reminderSettingsSchema = z.object({
  /** "Anotar os gastos do dia" (spec 018) e a hora dele. */
  enabled: z.boolean(),
  /** Spec 020: os avisos das 15h e das 10h. */
  monthEnabled: z.boolean(),
  marketEnabled: z.boolean(),
  /** Spec 024: o alerta de gasto acima da média. */
  spendingEnabled: z.boolean(),
  /** Spec 024: os avisos de meta, ao meio-dia. */
  goalEnabled: z.boolean(),
  /** Spec 024: os resumos da semana e do mês, às 8h. */
  weekSummaryEnabled: z.boolean(),
  monthSummaryEnabled: z.boolean(),
  /** Spec 029: os avisos de limite por categoria, das 18h às 20h. */
  limitEnabled: z.boolean(),
  time: z.string().refine((value) => REMINDER_TIMES.includes(value), "Escolha um horário entre 08:00 e 21:30"),
});

export type ReminderSettingsValues = z.infer<typeof reminderSettingsSchema>;
