import { expect, test, type Page, type Route } from "@playwright/test";

/**
 * Nenhuma tela pode ser mais larga que um iPhone (375 px, e 320 px com "Zoom de ecrã"). Antes disto, o título "Transações" e os
 * botões "Importar" e "Nova" não cabiam lado a lado: a página ficava mais larga que o ecrã e o iPhone
 * deixava arrastá-la para os lados.
 *
 * Roda contra o servidor de desenvolvimento (`npm run dev`), com a API toda simulada por
 * `page.route`: não entra em conta nenhuma e não toca na produção. Os dados têm nomes e valores
 * compridos de propósito.
 *
 *   npm run dev           (noutro terminal)
 *   npm run test:e2e:layout
 */

const MONTH = "2026-12";
const LONG =
  "Corrida para o centro (de madrugada, depois da festa da empresa toda)";

const category = (
  id: string,
  name: string,
  icon: string,
  type = "expense",
) => ({ id, name, type, color: "#e11d48", icon });
const categories = [
  category("c1", "Presentes, passeios e afins", "heart-pulse"),
  category("c2", "Alimentação fora de casa e mercado", "utensils-crossed"),
  category("c3", "Salário principal da empresa", "briefcase", "income"),
];

const accounts = [
  {
    id: "a1",
    name: "Banco conta principal do dia a dia",
    type: "checking",
    initialBalanceCents: 0,
    balanceCents: 123456789,
  },
  {
    id: "a2",
    name: "Caixinha Viagem de férias em 2027",
    type: "savings",
    initialBalanceCents: 0,
    balanceCents: 999999,
  },
  {
    id: "a3",
    name: "Cartão Banco Visa Platinum Internacional",
    type: "creditCard",
    initialBalanceCents: 0,
    balanceCents: -567890,
    creditLimitCents: 1000000,
    closingDay: 3,
    closingDaysBeforeDue: null,
    dueDay: 10,
    usedCents: 567890,
    availableCents: 432110,
  },
];

const ref = (account: (typeof accounts)[number]) => ({
  id: account.id,
  name: account.name,
});
const transaction = (
  id: string,
  type: string,
  amountCents: number,
  extra: object = {},
) => ({
  id,
  type,
  amountCents,
  date: "2026-12-10",
  description: LONG,
  account: ref(accounts[0]),
  transferAccount: null,
  category: {
    id: "c1",
    name: categories[0].name,
    color: "#e11d48",
    icon: "heart-pulse",
  },
  ...extra,
});
const transactions = [
  transaction("t1", "expense", 1210),
  transaction("t2", "expense", 32500, {
    account: ref(accounts[2]),
    installmentNumber: 1,
    installmentCount: 2,
  }),
  transaction("t3", "transfer", 25000, {
    transferAccount: ref(accounts[1]),
    category: null,
  }),
  transaction("t4", "income", 543210, {
    category: {
      id: "c3",
      name: categories[2].name,
      color: "#16a34a",
      icon: "briefcase",
    },
  }),
  transaction("t5", "expense", 100000000),
];

const goal = {
  id: "g1",
  name: "Reserva de emergência de seis meses de despesas",
  targetCents: 3000000,
  deadline: "2027-12-31",
  currentCents: 1234567,
  contributionCount: 4,
  remainingCents: 1765433,
  excessCents: 0,
  status: "inProgress",
  monthlyPaceCents: 147119,
  deadlinePassed: false,
};

// Spec 030: valores e nomes compridos também nas contas fixas.
const fixedItem = (id: string, change: Record<string, unknown>) => ({
  id,
  type: "expense",
  name: `Academia ${id} do bairro com plano anual`,
  amountCents: 99999999999,
  accountName: "Cartão Banco Visa Platinum Internacional",
  category: { name: "Presentes, passeios e afins", color: "#e11d48", icon: "heart-pulse" },
  month: MONTH,
  dueDate: "2026-12-10",
  status: "upcoming",
  suggestedDate: "2026-12-10",
  payment: null,
  suggestion: null,
  ...change,
});
const fixedCandidates = [
  {
    transactionId: "t1",
    amountCents: 9990,
    date: "2026-12-09",
    description: "COMPRA CARTAO ACADEMIA DO BAIRRO UNIDADE CENTRO 0001",
    accountName: "Cartão Banco Visa Platinum Internacional",
    categoryName: null,
    isLikely: true,
  },
  {
    transactionId: "t2",
    amountCents: 99999999999,
    date: "2026-12-01",
    description: null,
    accountName: "Banco conta principal do dia a dia",
    categoryName: "Presentes, passeios e afins",
    isLikely: false,
  },
];

