/** Uma sugestão do radar (spec 027). Valores em centavos, somados no banco; datas em "yyyy-MM-dd". */
export type SubscriptionItem = {
  description: string;
  categoryName: string | null;
  accountName: string | null;
  /** A última cobrança (RN3). */
  amountCents: number;
  /** 12 × a última cobrança, calculado no banco. */
  yearlyCents: number;
  lastDate: string;
  /** A última mais um mês (RN4). */
  nextChargeDate: string;
  /** A próxima cobrança já passou e não foi lançada. */
  isLate: boolean;
  /** Em quantos meses da janela apareceu. */
  months: number;
};

/** A tela "Assinaturas": as sugestões e os totais de todas elas (RN3, RN7). */
export type SubscriptionRadar = {
  items: SubscriptionItem[];
  /** Quantas sugestões existem; a lista traz no máximo as 50 maiores. */
  totalCount: number;
  monthlyTotalCents: number;
  yearlyTotalCents: number;
  windowMonths: number;
  from: string;
  until: string;
};
