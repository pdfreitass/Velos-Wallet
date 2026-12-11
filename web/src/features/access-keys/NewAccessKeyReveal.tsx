import { useRef, useState } from "react";
import { Check, Copy, TriangleAlert } from "lucide-react";

import { Button } from "@/components/ui/button";
import { DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { formatDate } from "@/lib/utils/date";

import type { CreatedAccessKey } from "./api";

/**
 * A chave em claro, mostrada uma única vez (spec 022, RN1). Copiar usa a área de transferência;
 * se o navegador negar, o campo fica selecionado para a pessoa copiar à mão.
 */
export function NewAccessKeyReveal({ created, onDone }: { created: CreatedAccessKey; onDone: () => void }) {
  const input = useRef<HTMLInputElement>(null);
  const [copy, setCopy] = useState<"idle" | "copied" | "manual">("idle");

  async function copyToken() {
    try {
      await navigator.clipboard.writeText(created.token);
      setCopy("copied");
    } catch {
      input.current?.select();
      setCopy("manual");
    }
  }

  return (
    <div className="space-y-4">
      <DialogHeader>
        <DialogTitle>Chave “{created.name}” gerada</DialogTitle>
        <DialogDescription>Vale até {formatDate(created.expiresAt)}.</DialogDescription>
      </DialogHeader>

      <div className="flex gap-3 rounded-lg border border-destructive/40 bg-destructive/8 p-3 text-sm">
        <TriangleAlert className="mt-0.5 size-4 shrink-0 text-destructive" aria-hidden="true" />
        <p>
          <strong>Guarde agora: ela não aparece de novo.</strong> Trate como uma senha: não cole em conversa, print ou
          repositório.
        </p>
      </div>

      <div className="space-y-2">
        <Label htmlFor="chave-gerada">Sua chave</Label>
        <div className="flex gap-2">
          <Input
            id="chave-gerada"
            ref={input}
            value={created.token}
            readOnly
            onFocus={(event) => event.currentTarget.select()}
            spellCheck={false}
            autoComplete="off"
            className="h-11 font-mono text-sm"
          />
          <Button type="button" variant="outline" className="h-11 shrink-0" onClick={() => void copyToken()}>
            {copy === "copied" ? <Check aria-hidden="true" /> : <Copy aria-hidden="true" />}
            Copiar
          </Button>
        </div>
        <p role="status" className="text-sm text-muted-foreground">
          {copy === "copied" ? "Chave copiada." : copy === "manual" ? "Não foi possível copiar automaticamente: a chave está selecionada, copie com Ctrl+C." : ""}
        </p>
        <p className="text-sm text-muted-foreground">
          O assistente envia a chave no cabeçalho <code className="font-mono">Authorization: Bearer …</code>.
        </p>
      </div>

      <DialogFooter>
        <Button type="button" className="h-11 text-base" onClick={onDone}>
          Já guardei
        </Button>
      </DialogFooter>
    </div>
  );
}