const API: Record<string, unknown> = {
  "/api/me": { name: "Pessoa Teste", email: "pessoa@example.com" },
  "/api/dashboard": {
    month: MONTH,
    accountCount: 2,
    creditCardCount: 1,
    totalBalanceCents: 124456788,
    creditCardDebtCents: 567890,
    incomeCents: 543210,
    expenseCents: 100567890,
    netCents: -100024680,
    categories: categories.slice(0, 2).map((c, i) => ({
      categoryId: c.id,
      name: c.name,
      color: c.color,
      icon: c.icon,
      amountCents: 50000 * (i + 1),
    })),
    previousMonth: { month: "2026-11", expenseCents: 99999999 },
  },
  // Spec 023: a fechada com pagamento parcial, a linha de texto mais comprido.
  "/api/dashboard/invoices": [
    {
      accountId: "a3",
      accountName: accounts[2].name,
      month: MONTH,
      status: "closed",
      closingDate: "2026-12-03",
      dueDate: "2026-12-10",
      amountCents: 99974999,
      totalCents: 99999999,
      paidCents: 25000,
    },
  ],
  // Spec 027: um nome comprido e um valor grande, que são o que estoura a linha em 320 px.
  "/api/subscriptions": {
    items: [
      {
        description: "Academia Corpo em Movimento Unidade Centro Plano Anual",
        categoryName: "Saúde e bem-estar",
        accountName: "Cartão de crédito Cresol Mastercard",
        amountCents: 99999999,
        yearlyCents: 1199999988,
        lastDate: "2026-11-05",
        nextChargeDate: "2026-12-05",
        isLate: true,
        months: 6,
      },
      {
        description: "Spotify",
        categoryName: null,
        accountName: "Nubank",
        amountCents: 2190,
        yearlyCents: 26280,
        lastDate: "2026-11-20",
        nextChargeDate: "2026-12-20",
        isLate: false,
        months: 4,
      },
    ],
    // Mais do que as listadas: o título comprido dos totais.
    totalCount: 60,
    monthlyTotalCents: 100002189,
    yearlyTotalCents: 1200026268,
    windowMonths: 6,
    from: "2026-07-01",
    until: "2026-12-12",
  },
  // Spec 029: os três estados, com o maior valor possível, e uma categoria sem limite.
  "/api/limits": {
    month: MONTH,
    items: [
      {
        categoryId: "c1",
        name: categories[0].name,
        color: "#E8833A",
        icon: categories[0].icon,
        spentCents: 99999999999,
        limit: {
          limitCents: 50000,
          remainingCents: 0,
          excessCents: 99999949999,
          status: "over",
        },
        suggestionCents: 123456789,
      },
      {
        categoryId: "c2",
        name: categories[1].name,
        color: "#2A75F5",
        icon: categories[1].icon,
        spentCents: 99999999998,
        limit: {
          limitCents: 99999999999,
          remainingCents: 1,
          excessCents: 0,
          status: "near",
        },
        suggestionCents: null,
      },
      {
        categoryId: "c4",
        name: "Transporte",
        color: "#7C5CF5",
        icon: "car",
        spentCents: 12345,
        limit: {
          limitCents: 50000,
          remainingCents: 37655,
          excessCents: 0,
          status: "within",
        },
        suggestionCents: 30000,
      },
      {
        categoryId: "c5",
        name: "Farmácia, exames e consultas",
        color: "#DD4150",
        icon: "heart-pulse",
        spentCents: 99999999999,
        limit: null,
        suggestionCents: 45678,
      },
    ],
  },
  "/api/dashboard/week": {
    start: "2026-11-30",
    end: "2026-12-06",
    isCurrentWeek: false,
    incomeCents: 543210,
    expenseCents: 100567890,
    netCents: -100024680,
    hasEntries: true,
    categories: categories.slice(0, 2).map((c, i) => ({
      categoryId: c.id,
      name: c.name,
      color: c.color,
      icon: c.icon,
      amountCents: 50000 * (i + 1),
    })),
    previousExpenseCents: 99999999,
  },
  "/api/goals": [goal],
  "/api/goals/g1": {
    goal,
    contributions: [{ id: "k1", amountCents: 1234567, date: "2026-12-01" }],
  },
  "/api/indicators": {
    items: [
      { kind: "selic", value: 13.75, referenceDate: "2026-12-11" },
      { kind: "cdi", value: 13.65, referenceDate: "2026-12-09" },
      { kind: "ipca12m", value: 4.63, referenceDate: "2026-10-01" },
      { kind: "dollar", value: 5.7344, referenceDate: "2026-12-10" },
    ],
  },
  "/api/accounts": accounts,
  "/api/accounts/a1": accounts[0],
  "/api/accounts/a3/invoice": {
    accountId: "a3",
    accountName: accounts[2].name,
    month: MONTH,
    openMonth: MONTH,
    periodStart: "2026-11-04",
    closingDate: "2026-12-03",
    dueDate: "2026-12-10",
    totalCents: 567890,
    paymentsCents: 25000,
    // Spec 025: a aberta não tem situação de pagamento (RN3).
    paymentStatus: null,
    remainingCents: null,
    overpaidCents: null,
    previousDebtPaidCents: null,
    creditLimitCents: 1000000,
    availableCents: 432110,
    items: transactions.slice(0, 2),
    payments: [transactions[2]],
  },
  "/api/categories": categories,
  "/api/categories/c1": categories[0],
  "/api/transactions": {
    month: MONTH,
    incomeCents: 543210,
    expenseCents: 100567890,
    items: transactions,
  },
  "/api/simulation/base": {
    windowMonths: 3,
    categories: categories.slice(0, 2).map((c) => ({
      categoryId: c.id,
      name: c.name,
      color: c.color,
      icon: c.icon,
      monthsCounted: 3,
      averageCents: 123456,
    })),
  },
  "/api/fixed-items": {
    month: MONTH,
    toPayCents: 99999999999,
    toReceiveCents: 99999999999,
    previous: [fixedItem("f0", { month: "2026-11", dueDate: "2026-11-30", status: "late" })],
    items: [
      fixedItem("f1", { status: "late", suggestion: fixedCandidates[0] }),
      fixedItem("f2", { status: "today", type: "income", name: "Salário", category: null }),
      fixedItem("f3", { status: "done", payment: { transactionId: "t1", amountCents: 11000, date: "2026-12-09" } }),
      fixedItem("f4", { status: "skipped" }),
    ],
    inactive: [
      { id: "f5", type: "expense", name: LONG, amountCents: 99999999999, dueDay: 31, isPaused: false, startsOn: "2027-01" },
      { id: "f6", type: "expense", name: "Clube", amountCents: 5000, dueDay: 5, isPaused: true, startsOn: MONTH },
    ],
  },
  "/api/fixed-items/f1": {
    id: "f1",
    type: "expense",
    name: "Academia",
    amountCents: 9990,
    dueDay: 10,
    accountId: "a1",
    categoryId: "c1",
    startsOn: "2026-12-01",
    isPaused: false,
  },
  "/api/fixed-items/f1/months/2026-12/candidates": fixedCandidates,
  "/api/reminders": {
    enabled: true,
    time: "21:00",
    monthEnabled: true,
    marketEnabled: true,
    spendingEnabled: true,
    goalEnabled: true,
    weekSummaryEnabled: true,
    monthSummaryEnabled: true,
    limitEnabled: true,
    devices: 1,
    publicKey: "BPUBLICA",
  },
};

