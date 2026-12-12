import { describe, expect, it } from "vitest";

import { accountFormSchema, type AccountFormInput } from "./accounts";

const card: AccountFormInput = {
  type: "creditCard",
  name: "Cresol",
  amountCents: 0,
  overdraft: false,
  creditLimitCents: 0,
  closingMode: "day",
  closingDay: 27,
  closingDaysBeforeDue: null,
  dueDay: 7,
};

function issues(values: AccountFormInput) {
  const result = accountFormSchema.safeParse(values);
  return result.success ? [] : result.error.issues.map((issue) => [issue.path.join("."), issue.message]);
}

describe("accountFormSchema, os dias do cartão (spec 016 e spec 026)", () => {
  it("aceita o fechamento num dia do mês", () => {
    expect(issues(card)).toEqual([]);
  });

  it("aceita o fechamento N dias antes do vencimento (spec 026, RN1)", () => {
    expect(issues({ ...card, closingMode: "beforeDue", closingDay: null, closingDaysBeforeDue: 11 })).toEqual([]);
  });

  it.each([0, 26])("recusa %i dias antes do vencimento (RN5), com a mensagem da API", (days) => {
    expect(issues({ ...card, closingMode: "beforeDue", closingDay: null, closingDaysBeforeDue: days })).toEqual([
      ["closingDaysBeforeDue", "Escolha de 1 a 25 dias"],
    ]);
  });

  it("pede o vencimento junto com os dias antes", () => {
    expect(issues({ ...card, closingMode: "beforeDue", closingDay: null, closingDaysBeforeDue: 11, dueDay: null })).toEqual([
      ["dueDay", "Informe também o dia de vencimento"],
    ]);
  });

  it("pede os dias antes junto com o vencimento", () => {
    expect(issues({ ...card, closingMode: "beforeDue", closingDay: null, closingDaysBeforeDue: null })).toEqual([
      ["closingDaysBeforeDue", "Informe também o fechamento da fatura"],
    ]);
  });

  it("no modo do dia, pede o dia do fechamento junto com o vencimento", () => {
    expect(issues({ ...card, closingDay: null })).toEqual([["closingDay", "Informe também o fechamento da fatura"]]);
  });

  it("ignora o campo do modo que não está à vista, mesmo com o que a pessoa digitou antes", () => {
    expect(issues({ ...card, closingMode: "day", closingDaysBeforeDue: 99 })).toEqual([]);
    expect(issues({ ...card, closingMode: "day", closingDaysBeforeDue: Number.NaN })).toEqual([]);
    expect(issues({ ...card, closingMode: "beforeDue", closingDay: 99, closingDaysBeforeDue: 11 })).toEqual([]);
  });

  it("recusa o dia do fechamento fora de 1 a 31 ou que não é número", () => {
    expect(issues({ ...card, closingDay: 0 })).toEqual([["closingDay", "Escolha um dia de 1 a 31"]]);
    expect(issues({ ...card, closingDay: Number.NaN })).toEqual([["closingDay", "Escolha um dia de 1 a 31"]]);
  });

  it("fora do cartão, os campos do cartão não travam o envio", () => {
    expect(issues({ ...card, type: "checking", closingDay: 99, dueDay: null })).toEqual([]);
  });
});
