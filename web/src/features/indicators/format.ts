import type { Indicator } from "./api";

const MONTHS = ["jan", "fev", "mar", "abr", "mai", "jun", "jul", "ago", "set", "out", "nov", "dez"];

const twoDecimals = new Intl.NumberFormat("pt-BR", { minimumFractionDigits: 2, maximumFractionDigits: 2 });

export type IndicatorDisplay = { label: string; value: string; detail: string };

/** `2026-12-10` → `10/12`, sem passar por `Date` (que trocaria o dia pelo fuso). */
function dayMonth(isoDate: string): string {
  const [, month, day] = isoDate.split("-");
  return `${day}/${month}`;
}

function monthYear(isoDate: string): string {
  const [year, month] = isoDate.split("-");
  return `${MONTHS[Number(month) - 1]}/${year}`;
}

/** Como cada indicador aparece no Início (spec 019): números em pt-BR e a data a que se referem. */
export function formatIndicator(indicator: Indicator): IndicatorDisplay {
  const number = twoDecimals.format(indicator.value);
  switch (indicator.kind) {
    case "selic":
      return { label: "Selic", value: `${number}% a.a.`, detail: "meta do Copom" };
    case "cdi":
      return { label: "CDI", value: `${number}% a.a.`, detail: `em ${dayMonth(indicator.referenceDate)}` };
    case "ipca12m":
      return { label: "IPCA 12 meses", value: `${number}%`, detail: `até ${monthYear(indicator.referenceDate)}` };
    case "dollar":
      return { label: "Dólar", value: `R$ ${number}`, detail: `PTAX de ${dayMonth(indicator.referenceDate)}` };
  }
}
