import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { api } from "@/lib/api/client";
import type { AccessKeyStatus, AccessKeyValidity } from "@/lib/validations/access-keys";

/** Uma linha da lista (spec 022). O código da chave nunca volta da API depois de criado. */
export type AccessKey = {
  id: string;
  name: string;
  lastFour: string;
  createdAt: string;
  lastUsedAt: string | null;
  expiresAt: string;
  revokedAt: string | null;
  status: AccessKeyStatus;
};

/** A única resposta que traz a chave em claro: a tela mostra uma vez e esquece. */
export type CreatedAccessKey = {
  id: string;
  token: string;
  name: string;
  lastFour: string;
  expiresAt: string;
};

export type CreateAccessKeyRequest = {
  name: string;
  expiresInDays: AccessKeyValidity;
  password: string;
  captchaToken?: string | null;
};

const accessKeysKey = ["access-keys"] as const;

export function useAccessKeys() {
  return useQuery({
    queryKey: accessKeysKey,
    queryFn: ({ signal }) => api<AccessKey[]>("/api/personal-access-tokens", { signal }),
  });
}

export function useCreateAccessKey() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: CreateAccessKeyRequest) =>
      api<CreatedAccessKey>("/api/personal-access-tokens", { method: "POST", body }),
    // Sem esperar a lista: a chave aparece na hora (LICOES, L62).
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: accessKeysKey }),
  });
}

/**
 * Revogar vale na hora (RN12). 404 = já não existe: a lista recarrega do mesmo jeito. O recarregar
 * NÃO é esperado: a linha vira "Revogada" e desmonta o diálogo, e os callbacks do `mutate` (fechar,
 * mover o foco) não rodariam mais (LICOES, L62).
 */
export function useRevokeAccessKey() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => api(`/api/personal-access-tokens/${encodeURIComponent(id)}`, { method: "DELETE" }),
    onSettled: () => void queryClient.invalidateQueries({ queryKey: accessKeysKey }),
  });
}
