import { describe, expect, it } from "vitest";

import { DEFAULT_REMINDER_TIME, REMINDER_TIMES, reminderSettingsSchema } from "./reminders";

describe("horários do lembrete (RN3)", () => {
  it("vão de 08:00 a 21:30 de meia em meia hora, com o padrão incluído", () => {
    expect(REMINDER_TIMES).toHaveLength(28);
    expect(REMINDER_TIMES[0]).toBe("08:00");
    expect(REMINDER_TIMES[1]).toBe("08:30");
    expect(REMINDER_TIMES.at(-1)).toBe("21:30");
    expect(REMINDER_TIMES).toContain(DEFAULT_REMINDER_TIME);
  });

  it("recusa horários fora da lista com a mesma mensagem da API", () => {
    for (const time of ["22:00", "07:30", "21:15", "9:00", ""]) {
      const result = reminderSettingsSchema.safeParse({ enabled: true, time, monthEnabled: true, marketEnabled: true, spendingEnabled: true, goalEnabled: true, weekSummaryEnabled: true, monthSummaryEnabled: true, limitEnabled: true });
      expect(result.success).toBe(false);
      expect(result.error?.issues[0]?.message).toBe("Escolha um horário entre 08:00 e 21:30");
    }
  });

  it("aceita um horário válido", () => {
    expect(
      reminderSettingsSchema.safeParse({ enabled: false, time: "19:30", monthEnabled: false, marketEnabled: true, spendingEnabled: false, goalEnabled: false, weekSummaryEnabled: false, monthSummaryEnabled: true, limitEnabled: false })
        .success,
    ).toBe(true);
  });

  it("manda sempre o alerta de gasto (spec 024), para a API não ficar com o valor antigo", () => {
    expect(
      reminderSettingsSchema.safeParse({ enabled: true, time: "21:00", monthEnabled: true, marketEnabled: true, goalEnabled: true, weekSummaryEnabled: true, monthSummaryEnabled: true, limitEnabled: true }).success,
    ).toBe(false);
  });

  it("manda sempre os avisos de meta (spec 024, parte b)", () => {
    expect(
      reminderSettingsSchema.safeParse({ enabled: true, time: "21:00", monthEnabled: true, marketEnabled: true, spendingEnabled: true, weekSummaryEnabled: true, monthSummaryEnabled: true, limitEnabled: true })
        .success,
    ).toBe(false);
  });

  it("manda sempre os dois resumos (spec 024, parte c)", () => {
    const all = { enabled: true, time: "21:00", monthEnabled: true, marketEnabled: true, spendingEnabled: true, goalEnabled: true, limitEnabled: true };
    expect(reminderSettingsSchema.safeParse({ ...all, monthSummaryEnabled: true }).success).toBe(false);
    expect(reminderSettingsSchema.safeParse({ ...all, weekSummaryEnabled: true }).success).toBe(false);
  });

  it("manda sempre os avisos de limite (spec 029, parte b)", () => {
    const others = { enabled: true, time: "21:00", monthEnabled: true, marketEnabled: true, spendingEnabled: true, goalEnabled: true, weekSummaryEnabled: true, monthSummaryEnabled: true };
    expect(reminderSettingsSchema.safeParse(others).success).toBe(false);
    expect(reminderSettingsSchema.safeParse({ ...others, limitEnabled: false }).success).toBe(true);
  });
});
