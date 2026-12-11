import { Link } from "react-router";

import { LoadError } from "@/components/shared/LoadError";
import { Skeleton } from "@/components/ui/skeleton";
import { AccessKeysSection } from "@/features/access-keys/AccessKeysSection";
import { useCurrentUser } from "@/features/auth/api";
import { CloseAccountDialog } from "@/features/profile/CloseAccountDialog";
import { ExportData } from "@/features/profile/ExportData";
import { NameForm } from "@/features/profile/NameForm";
import { ROUTES } from "@/lib/auth/routes";

/** /perfil (spec 014): os direitos do titular que o app atende sozinho (LGPD art. 18). */
export function ProfilePage() {
  const me = useCurrentUser();

  return (
    <div className="mx-auto max-w-2xl space-y-6 lg:mx-0">
      <title>Meu perfil · Velos Wallet</title>
      <div className="space-y-2">
        <h1 className="text-3xl font-semibold tracking-tight">Meu perfil</h1>
        <p className="text-muted-foreground">
          Corrija seu nome, baixe tudo o que é seu, gerencie as chaves de acesso ou encerre a conta. Veja a{" "}
          <Link to={ROUTES.privacy} className="underline underline-offset-4">
            política de privacidade
          </Link>{" "}
          e os{" "}
          <Link to={ROUTES.terms} className="underline underline-offset-4">
            termos de uso
          </Link>
          .
        </p>
      </div>

      {me.isPending ? (
        <div className="space-y-4" aria-busy="true">
          <p role="status" className="sr-only">
            Carregando o perfil…
          </p>
          <Skeleton className="h-56 w-full rounded-xl" />
        </div>
      ) : me.isError ? (
        <LoadError
          title="Não foi possível carregar o perfil"
          message="Confira a conexão e tente de novo."
          onRetry={() => void me.refetch()}
          isRetrying={me.isFetching}
        />
      ) : (
        <NameForm name={me.data.name} email={me.data.email} />
      )}

      <ExportData />

      <AccessKeysSection />

      <section aria-labelledby="encerrar" className="space-y-3 rounded-xl border border-destructive/30 bg-card p-5">
        <div className="space-y-1">
          <h2 id="encerrar" className="text-lg font-semibold">
            Encerrar a conta
          </h2>
          <p className="text-sm text-muted-foreground">
            Apaga a sua conta e todos os seus dados do Velos. Pede a sua senha.
          </p>
        </div>
        <CloseAccountDialog />
      </section>
    </div>
  );
}
