import { useState } from "react";
import { LoaderCircle, Pause, Play, Trash2 } from "lucide-react";
import { useNavigate } from "react-router";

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
import { ROUTES } from "@/lib/auth/routes";

import { useDeleteFixedItem, usePauseFixedItem } from "./api";
import type { FixedItem } from "./types";

/** Pausar, retomar e excluir (RN10). Nenhum deles mexe em lançamento. */
export function ManageFixedItem({ item }: { item: FixedItem }) {
  const navigate = useNavigate();
  const pause = usePauseFixedItem(item.id);
  const Icon = item.isPaused ? Play : Pause;

  return (
    <div className="mt-6 space-y-3 border-t border-border pt-6">
      {pause.isError ? <FormAlert message={toErrorAlert(pause.error).message} /> : null}
      <Button
        type="button"
        variant="outline"
        className="h-11 w-full text-base"
        disabled={pause.isPending}
        aria-describedby="pausar-ajuda"
        onClick={() => pause.mutate(!item.isPaused, { onSuccess: () => navigate(ROUTES.fixedItems) })}
      >
        {pause.isPending ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : <Icon aria-hidden="true" />}
        {item.isPaused ? "Retomar" : "Pausar"}
      </Button>
      <p id="pausar-ajuda" className="text-sm text-muted-foreground">
        {item.isPaused
          ? "Volta a valer a partir do próximo vencimento."
          : "Sai das contas do mês, com o que estiver em aberto, até você retomar. Os lançamentos ficam."}
      </p>
      <DeleteFixedItemDialog item={item} />
    </div>
  );
}

function DeleteFixedItemDialog({ item }: { item: FixedItem }) {
  const navigate = useNavigate();
  const [open, setOpen] = useState(false);
  const remove = useDeleteFixedItem(item.id);

  function handleOpenChange(next: boolean) {
    // Com o pedido no ar, não fecha: o item pode já ter sido apagado e a navegação se perderia.
    if (!next && remove.isPending) return;
    setOpen(next);
    if (!next) remove.reset();
  }

  return (
    <AlertDialog open={open} onOpenChange={handleOpenChange}>
      <Button
        type="button"
        variant="ghost"
        onClick={() => setOpen(true)}
        className="h-11 w-full text-base text-destructive hover:bg-destructive/10 hover:text-destructive"
      >
        <Trash2 aria-hidden="true" />
        Excluir conta fixa
      </Button>

      <AlertDialogContent>
        <AlertDialogHeader>
          <AlertDialogTitle className="break-words">Excluir “{item.name}”?</AlertDialogTitle>
          <AlertDialogDescription>
            Os lançamentos já feitos continuam em Transações. Não dá para desfazer.
          </AlertDialogDescription>
        </AlertDialogHeader>

        {remove.isError ? <FormAlert message={toErrorAlert(remove.error).message} /> : null}

        <AlertDialogFooter>
          <Button
            variant="destructive"
            className="h-11 text-base"
            disabled={remove.isPending}
            onClick={() => remove.mutate(undefined, { onSuccess: () => navigate(ROUTES.fixedItems, { replace: true }) })}
          >
            {remove.isPending ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : null}
            {remove.isPending ? "Excluindo…" : "Excluir"}
          </Button>
          <AlertDialogCancel className="h-11 text-base" autoFocus disabled={remove.isPending}>
            Cancelar
          </AlertDialogCancel>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  );
}
