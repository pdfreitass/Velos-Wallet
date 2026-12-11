import { describe, expect, it, vi } from "vitest";

import { installStaleBuildRecovery, STALE_BUILD_RELOAD_KEY } from "./stale-build";

function setup(lastReload: string | null, now = 100_000) {
  const listeners: Record<string, (event: Event) => void> = {};
  const target = {
    addEventListener: vi.fn((type: string, fn: (event: Event) => void) => {
      listeners[type] = fn;
    }),
  };
  const storage = new Map<string, string>(lastReload ? [[STALE_BUILD_RELOAD_KEY, lastReload]] : []);
  const reload = vi.fn();
  installStaleBuildRecovery({
    target,
    storage: {
      getItem: (k) => storage.get(k) ?? null,
      setItem: (k, v) => void storage.set(k, v),
    },
    reload,
    now: () => now,
  });
  const fire = () => {
    const event = new Event("vite:preloadError", { cancelable: true });
    listeners["vite:preloadError"]?.(event);
    return event;
  };
  return { fire, reload, storage };
}

describe("installStaleBuildRecovery", () => {
  it("recarrega a página quando um pedaço do build antigo não existe mais", () => {
    const { fire, reload, storage } = setup(null);

    const event = fire();

    expect(reload).toHaveBeenCalledOnce();
    expect(event.defaultPrevented).toBe(true);
    expect(storage.get(STALE_BUILD_RELOAD_KEY)).toBe("100000");
  });

  it("não entra em ciclo: se acabou de recarregar, deixa o erro aparecer", () => {
    const { fire, reload } = setup("95000");

    const event = fire();

    expect(reload).not.toHaveBeenCalled();
    expect(event.defaultPrevented).toBe(false);
  });

  it("volta a recarregar quando a última tentativa já é antiga", () => {
    const { fire, reload } = setup("1000");

    fire();

    expect(reload).toHaveBeenCalledOnce();
  });
});
