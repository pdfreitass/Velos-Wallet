import { useMutation, useQueryClient } from "@tanstack/react-query";

import { api, ApiError, toApiError } from "@/lib/api/client";
import { downloadFileName } from "@/lib/validations/profile";

export type ExportFormat = "json" | "csv";

/** Corrigir o nome (spec 014, LGPD art. 18, III). */
export function useUpdateName() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (name: string) => api("/api/me", { method: "PUT", body: { name } }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ["me"] }),
  });
}

/**
 * Baixa os dados (art. 18, II e V) pela mesma sessão: o cookie httpOnly vai sozinho e o arquivo
 * vira download no navegador. Nada fica guardado no app depois.
 */
export async function downloadMyData(format: ExportFormat): Promise<void> {
  let response: Response;
  try {
    // O header do app também aqui: a API recusa o download sem ele, para um link de outro site não
    // conseguir disparar o arquivo (revisão de segurança da spec 014).
    response = await fetch(`/api/me/exportar?formato=${format}`, {
      credentials: "same-origin",
      headers: { "X-Velos-Csrf": "1" },
    });
  } catch {
    throw new ApiError(0, "network_error", "Sem conexão com o servidor.");
  }
  if (!response.ok) throw await toApiError(response);

  const blob = await response.blob();
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = downloadFileName(response.headers.get("Content-Disposition"), `velos-dados.${format}`);
  document.body.append(link);
  link.click();
  link.remove();
  // O clique já entregou o arquivo ao navegador; liberar a memória logo depois.
  window.setTimeout(() => URL.revokeObjectURL(url), 10_000);
}

/**
 * Encerrar a conta (art. 18, VI). O cache NÃO é limpo aqui: a tela limpa e navega no mesmo passo,
 * senão o guarda da rota reage ao cache vazio antes e o aviso de "conta encerrada" se perde.
 */
export function useCloseAccount() {
  return useMutation({
    mutationFn: (input: { password: string; captchaToken?: string | null }) =>
      api("/api/me", { method: "DELETE", body: input }),
  });
}
