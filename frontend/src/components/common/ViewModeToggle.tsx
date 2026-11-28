import { Button } from '@/components/ui/button';
import type { ViewMode } from '@/store/types';
import type { IconComponent } from '@/components/ui/icons';

export interface ViewModeOption {
  value: ViewMode;
  label: string;
  icon: IconComponent;
}

interface ViewModeToggleProps {
  value: ViewMode;
  options: ViewModeOption[];
  onChange: (value: ViewMode) => void;
  className?: string;
}

export function ViewModeToggle({ value, options, onChange, className = '' }: ViewModeToggleProps) {
  return (
    <div
      className={`flex h-9 shrink-0 items-center rounded-lg border border-border bg-muted/40 p-0.5 ${className}`}
      role="group"
      aria-label="View mode"
    >
      {options.map(({ value: optionValue, label, icon: Icon }) => (
        <Button
          key={optionValue}
          type="button"
          variant={value === optionValue ? 'secondary' : 'ghost'}
          size="sm"
          onClick={() => onChange(optionValue)}
          className="h-7 cursor-pointer gap-1.5 text-xs font-medium"
          aria-pressed={value === optionValue}
          title={`${label} view`}
        >
          <Icon className="h-3.5 w-3.5" />
          <span>{label}</span>
        </Button>
      ))}
    </div>
  );
}
