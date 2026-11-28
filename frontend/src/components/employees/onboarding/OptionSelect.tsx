import { SearchSelect, type SearchSelectOption } from '@/components/common/SearchSelect';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { Label } from '@/components/ui/label';

export function OptionSelect({
  label,
  value,
  onChange,
  options,
  loadOptions,
  disabled,
  placeholder = 'Select an option',
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  loadOptions?: (search: string, signal?: AbortSignal) => Promise<SearchSelectOption[]>;
  options: { value: string; label: string; disabled?: boolean }[];
  disabled?: boolean;
  placeholder?: string;
}) {
  return (
    <div className="flex min-w-0 flex-col gap-1.5">
      <Label className="text-xs leading-4">{label}</Label>
      {loadOptions ? (
        <SearchSelect
          value={value || null}
          onValueChange={(next) => onChange(next ?? '')}
          loadOptions={loadOptions}
          initialOption={options.find((option) => option.value === value)}
          disabled={disabled}
          placeholder={placeholder}
          aria-label={label}
        />
      ) : (
        <Select
          value={value || null}
          onValueChange={(next) => onChange(next ?? '')}
          disabled={disabled}
        >
          <SelectTrigger className="w-full" aria-label={label}>
            <SelectValue placeholder={placeholder}>
              {options.find((option) => option.value === value)?.label}
            </SelectValue>
          </SelectTrigger>
          <SelectContent>
            {options.map((option) => (
              <SelectItem key={option.value} value={option.value} disabled={option.disabled}>
                {option.label}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      )}
    </div>
  );
}
