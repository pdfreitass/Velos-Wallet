import { useState, type FormEvent } from "react";
import { KeyRound, LoaderCircle } from "lucide-react";

import { FormAlert } from "@/components/shared/FormAlert";
import { FormField } from "@/components/shared/FormField";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { useCaptcha } from "@/features/auth/captcha";
import { CaptchaWidget } from "@/features/auth/components/Captcha";
import { PasswordInput } from "@/features/auth/components/PasswordInput";
import { toErrorAlert } from "@/lib/api/errors";
import {
  ACCESS_KEY_NAME_MAX,
  createAccessKeySchema,
  DEFAULT_ACCESS_KEY_VALIDITY,
  type AccessKeyValidity,
} from "@/lib/validations/access-keys";

import { useCreateAccessKey, type CreatedAccessKey } from "./api";
import { NewAccessKeyReveal } from "./NewAccessKeyReveal";
import { ValidityPicker } from "./ValidityPicker";

type FieldErrors = Partial<Record<"name" | "expiresInDays" | "password", string>>;

/**
 * Gerar uma chave (spec 022, RN1 a RN3 e RN8). Pede a senha (o servidor confere, como no
 * encerramento da conta) e depois mostra a chave UMA vez. Com a chave na tela, só "Já guardei"
 * fecha (nem clique fora, nem Esc): perder a tela antes de copiar obriga a gerar outra. Enquanto o
 * pedido está no ar, nada fecha.
 */
export function CreateAccessKeyDialog({ disabled }: { disabled: boolean }) {
  const [open, setOpen] = useState(false);
  const [name, setName] = useState("");
  const [days, setDays] = useState<AccessKeyValidity>(DEFAULT_ACCESS_KEY_VALIDITY);
  const [password, setPassword] = useState("");
  const [errors, setErrors] = useState<FieldErrors>({});
  const [created, setCreated] = useState<CreatedAccessKey | null>(null);
  const create = useCreateAccessKey();
  const captcha = useCaptcha();

  /** Fecha e esquece tudo, inclusive a chave em claro. */
  function close() {
    setOpen(false);
    setCreated(null);
    setName("");
    setDays(DEFAULT_ACCESS_KEY_VALIDITY);
    setPassword("");
    setErrors({});
    create.reset();
  }

  function handleOpenChange(next: boolean) {
    if (next) setOpen(true);
    else if (!create.isPending && !created) close();
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (create.isPending || !captcha.ready) return;
    const parsed = createAccessKeySchema.safeParse({ name, expiresInDays: days, password });
    if (!parsed.success) {
      setErrors(Object.fromEntries(parsed.error.issues.map((issue) => [issue.path[0], issue.message])));
      return;
    }
    setErrors({});
    create.mutate(
      { name: parsed.data.name, expiresInDays: days, password, captchaToken: captcha.token },
      {
        onSuccess: (key) => {
          setPassword("");
          setCreated(key);
        },
        onError: () => captcha.reset(),
      },
    );
  }

  return (
    <Dialog open={open} onOpenChange={handleOpenChange} disablePointerDismissal>
      <Button type="button" className="h-11 w-full text-base sm:w-auto" disabled={disabled} onClick={() => setOpen(true)}>
        <KeyRound aria-hidden="true" />
        Gerar chave de acesso
      </Button>

      <DialogContent>
        {created ? (
          <NewAccessKeyReveal created={created} onDone={close} />
        ) : (
          <form onSubmit={submit} className="space-y-4" noValidate>
            <DialogHeader>
              <DialogTitle>Gerar chave de acesso</DialogTitle>
              <DialogDescription>
                Quem tiver a chave lê suas contas, categorias, painel e movimentações e lança movimentações novas. Não
                edita nem apaga nada, e não mexe no perfil, nas metas nem nas chaves.
              </DialogDescription>
            </DialogHeader>

            <FormField id="chave-nome" label="Nome" error={errors.name}>
              {(control) => (
                <Input
                  {...control}
                  value={name}
                  onChange={(event) => setName(event.target.value)}
                  maxLength={ACCESS_KEY_NAME_MAX}
                  placeholder="Ex.: Assistente no Telegram"
                  autoComplete="off"
                  className="h-11 text-base"
                />
              )}
            </FormField>

            <ValidityPicker value={days} onChange={setDays} error={errors.expiresInDays} />

            <FormField id="chave-senha" label="Sua senha" error={errors.password}>
              {(control) => (
                <PasswordInput
                  {...control}
                  value={password}
                  onChange={(event) => setPassword(event.target.value)}
                  autoComplete="current-password"
                />
              )}
            </FormField>

            <CaptchaWidget captcha={captcha} />

            {create.isError ? <FormAlert message={toErrorAlert(create.error).message} /> : null}

            <DialogFooter>
              <Button type="submit" className="h-11 text-base" disabled={create.isPending || !captcha.ready}>
                {create.isPending ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : null}
                {create.isPending ? "Gerando…" : "Gerar chave"}
              </Button>
              <Button type="button" variant="outline" className="h-11 text-base" disabled={create.isPending} onClick={close}>
                Cancelar
              </Button>
            </DialogFooter>
          </form>
        )}
      </DialogContent>
    </Dialog>
  );
}
