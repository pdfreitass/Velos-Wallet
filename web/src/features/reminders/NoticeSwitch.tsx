type NoticeSwitchProps = {
  id: string;
  label: string;
  description: string;
  checked: boolean;
  onChange: (checked: boolean) => void;
};

/**
 * Um aviso ligado ou desligado (spec 020). O trilho tem `shrink-0`: numa linha estreita (iPhone) ele
 * encolhia e a bolinha saía por cima do texto.
 */
export function NoticeSwitch({ id, label, description, checked, onChange }: NoticeSwitchProps) {
  return (
    <div className="flex items-center justify-between gap-4">
      <div className="min-w-0">
        <p id={`${id}-rotulo`} className="font-medium">
          {label}
        </p>
        <p id={`${id}-descricao`} className="text-sm text-muted-foreground">
          {description}
        </p>
      </div>
      <button
        type="button"
        role="switch"
        aria-checked={checked}
        aria-labelledby={`${id}-rotulo`}
        aria-describedby={`${id}-descricao`}
        onClick={() => onChange(!checked)}
        className="flex min-h-11 shrink-0 items-center rounded-full px-1 outline-none focus-visible:ring-3 focus-visible:ring-ring/50"
      >
        <span
          aria-hidden="true"
          className={`relative inline-flex h-7 w-12 shrink-0 items-center rounded-full transition-colors ${checked ? "bg-primary" : "bg-muted-foreground/30"}`}
        >
          <span
            className={`absolute left-0.5 size-6 rounded-full bg-background shadow transition-transform motion-reduce:transition-none ${checked ? "translate-x-5" : "translate-x-0"}`}
          />
        </span>
        <span className="sr-only">{checked ? "Ligado" : "Desligado"}</span>
      </button>
    </div>
  );
}