/** Todas as telas da área logada que se abrem sem formulário preenchido. */
const PAGES = [
  "/painel",
  "/transacoes",
  "/transacoes/nova",
  "/transacoes/importar",
  "/contas",
  "/contas/nova",
  "/contas/a3/fatura",
  "/categorias",
  "/categorias/nova",
  "/metas",
  "/metas/nova",
  "/metas/g1",
  "/simular",
  "/notificacoes",
  "/resumo/semana",
  "/assinaturas",
  "/limites",
  "/contas-fixas",
  "/contas-fixas/nova",
  "/contas-fixas/f1",
];

async function mockApi(page: Page, unknown: string[]) {
  // Só a API: um glob "**/api/**" apanharia também os módulos do Vite em /src/lib/api/.
  await page.route(
    (url) => url.pathname.startsWith("/api/"),
    async (route: Route) => {
      const path = new URL(route.request().url()).pathname;
      if (path in API) {
        await route.fulfill({ json: API[path] });
        return;
      }
      unknown.push(path);
      await route.fulfill({
        status: 404,
        json: { title: "Não encontrado", status: 404 },
      });
    },
  );
}

/**
 * O que passa da borda do ecrã. A rede de segurança do CSS (`overflow-x: clip` no html) esconderia o
 * problema, por isso é desligada aqui. Para a mensagem do erro: os elementos fora da borda e os que
 * têm texto a transbordar (um valor grande num cartão estreito não é um elemento próprio).
 */
