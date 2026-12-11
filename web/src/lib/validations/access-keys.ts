import { z } from "zod";

/** Spec 022, RN3: só três validades, e nenhuma "para sempre". A API confere de novo. */
export const ACCESS_KEY_VALIDITY_DAYS = [30, 90, 365] as const;
export type AccessKeyValidity = (typeof ACCESS_KEY_VALIDITY_DAYS)[number];
export const DEFAULT_ACCESS_KEY_VALIDITY: AccessKeyValidity = 90;

export const ACCESS_KEY_NAME_MAX = 40;

/** RN9: o limite de chaves ativas. Quem barra é o banco; a tela só avisa antes. */
export const MAX_ACTIVE_ACCESS_KEYS = 5;

/** As mesmas mensagens do CreateAccessKeyValidator da API. */
export const createAccessKeySchema = z.object({
  name: z
    .string()
    .trim()
    .min(1, "Dê um nome à chave")
    .max(ACCESS_KEY_NAME_MAX, `Use no máximo ${ACCESS_KEY_NAME_MAX} caracteres`),
  expiresInDays: z
    .number()
    .refine((days) => (ACCESS_KEY_VALIDITY_DAYS as readonly number[]).includes(days), "Escolha 30, 90 ou 365 dias"),
  password: z.string().min(1, "Informe sua senha"),
});

export type AccessKeyStatus = "active" | "expired" | "revoked";

const STATUS_LABELS: Record<AccessKeyStatus, string> = {
  active: "Ativa",
  expired: "Vencida",
  revoked: "Revogada",
};

/** A situação sempre em texto, além da cor (CA-a11y). */
export function accessKeyStatusLabel(status: AccessKeyStatus): string {
  return STATUS_LABELS[status];
}

export function validityLabel(days: AccessKeyValidity): string {
  return days === 365 ? "1 ano" : `${days} dias`;
}
