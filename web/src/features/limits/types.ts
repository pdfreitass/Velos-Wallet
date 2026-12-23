/** RN3 da spec 029. Mesmos valores do enum da API (camelCase). */
export type LimitStatus = "within" | "near" | "over";

export type LimitProgress = {
  limitCents: number;
  /** Quanto falta para o limite; 0 depois de passar. */
  remainingCents: number;
  /** Quanto passou; 0 antes disso. */
  excessCents: number;
  status: LimitStatus;
};

export type CategoryLimit = {
  categoryId: string;
  name: string;
  color: string;
  icon: string;
  spentCents: number;
  limit: LimitProgress | null;
  /** RN5: média dos últimos 3 meses completos; null sem histórico. */
  suggestionCents: number | null;
};

/** A API já manda na ordem da RN4: com limite primeiro, da mais usada para a menos. */
export type MonthLimits = { month: string; items: CategoryLimit[] };

export type LimitedCategory = CategoryLimit & { limit: LimitProgress };

export const hasLimit = (item: CategoryLimit): item is LimitedCategory => item.limit !== null;

/** RN4: quantas o Início mostra. */
export const HOME_LIMITS_COUNT = 3;

/** O botão que abre o diálogo. Ao salvar, a linha muda de seção e o botão é outro: o foco vai pelo id. */
export const limitButtonId = (categoryId: string) => `limite-${categoryId}`;