function overflowing(page: Page) {
  return page.evaluate(() => {
    document.documentElement.style.setProperty(
      "overflow-x",
      "visible",
      "important",
    );
    const root = document.documentElement;
    const width = root.clientWidth;
    const describe = (element: Element) =>
      `${element.tagName.toLowerCase()}.${String(element.className).split(" ").slice(0, 3).join(".")} "${(element.textContent ?? "").trim().slice(0, 40)}"`;
    const found: string[] = [];
    for (const element of Array.from(
      document.body.querySelectorAll<HTMLElement>("*"),
    )) {
      if (element.closest(".sr-only")) continue;
      const box = element.getBoundingClientRect();
      if (box.width === 0 || box.height === 0) continue;
      const clips = getComputedStyle(element).overflowX !== "visible";
      if (box.right > width + 1 || box.left < -1) {
        found.push(
          `fora [${Math.round(box.left)}→${Math.round(box.right)}] ${describe(element)}`,
        );
      } else if (
        !clips &&
        element.children.length === 0 &&
        (element.textContent ?? "").trim() !== "" &&
        element.scrollWidth > element.clientWidth + 1
      ) {
        found.push(
          `texto ${element.scrollWidth}>${element.clientWidth} ${describe(element)}`,
        );
      }
    }
    return { width, scrollWidth: root.scrollWidth, found: found.slice(0, 8) };
  });
}

/** 375 px: iPhone comum. 320 px: iPhone pequeno, ou qualquer um com "Zoom de ecrã" ligado. */
const WIDTHS = [375, 320];

for (const width of WIDTHS)
  for (const path of PAGES) {
    test(`${path} cabe em ${width} px`, async ({ page }) => {
      const unknown: string[] = [];
      await page.setViewportSize({ width, height: 812 });
      await mockApi(page, unknown);

      await page.goto(path);
      await expect(page.locator("main h1").first()).toBeVisible();
      await page.waitForLoadState("networkidle");

      const result = await overflowing(page);
      expect(unknown, "rotas da API sem resposta simulada").toEqual([]);
      expect(
        result.found,
        `largura ${result.width}, conteúdo ${result.scrollWidth}`,
      ).toEqual([]);
      expect(
        result.scrollWidth,
        "a página rola para os lados",
      ).toBeLessThanOrEqual(result.width);
    });
  }

