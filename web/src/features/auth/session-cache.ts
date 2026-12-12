import type { QueryClient } from "@tanstack/react-query";

export const meKey = ["me"] as const;

/**
 * Ao entrar: esquece o que ficou em memória e confere de novo quem está logado. A sessão pode ter
 * caído sem passar pelo "Sair" (que já limpa tudo); sem isto, quem entrasse na mesma aba veria por
 * instantes os dados de quem a usou antes.
 */
export function startSession(queryClient: QueryClient): Promise<void> {
  queryClient.removeQueries({ predicate: (query) => query.queryKey[0] !== meKey[0] });
  return queryClient.invalidateQueries({ queryKey: meKey });
}
