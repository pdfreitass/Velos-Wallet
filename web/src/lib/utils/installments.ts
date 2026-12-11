/**
 * A mesma divisão do Installments.Split da API (spec 016, RN6): centavos inteiros, a sobra vai
 * para a 1ª parcela. Só para a prévia; quem grava é a API.
 */
export function splitInstallments(totalCents: number, count: number): number[] {
  if (count < 1 || totalCents < count) return [];
  const base = Math.floor(totalCents / count);
  const rest = totalCents - base * count;
  return Array.from({ length: count }, (_, index) => (index === 0 ? base + rest : base));
}
