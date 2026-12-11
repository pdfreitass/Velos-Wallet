import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import type { Category } from "@/features/categories/types";

type ImportCategorySelectProps = {
  type: "expense" | "income";
  categories: Category[];
  value: string | null;
  onChange: (categoryId: string | null) => void;
  invalid: boolean;
};

/** Categoria de um movimento na revisão: só as do mesmo tipo (RN3, FK do banco). */
export function ImportCategorySelect({
  type,
  categories,
  value,
  onChange,
  invalid,
}: ImportCategorySelectProps) {
  const options = categories.filter((category) => category.type === type);
  const byId = new Map(options.map((category) => [category.id, category]));

  return (
    <Select
      value={value}
      onValueChange={(next) => onChange(typeof next === "string" ? next : null)}
    >
      <SelectTrigger
        aria-label="Categoria"
        aria-invalid={invalid}
        className="h-11 w-full"
      >
        <SelectValue placeholder="Escolha a categoria">
          {(selected: string | null) =>
            (selected ? byId.get(selected)?.name : null) ??
            "Escolha a categoria"
          }
        </SelectValue>
      </SelectTrigger>
      <SelectContent>
        {options.map((category) => (
          <SelectItem key={category.id} value={category.id}>
            {category.name}
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  );
}