// Spec 027: a conclusão da importação só se vê depois de enviar e revisar um arquivo.
for (const width of WIDTHS)
  test(`importar escolhe a categoria uma vez por loja, leva ao radar e cabe em ${width} px`, async ({
    page,
  }) => {
    const unknown: string[] = [];
    await page.setViewportSize({ width, height: 812 });
    await mockApi(page, unknown);
    await page.route("**/api/imports/preview", (route) =>
      route.fulfill({
        json: {
          format: "csv",
          // Spec 015, RN9: a mesma loja em dois meses, nunca vista, sem categoria sugerida.
          lines: ["2026-11-03", "2026-12-03"].map((date, index) => ({
            importId: `csv:${index}`,
            date,
            amountCents: 9990,
            type: "expense",
            description: LONG,
            nameKey: "mesma loja",
            suggestedCategoryId: null,
            status: "new",
            problem: null,
          })),
        },
      }),
    );
    await page.route("**/api/imports", (route) =>
      route.fulfill({ json: { imported: 2, skipped: 0 } }),
    );

    await page.goto("/transacoes/importar");
    await page.locator("#import-account").click();
    await page.getByRole("option", { name: accounts[0].name }).click();
    await page.getByLabel("Arquivo do extrato").setInputFiles({
      name: "extrato.csv",
      mimeType: "text/csv",
      buffer: Buffer.from("Data;Valor;Descrição\n"),
    });
    await page.locator("form button[type=submit]").click();

    const confirm = page.getByRole("button", { name: "Importar 2 movimentos" });
    await expect(confirm).toBeDisabled();
    await page.getByRole("combobox", { name: "Categoria" }).first().click();
    await page.getByRole("option", { name: categories[0].name }).click();
    await expect(page.getByRole("status")).toHaveText(
      `${categories[0].name}: aplicada a mais 1 movimento com o mesmo nome.`,
    );
    expect((await overflowing(page)).found).toEqual([]);
    await page.screenshot({ path: `test-results/revisao-${width}.png` });
    await confirm.click();
    await expect(page.getByText("2 movimentos importados")).toBeVisible();

    const result = await overflowing(page);
    expect(result.found).toEqual([]);
    expect(result.scrollWidth).toBeLessThanOrEqual(result.width);
    await page.screenshot({ path: `test-results/conclusao-${width}.png` });

    await page
      .getByRole("link", { name: "Ver assinaturas que se repetem" })
      .click();
    await expect(
      page.getByRole("heading", { level: 1, name: "Assinaturas" }),
    ).toBeVisible();
    expect(unknown, "rotas da API sem resposta simulada").toEqual([]);
  });

// Spec 029: a média só preenche o campo; grava quem toca em "Salvar limite" (RN5, CA4).
for (const width of WIDTHS)
  test(`definir um limite com a média, e tirar outro, cabe em ${width} px`, async ({
    page,
  }) => {
    const unknown: string[] = [];
    const saved: string[] = [];
    await page.setViewportSize({ width, height: 812 });
    await mockApi(page, unknown);
    await page.route("**/api/categories/*/limit", (route) => {
      const request = route.request();
      saved.push(
        `${request.method()} ${new URL(request.url()).pathname} ${request.postData() ?? ""}`.trim(),
      );
      return route.fulfill({ status: 204 });
    });

    await page.goto("/limites");
    await expect(
      page.getByText("Perto do limite · restam R$\u00a00,01"),
    ).toBeVisible();
    await page.screenshot({
      path: `test-results/limites-${width}.png`,
      fullPage: true,
    });
    await page
      .getByRole("button", {
        name: "Definir limite de Farmácia, exames e consultas",
      })
      .click();
    const dialog = page.getByRole("dialog");
    // Fechar devolve o foco ao botão que abriu.
    await page.keyboard.press("Escape");
    await expect(dialog).toBeHidden();
    const define = page.getByRole("button", {
      name: "Definir limite de Farmácia, exames e consultas",
    });
    await expect(define).toBeFocused();
    await define.click();
    // Um toque lento: o botão não pode sair do lugar entre apertar e soltar.
    await dialog
      .getByRole("button", { name: "Usar a média" })
      .click({ delay: 300, position: { x: 20, y: 3 } });
    await expect(dialog.getByLabel("Limite por mês")).toHaveValue("456,78");
    expect(saved).toEqual([]);
    expect((await overflowing(page)).found).toEqual([]);
    await page.screenshot({ path: `test-results/limite-dialogo-${width}.png` });
    await dialog.getByRole("button", { name: "Salvar limite" }).click();
    await expect(dialog).toBeHidden();
    await expect(define).toBeFocused();
    await expect(
      page.getByText("Limite de Farmácia, exames e consultas salvo."),
    ).toBeAttached();

    await page
      .getByRole("button", { name: "Mudar limite de Transporte" })
      .click();
    expect((await overflowing(page)).found).toEqual([]);
    await dialog.getByRole("button", { name: "Tirar limite" }).click();
    await expect(dialog).toBeHidden();

    expect(saved).toEqual([
      'PUT /api/categories/c5/limit {"limitCents":45678}',
      "DELETE /api/categories/c4/limit",
    ]);
    expect(unknown, "rotas da API sem resposta simulada").toEqual([]);
  });

