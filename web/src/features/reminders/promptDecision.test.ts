import { describe, expect, it } from "vitest";

import { decidePrompt } from "./promptDecision";

const base = { eligible: true, hasSubscription: false, permission: "default" as NotificationPermission, dismissed: false };

describe("decidePrompt (spec 020, RN6 e RN7)", () => {
  it("pergunta no app instalado que ainda não recebe", () => {
    expect(decidePrompt(base)).toBe("ask");
  });

  it("não aparece fora do app instalado ou sem suporte a push", () => {
    expect(decidePrompt({ ...base, eligible: false })).toBe("hidden");
  });

  it("não volta a perguntar depois de 'Agora não' nem com a permissão negada", () => {
    expect(decidePrompt({ ...base, dismissed: true })).toBe("hidden");
    expect(decidePrompt({ ...base, permission: "denied" })).toBe("hidden");
  });

  it("regrava o aparelho já inscrito em nome de quem está logado, sem perguntar", () => {
    expect(decidePrompt({ ...base, hasSubscription: true })).toBe("resync");
    expect(decidePrompt({ ...base, hasSubscription: true, dismissed: true })).toBe("resync");
  });
});
