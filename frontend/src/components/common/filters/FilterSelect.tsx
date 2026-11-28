import { X } from '@/components/ui/icons';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { cn } from 'cn';
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip';

export interface FilterOption {
  value: string;
  label: string;
}

interface FilterSelectProps {
  value: string;
  onValueChange: (value: string) => void;
  options: FilterOption[];
  placeholder?: string;
  className?: string;
  clearable?: boolean;
  width?: 'w-36' | 'w-40' | 'w-44' | 'w-48';
  'aria-label'?: string;
}

export function FilterSelect({
  value,
  onValueChange,
  options,
  placeholder = 'Select...',
  className,
  clearable = true,
  width = 'w-40',
  'aria-label': ariaLabel,
}: FilterSelectProps) {
  const clearValue = options[0]?.value;
  const canClear = clearable && Boolean(clearValue && value !== clearValue);

  return (
    <div className={cn('relative', width)}>
      <Select value={value} onValueChange={(next) => next && onValueChange(next)}>
        <SelectTrigger
          className={cn('h-8 w-full min-w-0 text-xs', className)}
          aria-label={ariaLabel || placeholder}
          title={options.find((option) => option.value === value)?.label}
        >
          <SelectValue className={cn('min-w-0', canClear && 'mr-6')} placeholder={placeholder}>
            {options.find((option) => option.value === value)?.label || placeholder}
          </SelectValue>
        </SelectTrigger>
        <SelectContent>
          {options.map((option) => (
            <SelectItem key={option.value} value={option.value} className="text-xs">
              {option.label}
            </SelectItem>
          ))}
        </SelectContent>
      </Select>
      {canClear && (
        <Tooltip>
          <TooltipTrigger
            render={
              <button
                type="button"
                aria-label={`Clear ${ariaLabel || placeholder}`}
                onPointerDown={(event) => event.stopPropagation()}
                onClick={(event) => {
                  event.stopPropagation();
                  onValueChange(clearValue!);
                }}
                className="absolute top-1/2 right-7 flex size-5 -translate-y-1/2 items-center justify-center rounded text-muted-foreground hover:bg-muted hover:text-foreground"
              >
                <X className="size-3.5" />
              </button>
            }
          />
          <TooltipContent>Clear {ariaLabel || placeholder}</TooltipContent>
        </Tooltip>
      )}
    </div>
  );
}
