import { afterEach, describe, expect, it, vi } from "vitest";

import { randomUuid } from "@/lib/uuid";

const UUID_V4 = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;

describe("randomUuid", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("usa o crypto.randomUUID quando existe", () => {
    expect(randomUuid()).toMatch(UUID_V4);
  });

  it("monta um UUID v4 válido quando o navegador não tem crypto.randomUUID", () => {
    const real = globalThis.crypto;
    vi.stubGlobal("crypto", { getRandomValues: real.getRandomValues.bind(real) });

    const first = randomUuid();

    expect(first).toMatch(UUID_V4);
    expect(randomUuid()).not.toBe(first);
  });
});
