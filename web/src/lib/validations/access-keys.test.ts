import { describe, expect, it } from "vitest";

import { accessKeyStatusLabel, createAccessKeySchema, validityLabel } from "./access-keys";

const valid = { name: "Hermes no Telegram", expiresInDays: 90, password: "senha" };

describe("createAccessKeySchema (spec 022)", () => {
  it("tira os espaços do nome e aceita 30, 90 ou 365 dias", () => {
    expect(createAccessKeySchema.parse({ ...valid, name: "  Hermes  " }).name).toBe("Hermes");
    for (const days of [30, 90, 365]) {
      expect(createAccessKeySchema.safeParse({ ...valid, expiresInDays: days }).success).toBe(true);
    }
  });

  it("recusa com as mesmas mensagens da API", () => {
    const message = (input: object) => createAccessKeySchema.safeParse({ ...valid, ...input }).error?.issues[0]?.message;
    expect(message({ name: "   " })).toBe("Dê um nome à chave");
    expect(message({ name: "a".repeat(41) })).toBe("Use no máximo 40 caracteres");
    expect(message({ expiresInDays: 7 })).toBe("Escolha 30, 90 ou 365 dias");
    expect(message({ expiresInDays: 0 })).toBe("Escolha 30, 90 ou 365 dias");
    expect(message({ password: "" })).toBe("Informe sua senha");
  });
});

describe("textos das chaves", () => {
  it("diz a situação em palavras", () => {
    expect(accessKeyStatusLabel("active")).toBe("Ativa");
    expect(accessKeyStatusLabel("expired")).toBe("Vencida");
    expect(accessKeyStatusLabel("revoked")).toBe("Revogada");
  });

  it("chama 365 dias de 1 ano", () => {
    expect(validityLabel(30)).toBe("30 dias");
    expect(validityLabel(365)).toBe("1 ano");
  });
});
