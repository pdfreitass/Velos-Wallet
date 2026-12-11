import { Radio } from "@base-ui/react/radio";
import { RadioGroup } from "@base-ui/react/radio-group";

import { ACCESS_KEY_VALIDITY_DAYS, validityLabel, type AccessKeyValidity } from "@/lib/validations/access-keys";

type ValidityPickerProps = {
  value: AccessKeyValidity;
  onChange: (days: AccessKeyValidity) => void;
  error?: string;
};

/** Validade da chave (spec 022, RN3): três botões de rádio; as setas do teclado trocam (Base UI). */
export function ValidityPicker({ value, onChange, error }: ValidityPickerProps) {
  return (
    <div className="space-y-2">
      <span id="chave-validade" className="text-sm font-medium">
        Vale por
      </span>
      <RadioGroup
        value={value}
        onValueChange={(next) => onChange(next as AccessKeyValidity)}
        aria-labelledby="chave-validade"
        aria-describedby={error ? "chave-validade-erro chave-validade-ajuda" : "chave-validade-ajuda"}
        aria-invalid={Boolean(error)}
        className="grid grid-cols-3 gap-2"
      >
        {ACCESS_KEY_VALIDITY_DAYS.map((days) => (
          <Radio.Root
            key={days}
            value={days}
            className="flex min-h-11 items-center justify-center rounded-xl border border-input bg-card px-3 text-sm font-medium outline-none hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50 data-checked:border-2 data-checked:border-ring data-checked:bg-muted data-checked:px-[11px]"
          >
            {validityLabel(days)}
          </Radio.Root>
        ))}
      </RadioGroup>
      {error ? (
        <p id="chave-validade-erro" role="alert" className="text-sm text-destructive">
          {error}
        </p>
      ) : null}
      <p id="chave-validade-ajuda" className="text-sm text-muted-foreground">
        Depois disso a chave para de funcionar sozinha. Prefira o prazo mais curto que servir.
      </p>
    </div>
  );
}
