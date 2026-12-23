import { formatCurrency } from "@/lib/utils/currency";

import type { LimitProgress } from "./types";

/** RN3: a situação em texto, sempre visível (nunca só a cor). */
export function limitStatusText(limit: LimitProgress): string {
  if (limit.status === "over") return `Passou ${formatCurrency(limit.excessCents)} do limite`;
  const remaining = formatCurrency(limit.remainingCents);
  return limit.status === "near" ? `Perto do limite · restam ${remaining}` : `Restam ${remaining}`;
}

/**
 * Só a largura da barra. Os extremos vêm do estado, não do arredondamento: cheia só quando o limite foi
 * usado por inteiro, e vazia só sem gasto nenhum.
 */
export function limitBarPercent(spentCents: number, limitCents: number): number {
  if (spentCents <= 0 || limitCents <= 0) return 0;
  if (spentCents >= limitCents) return 100;
  return Math.min(99, Math.max(1, Math.round((spentCents / limitCents) * 100)));
}
