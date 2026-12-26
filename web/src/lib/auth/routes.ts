/**
 * Rotas do front (spec 001, P1: em português; RN8).
 *
 * Quem protege os dados é a API (FallbackPolicy). No front, a lista de rotas públicas é a
 * árvore de web/src/router.tsx: o que não está nela passa pelo RequireAuth.
 */
export const ROUTES = {
  signIn: "/entrar",
  signUp: "/cadastro",
  forgotPassword: "/recuperar-senha",
  resetPassword: "/redefinir-senha",
  authError: "/auth/erro",
  /** Destino depois de entrar e fallback de todo redirecionamento. */
  home: "/painel",
  accounts: "/contas",
  newAccount: "/contas/nova",
  categories: "/categorias",
  newCategory: "/categorias/nova",
  transactions: "/transacoes",
  newTransaction: "/transacoes/nova",
  /** Spec 015. */
  importStatement: "/transacoes/importar",
  goals: "/metas",
  newGoal: "/metas/nova",
  /** Spec 024 (c). Aceita `?inicio=yyyy-MM-dd` (uma segunda); sem ele, a semana passada. */
  weekSummary: "/resumo/semana",
  /** Spec 027: o radar de assinaturas (só sugere). */
  subscriptions: "/assinaturas",
  /** Spec 029: limite de gasto por categoria (link em Categorias e no Início). */
  limits: "/limites",
  /** Spec 030: o que se repete todo mês (link no Início e em Contas). */
  fixedItems: "/contas-fixas",
  newFixedItem: "/contas-fixas/nova",
  /** Spec 012. Aceita `?categoria=<id>` para abrir já numa categoria. */
  simulation: "/simular",
  /** Specs 018 e 020: a página Notificações, sem item no menu (link na tela de Contas). */
  reminders: "/notificacoes",
  /** Spec 014 (LGPD): nome, exportar os dados e encerrar a conta. */
  profile: "/perfil",
  /** Spec 014: páginas públicas, abertas com ou sem sessão. */
  privacy: "/privacidade",
  terms: "/termos",
} as const;

export const accountPath = (id: string) => `${ROUTES.accounts}/${id}`;
/** Spec 016. Aceita `?mes=yyyy-MM`; sem ele, a fatura aberta. */
export const invoicePath = (id: string, month?: string) =>
  `${ROUTES.accounts}/${id}/fatura${month ? `?mes=${month}` : ""}`;
export const categoryPath = (id: string) => `${ROUTES.categories}/${id}`;
export const transactionPath = (id: string) => `${ROUTES.transactions}/${id}`;
export const fixedItemPath = (id: string) => `${ROUTES.fixedItems}/${id}`;
export const goalPath = (id: string) => `${ROUTES.goals}/${id}`;
export const editGoalPath = (id: string) => `${ROUTES.goals}/${id}/editar`;
