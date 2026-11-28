import { NumberInput } from '@/components/common/NumberInput';

interface FilterNumberInputProps {
  value: string;
  onValueChange: (value: string) => void;
  placeholder: string;
  'aria-label'?: string;
  className?: string;
  step?: string;
}

export function FilterNumberInput({
  value,
  onValueChange,
  placeholder,
  'aria-label': ariaLabel,
  className = 'w-32',
  step = 'any',
}: FilterNumberInputProps) {
  return (
    <NumberInput
      min="0"
      step={step}
      value={value}
      onChange={(event) => onValueChange(event.target.value)}
      placeholder={placeholder}
      aria-label={ariaLabel || placeholder}
      className={`h-8 text-xs ${className}`}
    />
  );
}
