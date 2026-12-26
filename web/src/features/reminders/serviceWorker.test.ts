import { describe, expect, it, vi } from "vitest";

import source from "../../../public/sw.js?raw";

type Shown = { title: string; tag: string; url: string };

/** Corre o `public/sw.js` com um `self` de mentira e devolve o que cada push mostrou. */
async function receive(...pushes: { title: string; body: string; url: string }[]): Promise<Shown[]> {
  const listeners = new Map<string, (event: unknown) => void>();
  const showNotification = vi.fn((title: string, options: { tag: string; data: { url: string } }) =>
    Promise.resolve({ title, options }),
  );
  const scope = {
    addEventListener: (type: string, listener: (event: unknown) => void) => listeners.set(type, listener),
    registration: { showNotification },
    location: { origin: "https://velos.test" },
  };
  new Function("self", source)(scope);

  for (const push of pushes) {
    const shown: Promise<unknown>[] = [];
    listeners.get("push")?.({
      data: { json: () => push },
      waitUntil: (work: Promise<unknown>) => shown.push(work),
    });
    await Promise.all(shown);
  }
  return showNotification.mock.calls.map(([title, options]) => ({ title, tag: options.tag, url: options.data.url }));
}

const daily = { title: "Anotar os gastos do dia", body: "Já anotou?", url: "/transacoes/nova" };
const limit = { title: "Limites de gasto", body: "Uma categoria passou do limite deste mês.", url: "/limites" };

describe("sw.js: qual notificação substitui qual", () => {
  // Spec 029: o aviso de limite sai entre 18h e 20h, no máximo duas vezes por mês em cada categoria. O
  // lembrete da noite chega pouco depois: com a mesma etiqueta, apagava-o da tela antes de ser lido.
  it("o lembrete da noite não apaga o aviso de limite", async () => {
    const [first, second] = await receive(limit, daily);

    expect(first.url).toBe("/limites");
    expect(second.url).toBe("/transacoes/nova");
    expect(second.tag).not.toBe(first.tag);
  });

  it("um aviso de limite novo substitui o anterior, em vez de empilhar", async () => {
    const [first, second] = await receive(limit, limit);

    expect(second.tag).toBe(first.tag);
  });

  it("os outros avisos continuam a substituir-se uns aos outros", async () => {
    const [first, second] = await receive({ ...daily, title: "Gastos do mês", url: "/transacoes" }, daily);

    expect(second.tag).toBe(first.tag);
  });
});
