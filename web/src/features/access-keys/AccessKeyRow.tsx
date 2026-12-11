import type { RefObject } from "react";

import { cn } from "@/lib/utils";
import { formatDate } from "@/lib/utils/date";
import { accessKeyStatusLabel } from "@/lib/validations/access-keys";

import type { AccessKey } from "./api";
import { RevokeAccessKeyDialog } from "./RevokeAccessKeyDialog";

/** Uma chave da lista: nome, final, situação em texto e datas. Só a ativa pode ser revogada. */
type AccessKeyRowProps = {
  accessKey: AccessKey;
  onRevoked: (name: string) => void;
  focusAfterRevoke: RefObject<HTMLElement | null>;
};

export function AccessKeyRow({ accessKey, onRevoked, focusAfterRevoke }: AccessKeyRowProps) {
  const active = accessKey.status === "active";
  return (
    <li className="flex flex-col gap-3 py-4 first:pt-0 last:pb-0 sm:flex-row sm:items-center sm:justify-between">
      <div className="min-w-0 space-y-1">
        <div className="flex flex-wrap items-center gap-2">
          <span className="truncate font-medium">{accessKey.name}</span>
          <span
            className={cn(
              "rounded-full border px-2 py-0.5 text-xs font-medium",
              // Verde e vermelho são do dinheiro: a situação usa o contraste e a palavra.
              active ? "border-foreground/40 bg-background text-foreground" : "border-border bg-muted text-muted-foreground",
            )}
          >
            {accessKeyStatusLabel(accessKey.status)}
          </span>
        </div>
        <p className="text-sm text-muted-foreground">
          Termina em <span className="font-mono">{accessKey.lastFour}</span> · criada em {formatDate(accessKey.createdAt)}
        </p>
        <p className="text-sm text-muted-foreground">
          {accessKey.revokedAt
            ? `Revogada em ${formatDate(accessKey.revokedAt)}`
            : `${active ? "Vale até" : "Venceu em"} ${formatDate(accessKey.expiresAt)}`}
          {" · "}
          {accessKey.lastUsedAt ? `último uso em ${formatDate(accessKey.lastUsedAt)}` : "nunca usada"}
        </p>
      </div>
      {active ? (
        <RevokeAccessKeyDialog accessKey={accessKey} onRevoked={onRevoked} focusAfterRevoke={focusAfterRevoke} />
      ) : null}
    </li>
  );
}
