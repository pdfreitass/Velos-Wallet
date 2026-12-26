import type { ReminderSettingsValues } from "@/lib/validations/reminders";

type Notice = {
  field: Exclude<keyof ReminderSettingsValues, "time">;
  id: string;
  label: string;
  description: string;
};

/** Os interruptores da tela Notificações, pela hora do dia em que cada aviso sai (specs 018, 020, 024 e 029). */
export const NOTICES: readonly Notice[] = [
  {
    field: "weekSummaryEnabled",
    id: "aviso-resumo-semana",
    label: "Resumo da semana",
    description: "Às segundas, entre 8:00 e 10:00, quando a semana passada teve lançamentos.",
  },
  {
    field: "monthSummaryEnabled",
    id: "aviso-resumo-mes",
    label: "Resumo do mês",
    description: "No dia 1, entre 8:00 e 10:00, sobre o mês que fechou.",
  },
  {
    field: "marketEnabled",
    id: "aviso-mercado",
    label: "Mercado",
    description: "Às 10:00, em dias úteis: dólar, Selic e inflação.",
  },
  {
    field: "goalEnabled",
    id: "aviso-meta",
    label: "Avisos de metas",
    description:
      "Entre 12:00 e 14:00, no máximo uma vez por semana: quando uma meta estiver quase lá, com o prazo chegando ou parada.",
  },
  {
    field: "spendingEnabled",
    id: "aviso-gasto",
    label: "Alerta de gastos",
    description:
      "Entre 15:00 e 18:00, uma vez por mês: quando o mês passar da sua média mensal. Nesse dia, ele substitui o aviso das 15:00.",
  },
  {
    field: "monthEnabled",
    id: "aviso-mes",
    label: "Gastos do mês",
    description: "Às 15:00: um convite para ver como está o mês.",
  },
  {
    field: "limitEnabled",
    id: "aviso-limite",
    label: "Limites de gasto",
    description:
      "Entre 18:00 e 20:00, no máximo uma vez por dia: quando uma categoria chegar perto do limite do mês ou passar dele.",
  },
  {
    field: "enabled",
    id: "aviso-dia",
    label: "Anotar os gastos do dia",
    description: "Na hora escolhida: já anotou os gastos de hoje?",
  },
];
