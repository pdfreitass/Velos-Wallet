import { createBrowserRouter, Navigate } from "react-router";

import { FullPageLoader } from "@/components/shared/FullPageState";
import { GuestOnly, RequireAuth } from "@/features/auth/guards";
import { LandingPage } from "@/pages/LandingPage";

/**
 * Rotas em português (P1 da spec 001). PRIVADO POR PADRÃO: tudo o que não está na lista
 * pública cai em RequireAuth, inclusive endereço desconhecido (que vira 404 só depois do login).
 *
 * A página inicial carrega junto com o app (é a porta de entrada); as outras telas carregam
 * SOB DEMANDA (spec 003, T1): quem abre "/" não baixa o código dos formulários (Zod, React
 * Hook Form) nem o do painel.
 */
export const router = createBrowserRouter([
  {
    hydrateFallbackElement: <FullPageLoader />,
    children: [
      {
        // Públicas. Quem já está logado vai para o painel (spec 003, RN1; spec 001, CA10).
        element: <GuestOnly />,
        children: [
          { path: "/", element: <LandingPage /> },
          {
            lazy: () => import("@/features/auth/components/AuthLayout").then((m) => ({ Component: m.AuthLayout })),
            children: [
              { path: "/entrar", lazy: () => import("@/pages/SignInPage").then((m) => ({ Component: m.SignInPage })) },
              { path: "/cadastro", lazy: () => import("@/pages/SignUpPage").then((m) => ({ Component: m.SignUpPage })) },
              {
                path: "/recuperar-senha",
                lazy: () => import("@/pages/ForgotPasswordPage").then((m) => ({ Component: m.ForgotPasswordPage })),
              },
              {
                // Para onde a API manda (302) quando o Google falha ou é cancelado.
                path: "/auth/erro",
                lazy: () => import("@/pages/AuthErrorPage").then((m) => ({ Component: m.AuthErrorPage })),
              },
            ],
          },
        ],
      },
      {
        // Spec 014 (RN10): as páginas legais abrem com OU sem sessão, sem guarda nenhuma. Só elas
        // aqui: o "*" (não encontrado) continua dentro do RequireAuth.
        children: [
          { path: "/privacidade", lazy: () => import("@/pages/PrivacyPage").then((m) => ({ Component: m.PrivacyPage })) },
          { path: "/termos", lazy: () => import("@/pages/TermsPage").then((m) => ({ Component: m.TermsPage })) },
        ],
      },
      {
        element: <RequireAuth />,
        children: [
          {
            // Privada: a volta do link de email (/auth/confirm) já deixou a sessão criada. Quem abre
            // esta rota direto, sem link, cai no login — e sem o cookie de recuperação a API recusa.
            lazy: () => import("@/features/auth/components/AuthLayout").then((m) => ({ Component: m.AuthLayout })),
            children: [
              {
                path: "/redefinir-senha",
                lazy: () => import("@/pages/ResetPasswordPage").then((m) => ({ Component: m.ResetPasswordPage })),
              },
            ],
          },
          {
            // Casca do app logado (spec 002, T10): navegação, tema e Sair. O "não encontrado" fica
            // dentro dela para o menu continuar à mão (e Contas/Categorias caem aqui até a T11/T12).
            lazy: () => import("@/features/app-shell/AppLayout").then((m) => ({ Component: m.AppLayout })),
            children: [
              { path: "/painel", lazy: () => import("@/pages/PanelPage").then((m) => ({ Component: m.PanelPage })) },
              { path: "/contas", lazy: () => import("@/pages/AccountsPage").then((m) => ({ Component: m.AccountsPage })) },
              {
                path: "/contas/nova",
                lazy: () => import("@/pages/AccountFormPage").then((m) => ({ Component: m.NewAccountPage })),
              },
              {
                path: "/contas/:id",
                lazy: () => import("@/pages/AccountFormPage").then((m) => ({ Component: m.EditAccountPage })),
              },
              {
                path: "/contas/:id/fatura",
                lazy: () => import("@/pages/InvoicePage").then((m) => ({ Component: m.InvoicePage })),
              },
              {
                path: "/categorias",
                lazy: () => import("@/pages/CategoriesPage").then((m) => ({ Component: m.CategoriesPage })),
              },
              {
                path: "/categorias/nova",
                lazy: () => import("@/pages/CategoryFormPage").then((m) => ({ Component: m.NewCategoryPage })),
              },
              {
                path: "/categorias/:id",
                lazy: () => import("@/pages/CategoryFormPage").then((m) => ({ Component: m.EditCategoryPage })),
              },
              { path: "/metas", lazy: () => import("@/pages/GoalsPage").then((m) => ({ Component: m.GoalsPage })) },
              {
                path: "/metas/nova",
                lazy: () => import("@/pages/GoalFormPage").then((m) => ({ Component: m.NewGoalPage })),
              },
              {
                path: "/metas/:id",
                lazy: () => import("@/pages/GoalDetailPage").then((m) => ({ Component: m.GoalDetailPage })),
              },
              {
                path: "/metas/:id/editar",
                lazy: () => import("@/pages/GoalFormPage").then((m) => ({ Component: m.EditGoalPage })),
              },
              {
                path: "/notificacoes",
                lazy: () => import("@/pages/RemindersPage").then((m) => ({ Component: m.RemindersPage })),
              },
              // Endereço da spec 018 (antes da spec 020): favoritos antigos continuam a funcionar.
              { path: "/lembretes", element: <Navigate to="/notificacoes" replace /> },
              {
                path: "/resumo/semana",
                lazy: () => import("@/pages/WeekSummaryPage").then((m) => ({ Component: m.WeekSummaryPage })),
              },
              {
                path: "/assinaturas",
                lazy: () => import("@/pages/SubscriptionsPage").then((m) => ({ Component: m.SubscriptionsPage })),
              },
              {
                path: "/limites",
                lazy: () => import("@/pages/LimitsPage").then((m) => ({ Component: m.LimitsPage })),
              },
              {
                path: "/contas-fixas",
                lazy: () => import("@/pages/FixedItemsPage").then((m) => ({ Component: m.FixedItemsPage })),
              },
              {
                path: "/contas-fixas/nova",
                lazy: () => import("@/pages/FixedItemFormPage").then((m) => ({ Component: m.NewFixedItemPage })),
              },
              {
                path: "/contas-fixas/:id",
                lazy: () => import("@/pages/FixedItemFormPage").then((m) => ({ Component: m.EditFixedItemPage })),
              },
              {
                path: "/simular",
                lazy: () => import("@/pages/SimulationPage").then((m) => ({ Component: m.SimulationPage })),
              },
              {
                path: "/transacoes",
                lazy: () => import("@/pages/TransactionsPage").then((m) => ({ Component: m.TransactionsPage })),
              },
              {
                path: "/transacoes/nova",
                lazy: () => import("@/pages/TransactionFormPage").then((m) => ({ Component: m.NewTransactionPage })),
              },
              {
                path: "/transacoes/importar",
                lazy: () => import("@/pages/ImportStatementPage").then((m) => ({ Component: m.ImportStatementPage })),
              },
              {
                path: "/transacoes/:id",
                lazy: () => import("@/pages/TransactionFormPage").then((m) => ({ Component: m.EditTransactionPage })),
              },
              { path: "/perfil", lazy: () => import("@/pages/ProfilePage").then((m) => ({ Component: m.ProfilePage })) },
              { path: "*", lazy: () => import("@/pages/NotFoundPage").then((m) => ({ Component: m.NotFoundPage })) },
            ],
          },
        ],
      },
    ],
  },
]);
