import { QueryClient } from "@tanstack/react-query";
import { describe, expect, it } from "vitest";

import { meKey, startSession } from "./session-cache";

describe("cache ao entrar", () => {
  it("esquece os dados de quem usou a aba antes e confere de novo quem entrou", async () => {
    const queryClient = new QueryClient();
    queryClient.setQueryData(meKey, { name: "A", email: null });
    queryClient.setQueryData(["dashboard", "subscriptions"], { items: ["de A"] });
    queryClient.setQueryData(["accounts"], ["de A"]);

    await startSession(queryClient);

    expect(queryClient.getQueryData(["dashboard", "subscriptions"])).toBeUndefined();
    expect(queryClient.getQueryData(["accounts"])).toBeUndefined();
    expect(queryClient.getQueryState(meKey)?.isInvalidated).toBe(true);
  });
});
