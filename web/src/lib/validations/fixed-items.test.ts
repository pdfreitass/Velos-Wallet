import { expect, it } from "vitest";

import { fixedItemFormSchema, settleFormSchema } from "./fixed-items";

const valid = { type: "expense", name: " Academia ", amountCents: 9_990, dueDay: 5, accountId: "a", categoryId: "" };

it("aceita uma conta fixa sem categoria e tira os espaços do nome", () => {
  expect(fixedItemFormSchema.parse(valid).name).toBe("Academia");
});

// As mesmas mensagens da API (SaveFixedItem.cs).
it.each([
  [{ name: "  " }, "Informe o nome"],
  [{ name: "a".repeat(101) }, "O nome pode ter no máximo 100 caracteres"],
  [{ amountCents: 0 }, "Informe um valor maior que zero"],
  [{ dueDay: 0 }, "Escolha um dia de 1 a 31"],
  [{ dueDay: 32 }, "Escolha um dia de 1 a 31"],
  [{ dueDay: 1.5 }, "Escolha um dia de 1 a 31"],
  [{ dueDay: Number.NaN }, "Escolha um dia de 1 a 31"],
  [{ dueDay: null }, "Escolha um dia de 1 a 31"],
  [{ accountId: "" }, "Escolha a conta"],
])("recusa %o", (change, message) => {
  const result = fixedItemFormSchema.safeParse({ ...valid, ...change });
  expect(result.error?.issues.map((issue) => issue.message)).toEqual([message]);
});

it("não deixa marcar com data no futuro", () => {
  expect(settleFormSchema.safeParse({ amountCents: 1, date: "2999-01-01" }).success).toBe(false);
  expect(settleFormSchema.safeParse({ amountCents: 1, date: "2026-12-01" }).success).toBe(true);
});
