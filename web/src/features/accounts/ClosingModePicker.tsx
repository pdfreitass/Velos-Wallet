import { Radio } from "@base-ui/react/radio";
import { RadioGroup } from "@base-ui/react/radio-group";

import { CLOSING_MODES, type ClosingMode } from "@/lib/validations/accounts";

const LABELS: Record<ClosingMode, string> = {
  day: "Num dia do mês",
  beforeDue: "Dias antes do vencimento",
};

/**
 * Spec 026, RN1: como a fatura fecha. Dois botões de rádio (as setas do teclado trocam, Base UI),
 * no mesmo desenho do seletor de validade da chave.
 */
export function ClosingModePicker({ value, onChange }: { value: ClosingMode; onChange: (mode: ClosingMode) => void }) {
  return (
    <div className="space-y-2">
      <span id="fechamento-modo" className="text-sm font-medium">
        Como a fatura fecha
      </span>
      <RadioGroup
        value={value}
        onValueChange={(next) => onChange(next as ClosingMode)}
        aria-labelledby="fechamento-modo"
        aria-describedby="fechamento-modo-ajuda"
        className="grid grid-cols-2 gap-2"
      >
        {CLOSING_MODES.map((mode) => (
          <Radio.Root
            key={mode}
            value={mode}
            className="flex min-h-11 items-center justify-center rounded-xl border border-input bg-card px-3 py-2 text-center text-sm font-medium outline-none hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50 data-checked:border-2 data-checked:border-ring data-checked:bg-muted data-checked:px-[11px] data-checked:py-[7px]"
          >
            {LABELS[mode]}
          </Radio.Root>
        ))}
      </RadioGroup>
      <p id="fechamento-modo-ajuda" className="text-sm text-muted-foreground">
        Alguns bancos fecham sempre o mesmo número de dias antes do vencimento; aí o dia do fechamento
        muda nos meses curtos.
      </p>
    </div>
  );
}