// Spec 029, CA7: os interruptores são iguais por dentro; cada um tem de mudar só o seu campo.
test("desligar um aviso em Notificações desliga só esse", async ({ page }) => {
  const unknown: string[] = [];
  const saved: unknown[] = [];
  await page.setViewportSize({ width: 375, height: 812 });
  await mockApi(page, unknown);
  await page.route("**/api/reminders", (route) => {
    if (route.request().method() !== "PUT") return route.fallback();
    saved.push(route.request().postDataJSON());
    return route.fulfill({ status: 204 });
  });
  const allOn = {
    enabled: true,
    time: "21:00",
    monthEnabled: true,
    marketEnabled: true,
    spendingEnabled: true,
    goalEnabled: true,
    weekSummaryEnabled: true,
    monthSummaryEnabled: true,
    limitEnabled: true,
  };
  const switches: [label: string, field: keyof typeof allOn][] = [
    ["Resumo da semana", "weekSummaryEnabled"],
    ["Resumo do mês", "monthSummaryEnabled"],
    ["Mercado", "marketEnabled"],
    ["Avisos de metas", "goalEnabled"],
    ["Alerta de gastos", "spendingEnabled"],
    ["Gastos do mês", "monthEnabled"],
    ["Limites de gasto", "limitEnabled"],
    ["Anotar os gastos do dia", "enabled"],
  ];

  await page.goto("/notificacoes");
  await expect(page.getByRole("switch")).toHaveCount(switches.length);
  for (const [index, [label, field]] of switches.entries()) {
    const notice = page.getByRole("switch", { name: label, exact: true });
    await notice.click();
    await expect(notice).not.toBeChecked();
    await page.getByRole("button", { name: "Salvar", exact: true }).click();
    await expect.poll(() => saved.length).toBe(index + 1);
    expect(saved.at(-1)).toEqual({ ...allOn, [field]: false });
    await notice.click();
  }
  expect(unknown, "rotas da API sem resposta simulada").toEqual([]);
});

// Spec 030: "Paguei", "Já lancei", "É este?" e pular mandam só o que a pessoa confirmou (RN5 a RN7).
for (const width of WIDTHS)
  test(`marcar as contas fixas do mês cabe em ${width} px`, async ({ page }) => {
    const unknown: string[] = [];
    const saved: string[] = [];
    await page.setViewportSize({ width, height: 812 });
    await mockApi(page, unknown);
    await page.route("**/api/fixed-items/*/months/**", (route) => {
      const request = route.request();
      if (request.method() === "GET") return route.fallback();
      saved.push(`${request.method()} ${new URL(request.url()).pathname} ${request.postData() ?? ""}`.trim());
      return route.fulfill({ status: 204 });
    });

    await page.goto("/contas-fixas");
    const rowOf = (id: string) =>
      page.getByRole("listitem").filter({ has: page.locator(`#fixa-${id}-2026-12`) });
    const row = rowOf("f1");
    const name = page.locator("#fixa-f1-2026-12");
    await expect(row.getByText("Venceu dia 10")).toBeVisible();
    await page.screenshot({ path: `test-results/contas-fixas-${width}.png`, fullPage: true });

    const dialog = page.getByRole("dialog");
    await row.getByRole("button", { name: "Paguei" }).click();
    await expect(dialog.getByText("Vira uma despesa em")).toBeVisible();
    await dialog.getByLabel("Valor").fill("110,00");
    expect((await overflowing(page)).found).toEqual([]);
    await page.screenshot({ path: `test-results/contas-fixas-paguei-${width}.png` });
    expect(saved).toEqual([]);
    await dialog.getByRole("button", { name: "Confirmar e lançar" }).click();
    await expect(dialog).toBeHidden();
    await expect(name).toBeFocused();

    await row.getByRole("button", { name: "Já lancei" }).click();
    await expect(dialog.getByText("Bem parecido")).toBeVisible();
    expect((await overflowing(page)).found).toEqual([]);
    await page.screenshot({ path: `test-results/contas-fixas-ja-lancei-${width}.png` });
    await dialog.getByRole("button", { name: /Presentes, passeios/ }).click();
    await expect(dialog).toBeHidden();

    await row.getByRole("button", { name: "Sim, é este" }).click();
    await expect.poll(() => saved.length).toBe(3);
    await expect(name).toBeFocused();
    await row.getByRole("button", { name: "Pular" }).click();
    await rowOf("f3").getByRole("button", { name: "Desfazer" }).click();
    await expect.poll(() => saved.length).toBe(5);

    expect(saved).toEqual([
      'POST /api/fixed-items/f1/months/2026-12/payment {"amountCents":11000,"date":"2026-12-10"}',
      'PUT /api/fixed-items/f1/months/2026-12/transaction {"transactionId":"t2"}',
      'PUT /api/fixed-items/f1/months/2026-12/transaction {"transactionId":"t1"}',
      "PUT /api/fixed-items/f1/months/2026-12/skipped",
      "DELETE /api/fixed-items/f3/months/2026-12",
    ]);
    expect(unknown, "rotas da API sem resposta simulada").toEqual([]);
  });

