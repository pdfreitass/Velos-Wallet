import { useRef, useState } from "react";

import { LoadError } from "@/components/shared/LoadError";
import { Skeleton } from "@/components/ui/skeleton";
import { MAX_ACTIVE_ACCESS_KEYS } from "@/lib/validations/access-keys";

import { AccessKeyRow } from "./AccessKeyRow";
import { useAccessKeys } from "./api";
import { CreateAccessKeyDialog } from "./CreateAccessKeyDialog";

/**
 * Chaves de acesso pessoais (spec 022): para um assistente seu (no Telegram, por exemplo) usar a
 * API em seu nome. Gerar e revogar só daqui, com a sessão do navegador.
 */
export function AccessKeysSection() {
  const keys = useAccessKeys();
  const heading = useRef<HTMLHeadingElement>(null);
  const [announcement, setAnnouncement] = useState("");
  const activeCount = keys.data?.filter((key) => key.status === "active").length ?? 0;
  const atLimit = activeCount >= MAX_ACTIVE_ACCESS_KEYS;

  return (
    <section aria-labelledby="chaves" className="space-y-4 rounded-xl border border-border bg-card p-5">
      <div className="space-y-1">
        <h2 id="chaves" ref={heading} tabIndex={-1} className="text-lg font-semibold outline-none">
          Chaves de acesso
        </h2>
        <p className="text-sm text-muted-foreground">
          Uma chave deixa um assistente seu, sem a sua senha, ler as contas, as categorias, o painel e as movimentações
          e lançar movimentações novas em seu nome. Editar e apagar continuam só com você, no app.
        </p>
        <p className="text-sm text-muted-foreground">
          Sair de todos os aparelhos ou trocar a senha <strong className="text-foreground">não</strong> desliga as
          chaves: para isso, revogue aqui.
        </p>
      </div>

      {keys.isPending ? (
        <div aria-busy="true">
          <p role="status" className="sr-only">
            Carregando as chaves…
          </p>
          <Skeleton className="h-20 w-full rounded-lg" />
        </div>
      ) : keys.isError ? (
        <LoadError
          title="Não foi possível carregar as chaves"
          message="Confira a conexão e tente de novo."
          onRetry={() => void keys.refetch()}
          isRetrying={keys.isFetching}
        />
      ) : keys.data.length === 0 ? (
        <p className="text-sm text-muted-foreground">Você ainda não gerou nenhuma chave.</p>
      ) : (
        <ul className="divide-y divide-border">
          {keys.data.map((key) => (
            <AccessKeyRow
              key={key.id}
              accessKey={key}
              onRevoked={(name) => setAnnouncement(`Chave “${name}” revogada.`)}
              focusAfterRevoke={heading}
            />
          ))}
        </ul>
      )}

      <p role="status" className="sr-only">
        {announcement}
      </p>

      <div className="space-y-2">
        <CreateAccessKeyDialog disabled={keys.isPending || atLimit} />
        {atLimit ? (
          <p className="text-sm text-muted-foreground">
            Você tem {MAX_ACTIVE_ACCESS_KEYS} chaves ativas, o máximo. Revogue uma que não usa para gerar outra.
          </p>
        ) : null}
      </div>
    </section>
  );
}
