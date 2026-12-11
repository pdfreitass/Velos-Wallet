import { useState } from "react";
import { LoaderCircle, LogOut } from "lucide-react";
import { useNavigate } from "react-router";

import { Button } from "@/components/ui/button";
import { useSignOut } from "@/features/auth/api";
import { releaseThisDevice } from "@/features/reminders/api";
import { ROUTES } from "@/lib/auth/routes";

/** `iconOnly`: cabeçalho do celular (só o ícone, com rótulo acessível). Sem ele: menu lateral. */
export function SignOutButton({ iconOnly = false }: { iconOnly?: boolean }) {
  const navigate = useNavigate();
  const signOut = useSignOut();
  const [releasing, setReleasing] = useState(false);
  const busy = releasing || signOut.isPending;

  async function handleSignOut() {
    // Antes de encerrar a sessão (o servidor ainda sabe quem é): o aparelho deixa de receber os
    // lembretes desta conta (spec 018, RN7).
    setReleasing(true);
    await releaseThisDevice();
    signOut.mutate(undefined, { onSettled: () => navigate(ROUTES.signIn, { replace: true }) });
  }

  const icon = busy ? (
    <LoaderCircle className="animate-spin" aria-hidden="true" />
  ) : (
    <LogOut aria-hidden="true" />
  );

  if (iconOnly) {
    return (
      <Button variant="ghost" size="icon" onClick={() => void handleSignOut()} disabled={busy} aria-label="Sair">
        {icon}
      </Button>
    );
  }

  return (
    <Button
      variant="ghost"
      onClick={() => void handleSignOut()}
      disabled={busy}
      className="w-full justify-start gap-3 px-3 text-base font-medium text-muted-foreground hover:text-foreground [&_svg:not([class*='size-'])]:size-5"
    >
      {icon}
      Sair
    </Button>
  );
}
