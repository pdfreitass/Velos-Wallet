/** O que o cartão de ativação faz ao abrir o app (spec 020, RN6 e RN7). */
export type PromptDecision = "resync" | "ask" | "hidden";

type PromptFacts = {
  /** App instalado (aberto pelo ícone) e navegador que recebe push. */
  eligible: boolean;
  hasSubscription: boolean;
  permission: NotificationPermission;
  dismissed: boolean;
};

/**
 * Um aparelho já inscrito é regravado em nome de quem está logado (RN7) e não pergunta nada. Fora isso,
 * só pergunta se a pessoa ainda não negou nem disse "Agora não" neste aparelho (RN6).
 */
export function decidePrompt({ eligible, hasSubscription, permission, dismissed }: PromptFacts): PromptDecision {
  if (!eligible) return "hidden";
  if (hasSubscription) return "resync";
  if (permission === "denied" || dismissed) return "hidden";
  return "ask";
}
