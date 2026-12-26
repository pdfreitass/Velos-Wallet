import { Radio } from "@base-ui/react/radio";
import { RadioGroup } from "@base-ui/react/radio-group";

type OptionPickerProps<T extends string> = {
  id: string;
  label: string;
  value: T;
  options: readonly { value: T; label: string }[];
  onChange: (value: T) => void;
  hint?: string;
  disabled?: boolean;
};

/** Duas opções como botões de rádio (as setas do teclado trocam, Base UI), no desenho do ClosingModePicker. */
export function OptionPicker<T extends string>({ id, label, value, options, onChange, hint, disabled }: OptionPickerProps<T>) {
  return (
    <div className="space-y-2">
      <span id={id} className="text-sm font-medium">
        {label}
      </span>
      <RadioGroup
        value={value}
        onValueChange={(next) => onChange(next as T)}
        disabled={disabled}
        aria-labelledby={id}
        aria-describedby={hint ? `${id}-ajuda` : undefined}
        className="grid grid-cols-2 gap-2"
      >
        {options.map((option) => (
          <Radio.Root
            key={option.value}
            value={option.value}
            className="flex min-h-11 items-center justify-center rounded-xl border border-input bg-card px-3 py-2 text-center text-sm font-medium outline-none hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50 data-checked:border-2 data-checked:border-ring data-checked:bg-muted data-checked:px-[11px] data-checked:py-[7px] data-disabled:cursor-default data-disabled:hover:bg-card data-disabled:not-data-checked:opacity-40"
          >
            {option.label}
          </Radio.Root>
        ))}
      </RadioGroup>
      {hint ? (
        <p id={`${id}-ajuda`} className="text-sm text-muted-foreground">
          {hint}
        </p>
      ) : null}
    </div>
  );
}
