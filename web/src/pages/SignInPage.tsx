import { useEffect, useState } from "react";
import { useLocation, useNavigate, useSearchParams } from "react-router";

import { SignInForm } from "@/features/auth/components/SignInForm";
import { getSafeRedirect } from "@/lib/utils/redirect";

export function SignInPage() {
  const [params] = useSearchParams();
  const location = useLocation();
  const navigate = useNavigate();
  // Spec 014: chegou aqui depois de encerrar a conta (estado da navegação, nunca da URL). O aviso
  // fica nesta visita; o estado sai do histórico para não voltar num F5.
  const [closed] = useState(() => (location.state as { accountClosed?: boolean } | null)?.accountClosed === true);
  useEffect(() => {
    if (closed) void navigate(`${location.pathname}${location.search}`, { replace: true, state: null });
  }, [closed, navigate, location.pathname, location.search]);

  return (
    <>
      <title>Entrar · Velos Wallet</title>
      {closed ? (
        <p role="status" className="mb-6 rounded-lg border border-border bg-secondary p-3 text-sm">
          Sua conta foi encerrada e os seus dados foram apagados.
        </p>
      ) : null}
      <SignInForm next={getSafeRedirect(params.get("next"))} />
    </>
  );
}
