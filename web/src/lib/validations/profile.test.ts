import { describe, expect, it } from "vitest";

import { confirmsClosing, downloadFileName, profileNameSchema } from "./profile";

describe("profileNameSchema (spec 014)", () => {
  it("tira os espaços e aceita o nome", () => {
    expect(profileNameSchema.parse({ name: "  Pedro Freitas " }).name).toBe("Pedro Freitas");
  });

  it("recusa nome vazio, curto ou longo, com as mesmas mensagens da API", () => {
    expect(profileNameSchema.safeParse({ name: "   " }).error?.issues[0]?.message).toBe("Informe seu nome");
    expect(profileNameSchema.safeParse({ name: "P" }).error?.issues[0]?.message).toBe(
      "O nome precisa ter pelo menos 2 letras",
    );
    expect(profileNameSchema.safeParse({ name: "a".repeat(81) }).error?.issues[0]?.message).toBe(
      "O nome pode ter no máximo 80 caracteres",
    );
  });
});

describe("confirmsClosing", () => {
  it("aceita ENCERRAR com espaços ou em minúsculas", () => {
    expect(confirmsClosing(" encerrar ")).toBe(true);
    expect(confirmsClosing("ENCERRAR")).toBe(true);
  });

  it("recusa qualquer outra coisa", () => {
    expect(confirmsClosing("")).toBe(false);
    expect(confirmsClosing("ENCERRA")).toBe(false);
    expect(confirmsClosing("sim")).toBe(false);
  });
});

describe("downloadFileName", () => {
  it("lê o nome que a API manda", () => {
    expect(
      downloadFileName(
        "attachment; filename=velos-dados-2026-12-11.json; filename*=UTF-8''velos-dados-2026-12-11.json",
        "x.json",
      ),
    ).toBe("velos-dados-2026-12-11.json");
    expect(downloadFileName('attachment; filename="velos-movimentacoes-2026-12-11.csv"', "x.csv")).toBe(
      "velos-movimentacoes-2026-12-11.csv",
    );
  });

  it("troca caracteres perigosos e usa o nome padrão sem cabeçalho", () => {
    expect(downloadFileName("attachment; filename=../../etc/passwd", "x")).toBe(".._.._etc_passwd");
    expect(downloadFileName(null, "velos-dados.json")).toBe("velos-dados.json");
  });
});
