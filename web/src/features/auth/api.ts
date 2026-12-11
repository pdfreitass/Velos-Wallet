import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { api, isUnauthenticated } from "@/lib/api/client";
import type {
  ForgotPasswordInput,
  ResetPasswordInput,
  SignInInput,
  SignUpInput,
} from "@/lib/validations/auth";

export type CurrentUser = {
  name: string;
  email: string | null;
};

const meKey = ["me"] as const;

/** Token do CAPTCHA (spec 021), quando ligado. A API repassa ao Supabase. */
type WithCaptcha<T> = T & { captchaToken?: string | null };

/** Usuário logado. 401 = sem sessão (quem decide é a API; o front só reage). */
export function useCurrentUser() {
  return useQuery({
    queryKey: meKey,
    queryFn: ({ signal }) => api<CurrentUser>("/api/me", { signal }),
    retry: false,
    staleTime: 5 * 60_000,
  });
}

export function useSignIn() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (input: WithCaptcha<SignInInput>) => api("/api/auth/sign-in", { method: "POST", body: input }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: meKey }),
  });
}

export function useSignUp() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (input: WithCaptcha<SignUpInput>) => api("/api/auth/sign-up", { method: "POST", body: input }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: meKey }),
  });
}

/**
 * Depois do cadastro a API responde 201 nos dois casos (spec 013): com sessão (confirmação
 * desligada, ex.: dev) ou pendente de confirmação — o cookie httpOnly decide, e o JavaScript não
 * o vê. Só o /api/me distingue: 401 aqui é conta aguardando confirmação, não um erro de tela.
 */
export async function fetchCurrentUser(): Promise<CurrentUser | "unauthenticated"> {
  try {
    return await api<CurrentUser>("/api/me");
  } catch (error) {
    if (isUnauthenticated(error)) return "unauthenticated";
    throw error;
  }
}

/**
 * Reenvia o email de confirmação de cadastro (spec 013, RN4). Resposta NEUTRA: 202 tanto para
 * cadastro pendente quanto para email sem cadastro — o front não distingue de propósito.
 */
export function useResendSignUpConfirmation() {
  return useMutation({
    mutationFn: (input: WithCaptcha<{ email: string }>) =>
      api("/api/auth/sign-up/resend", { method: "POST", body: input }),
  });
}

/**
 * "Esqueci minha senha" (RN6). A API responde 202 tanto para email com conta quanto sem (RN4),
 * então a tela mostra o mesmo texto nos dois casos — não há o que o front possa distinguir.
 */
export function useRequestPasswordReset() {
  return useMutation({
    mutationFn: (input: WithCaptcha<ForgotPasswordInput>) =>
      api("/api/auth/password-reset", { method: "POST", body: input }),
  });
}

/** Senha nova. Só passa com o cookie de recuperação que a volta do email deixou (CA7). */
export function useChangePassword() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (input: ResetPasswordInput) => api("/api/auth/password", { method: "PUT", body: input }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: meKey }),
  });
}

export function useSignOut() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => api("/api/auth/sign-out", { method: "POST" }),
    // CA11: nada da sessão anterior fica em memória (o "voltar" do navegador pede login de novo).
    onSettled: () => queryClient.clear(),
  });
}
