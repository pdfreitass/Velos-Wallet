import { useRef, useState, type RefObject } from "react";
import { LoaderCircle } from "lucide-react";

import { FormAlert } from "@/components/shared/FormAlert";
import {
  AlertDialog,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from "@/components/ui/alert-dialog";
import { Button } from "@/components/ui/button";
import { toErrorAlert } from "@/lib/api/errors";

import { useRevokeAccessKey, type AccessKey } from "./api";

type RevokeAccessKeyDialogProps = {
  accessKey: AccessKey;
  /** Anuncia o resultado na seção: a linha (e este diálogo) somem quando a lista recarrega. */
  onRevoked: (name: string) => void;
  /** Onde o foco cai depois de revogar, já que o botão "Revogar" deixa de existir. */
  focusAfterRevoke: RefObject<HTMLElement | null>;
};

/** Revogar (spec 022, RN12): confirma antes, porque o assistente perde o acesso na hora. */
export function RevokeAccessKeyDialog({ accessKey, onRevoked, focusAfterRevoke }: RevokeAccessKeyDialogProps) {
  const [open, setOpen] = useState(false);
  const revoked = useRef(false);
  const revoke = useRevokeAccessKey();

  function confirm() {
    revoke.mutate(accessKey.id, {
      onSuccess: () => {
        revoked.current = true;
        setOpen(false);
        onRevoked(accessKey.name);
      },
    });
  }

  function handleOpenChange(next: boolean) {
    if (!next && revoke.isPending) return;
    setOpen(next);
    if (!next) revoke.reset();
  }

  return (
    <AlertDialog open={open} onOpenChange={handleOpenChange}>
      <Button
        type="button"
        variant="ghost"
        onClick={() => setOpen(true)}
        className="h-11 text-destructive hover:bg-destructive/10 hover:text-destructive"
        aria-label={`Revogar a chave ${accessKey.name}`}
      >
        Revogar
      </Button>

      <AlertDialogContent finalFocus={() => (revoked.current ? focusAfterRevoke.current : true)}>
        <AlertDialogHeader className="text-left">
          <AlertDialogTitle>Revogar a chave “{accessKey.name}”?</AlertDialogTitle>
          <AlertDialogDescription>
            Quem usa a chave terminada em {accessKey.lastFour} perde o acesso na hora. Não dá para desfazer: para voltar,
            gere outra chave.
          </AlertDialogDescription>
        </AlertDialogHeader>

        {revoke.isError ? <FormAlert message={toErrorAlert(revoke.error).message} /> : null}

        <AlertDialogFooter>
          <Button
            type="button"
            variant="destructive"
            className="h-11 text-base"
            disabled={revoke.isPending}
            onClick={confirm}
          >
            {revoke.isPending ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : null}
            {revoke.isPending ? "Revogando…" : "Revogar chave"}
          </Button>
          <AlertDialogCancel className="h-11 text-base" autoFocus disabled={revoke.isPending}>
            Cancelar
          </AlertDialogCancel>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  );
}