// Spec 030: o atalho da tela Assinaturas preenche o cadastro; nada é salvo sem confirmar.
test("cadastrar uma conta fixa a partir de Assinaturas", async ({ page }) => {
  const unknown: string[] = [];
  const saved: unknown[] = [];
  await page.setViewportSize({ width: 375, height: 812 });
  await mockApi(page, unknown);
  await page.route("**/api/fixed-items", (route) => {
    if (route.request().method() !== "POST") return route.fallback();
    saved.push(route.request().postDataJSON());
    return route.fulfill({ status: 201, json: { id: "f9" } });
  });

  await page.goto("/assinaturas");
  await page.getByRole("link", { name: /Cadastrar como conta fixa/ }).first().click();
  await expect(page.getByRole("heading", { level: 1, name: "Nova conta fixa" })).toBeVisible();
  await expect(page.getByLabel("Nome")).not.toHaveValue("");
  await page.getByLabel("Dia do mês").fill("");
  await page.getByRole("button", { name: "Cadastrar", exact: true }).click();
  await expect(page.getByText("Escolha um dia de 1 a 31")).toBeVisible();
  expect(saved).toEqual([]);

  await page.getByLabel("Nome").fill("Academia");
  // O campo leva o cursor ao fim ao receber o foco: sem o clique antes, o fill corre contra isso.
  await page.getByLabel("Valor por mês").click();
  await page.getByLabel("Valor por mês").fill("99,90");
  await page.getByLabel("Dia do mês").fill("10");
  await page.getByRole("combobox", { name: "Conta ou cartão" }).click();
  await page.getByRole("option", { name: /Banco conta principal/ }).click();
  await page.screenshot({ path: "test-results/contas-fixas-cadastro-375.png", fullPage: true });
  await page.getByRole("button", { name: "Cadastrar", exact: true }).click();
  await expect(page.getByRole("heading", { level: 1, name: "Contas fixas" })).toBeVisible();
  expect(saved).toEqual([
    expect.objectContaining({ type: "expense", name: "Academia", amountCents: 9990, dueDay: 10, accountId: "a1" }),
  ]);
  expect(unknown, "rotas da API sem resposta simulada").toEqual([]);
});

// Spec 030: a do mês passado sai da lista ao ser marcada, e o foco não pode cair no vazio.
test("marcar a conta fixa do mês passado leva o foco ao título", async ({ page }) => {
  const unknown: string[] = [];
  let settled = false;
  await page.setViewportSize({ width: 375, height: 812 });
  await mockApi(page, unknown);
  await page.route("**/api/fixed-items", (route) =>
    route.fulfill({
      json: { ...(API["/api/fixed-items"] as object), ...(settled ? { previous: [] } : {}) },
    }),
  );
  await page.route("**/api/fixed-items/*/months/**", (route) => {
    settled = true;
    return route.fulfill({ status: 204 });
  });
  const title = page.getByRole("heading", { level: 1, name: "Contas fixas" });
  const name = page.locator("#fixa-f0-2026-11");
  const row = page.getByRole("listitem").filter({ has: name });

  await page.goto("/contas-fixas");
  // Cancelar devolve o foco à linha.
  await row.getByRole("button", { name: "Paguei" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "Cancelar" }).click();
  await expect(name).toBeFocused();
  await row.getByRole("button", { name: "Paguei" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "Confirmar e lançar" }).click();
  await expect(row).toBeHidden();
  await expect(title).toBeFocused();

  settled = false;
  await page.reload();
  await row.getByRole("button", { name: "Pular" }).click();
  await expect(row).toBeHidden();
  await expect(title).toBeFocused();
  expect(unknown, "rotas da API sem resposta simulada").toEqual([]);
});
