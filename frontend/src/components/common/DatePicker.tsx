import * as React from 'react';
import { format, isValid } from 'date-fns';
import { Calendar as CalendarIcon, X } from '@/components/ui/icons';
import { cn } from 'cn';
import { Calendar } from '@/components/ui/calendar';
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover';

export interface DatePickerProps {
  value: string | null;
  onChange: (value: string | null) => void;
  placeholder?: string;
  disabled?: boolean;
  clearable?: boolean;
  className?: string;
  id?: string;
  captionLayout?: 'label' | 'dropdown';
  fromYear?: number;
  toYear?: number;
  minDate?: string;
  maxDate?: string;
}

const parseDate = (value: string | null | undefined) => {
  if (!value) return undefined;
  const [year, month, day] = value.slice(0, 10).split('-').map(Number);
  if (!year || !month || !day) return undefined;
  const date = new Date(year, month - 1, day);
  return isValid(date) &&
    date.getFullYear() === year &&
    date.getMonth() === month - 1 &&
    date.getDate() === day
    ? date
    : undefined;
};

export const DatePicker: React.FC<DatePickerProps> = ({
  value,
  onChange,
  placeholder = 'Pick a date',
  disabled = false,
  clearable = true,
  className,
  id,
  captionLayout = 'dropdown',
  fromYear = 1940,
  toYear = new Date().getFullYear() + 5,
  minDate,
  maxDate,
}) => {
  const [open, setOpen] = React.useState(false);
  const parsedDate = React.useMemo(() => parseDate(value), [value]);
  const parsedMinDate = React.useMemo(() => parseDate(minDate), [minDate]);
  const parsedMaxDate = React.useMemo(() => parseDate(maxDate), [maxDate]);

  const handleSelect = (date: Date | undefined) => {
    if (date && isValid(date)) {
      onChange(format(date, 'yyyy-MM-dd'));
    } else {
      onChange(null);
    }
    setOpen(false);
  };

  const handleClear = () => {
    onChange(null);
  };

  return (
    <Popover open={open} onOpenChange={setOpen}>
      <div className="relative flex min-w-0 items-center">
        <PopoverTrigger
          id={id}
          disabled={disabled}
          className={cn(
            'flex h-8 min-w-0 flex-1 cursor-pointer items-center justify-between gap-2 rounded-lg border border-input bg-card px-3 py-1 text-left text-xs text-foreground shadow-2xs transition-colors select-none hover:bg-accent/40 focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none disabled:cursor-not-allowed disabled:opacity-50',
            clearable && parsedDate && !disabled && 'pr-9',
            !parsedDate && 'text-muted-foreground',
            className,
          )}
        >
          <span className="flex min-w-0 flex-1 items-center gap-2">
            <CalendarIcon className="h-3.5 w-3.5 shrink-0 text-muted-foreground" />
            <span className="truncate">{parsedDate ? format(parsedDate, 'PP') : placeholder}</span>
          </span>
        </PopoverTrigger>
        {clearable && parsedDate && !disabled && (
          <button
            type="button"
            onClick={handleClear}
            className="absolute right-1.5 flex size-6 cursor-pointer items-center justify-center rounded-md text-muted-foreground transition-colors hover:bg-muted hover:text-foreground"
            title="Clear date"
            aria-label="Clear date"
          >
            <X className="h-3.5 w-3.5" />
          </button>
        )}
      </div>

      <PopoverContent
        align="start"
        sideOffset={4}
        className="w-auto overflow-visible rounded-xl border border-border bg-popover p-0 shadow-lg"
      >
        <Calendar
          mode="single"
          selected={parsedDate}
          onSelect={handleSelect}
          defaultMonth={parsedDate || new Date()}
          captionLayout={captionLayout}
          startMonth={new Date(fromYear, 0)}
          endMonth={new Date(toYear, 11)}
          disabled={[
            ...(parsedMinDate ? [{ before: parsedMinDate }] : []),
            ...(parsedMaxDate ? [{ after: parsedMaxDate }] : []),
          ]}
          autoFocus
        />
      </PopoverContent>
    </Popover>
  );
};
