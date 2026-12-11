import { useState, type FormEvent } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { LoaderCircle, UserX } from "lucide-react";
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
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { useCaptcha } from "@/features/auth/captcha";
import { CaptchaWidget } from "@/features/auth/components/Captcha";
import { PasswordInput } from "@/features/auth/components/PasswordInput";
import { PrivacyMailLink } from "@/features/legal/PrivacyMailLink";
import { forgetThisDevice } from "@/features/reminders/api";
import { toErrorAlert } from "@/lib/api/errors";
import { ROUTES } from "@/lib/auth/routes";
import { CLOSE_ACCOUNT_WORD, confirmsClosing } from "@/lib/validations/profile";

import { useCloseAccount } from "./api";

/**
 * Encerrar a conta (spec 014, RN3 e RN4). Diz o que sai e o que fica ANTES de confirmar; pede a
 * senha (o servidor confere) e a palavra ENCERRAR (só experiência). "Cancelar" recebe o foco ao
 * abrir; Esc fecha (Base UI), menos enquanto o pedido está no ar: a conta pode já ter sido apagada.
 */
export function CloseAccountDialog() {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  const [password, setPassword] = useState("");
  const [typed, setTyped] = useState("");
  const close = useCloseAccount();
  const captcha = useCaptcha();
  const canClose = password.length > 0 && confirmsClosing(typed) && captcha.ready && !close.isPending;

  function handleOpenChange(next: boolean) {
    if (!next && close.isPending) return;
    setOpen(next);
    if (!next) {
      setPassword("");
      setTyped("");
      close.reset();
    }
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!canClose) return;
    close.mutate(
      { password, captchaToken: captcha.token },
      {
        onSuccess: () => {
          void forgetThisDevice();
          // No mesmo passo, antes de o React redesenhar: nada da sessão fica em memória, e o guarda
          // da rota já encontra /entrar (com o aviso), não o /perfil sem sessão.
          queryClient.clear();
          navigate(ROUTES.signIn, { replace: true, state: { accountClosed: true } });
        },
        onError: () => captcha.reset(),
      },
    );
  }

  return (
    <AlertDialog open={open} onOpenChange={handleOpenChange}>
      <Button
        type="button"
        variant="ghost"
        onClick={() => setOpen(true)}
        className="h-11 w-full text-base text-destructive hover:bg-destructive/10 hover:text-destructive sm:w-auto"
      >
        <UserX aria-hidden="true" />
        Encerrar minha conta
      </Button>

      <AlertDialogContent className="max-h-[90dvh] overflow-y-auto">
        <form onSubmit={submit} className="space-y-4" noValidate>
          <AlertDialogHeader className="text-left">
            <AlertDialogTitle>Encerrar sua conta?</AlertDialogTitle>
            <AlertDialogDescription render={<div />} className="space-y-3 text-sm">
              <p>
                <strong className="text-foreground">Sai na hora:</strong> seu perfil, contas, categorias, movimentações,
                metas, aportes, notificações, chaves de acesso, o registro de tentativas de senha e o seu login (inclusive o vínculo com o
                Google).
              </p>
              <p>
                <strong className="text-foreground">Fica por um tempo:</strong> as cópias de segurança cifradas, por até
                90 dias.
              </p>
              <p>Não dá para desfazer. Se quiser guardar seus dados, baixe-os antes.</p>
            </AlertDialogDescription>
          </AlertDialogHeader>

          <div className="space-y-2">
            <Label htmlFor="encerrar-senha">Sua senha</Label>
            <PasswordInput
              id="encerrar-senha"
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              autoComplete="current-password"
              aria-describedby="encerrar-senha-ajuda"
            />
            <p id="encerrar-senha-ajuda" className="text-sm text-muted-foreground">
              Entra só com o Google? Saia, use “Esqueci minha senha” com o seu email para criar uma senha e volte aqui. Se
              não der certo, escreva para <PrivacyMailLink /> e encerramos em até 15 dias.
            </p>
          </div>

          <div className="space-y-2">
            <Label htmlFor="encerrar-palavra">Digite {CLOSE_ACCOUNT_WORD} para confirmar</Label>
            <Input
              id="encerrar-palavra"
              value={typed}
              onChange={(event) => setTyped(event.target.value)}
              autoComplete="off"
              autoCapitalize="characters"
              className="h-11 text-base"
            />
          </div>

          <CaptchaWidget captcha={captcha} />

          {close.isError ? <FormAlert message={toErrorAlert(close.error).message} /> : null}

          <AlertDialogFooter>
            <Button type="submit" variant="destructive" className="h-11 text-base" disabled={!canClose}>
              {close.isPending ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : null}
              {close.isPending ? "Encerrando…" : "Encerrar e apagar meus dados"}
            </Button>
            <AlertDialogCancel className="h-11 text-base" autoFocus disabled={close.isPending}>
              Cancelar
            </AlertDialogCancel>
          </AlertDialogFooter>
        </form>
      </AlertDialogContent>
    </AlertDialog>
  );
}
