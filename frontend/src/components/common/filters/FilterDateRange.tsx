import * as React from 'react';
import { format, isValid } from 'date-fns';
import { CalendarDays, X } from '@/components/ui/icons';
import { Calendar } from '@/components/ui/calendar';
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover';
import { cn } from 'cn';

interface FilterDateRangeProps {
  dateFrom: string | null;
  dateTo: string | null;
  onChange: (dateFrom: string | null, dateTo: string | null) => void;
  className?: string;
  placeholder?: string;
}

function parseDate(value: string | null): Date | undefined {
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
}

function toIsoDate(date: Date | undefined): string | null {
  return date ? format(date, 'yyyy-MM-dd') : null;
}

interface DateFilterFieldProps {
  label: 'From' | 'To';
  value: Date | undefined;
  placeholder: string;
  disabled?: React.ComponentProps<typeof Calendar>['disabled'];
  onSelect: (date: Date | undefined) => void;
  onClear: () => void;
}

function DateFilterField({
  label,
  value,
  placeholder,
  disabled,
  onSelect,
  onClear,
}: DateFilterFieldProps) {
  const [open, setOpen] = React.useState(false);

  return (
    <Popover open={open} onOpenChange={setOpen}>
      <div className="relative">
        <PopoverTrigger
          aria-label={`${label} date${value ? `: ${format(value, 'PP')}` : ''}`}
          className={cn(
            'flex h-8 min-w-[128px] items-center gap-2 rounded-lg border border-input bg-card px-2.5 text-left text-xs text-foreground transition-colors hover:bg-accent/40 focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none',
            !value && 'text-muted-foreground',
            value && 'pr-8',
          )}
        >
          <CalendarDays className="size-3.5 shrink-0" />
          <span className="flex min-w-0 items-baseline gap-1.5">
            <span className="font-medium text-foreground">{label}</span>
            <span className="truncate">{value ? format(value, 'MMM d, yyyy') : placeholder}</span>
          </span>
        </PopoverTrigger>
        {value && (
          <button
            type="button"
            aria-label={`Clear ${label.toLowerCase()} date`}
            onClick={(event) => {
              event.stopPropagation();
              onClear();
            }}
            className="absolute top-1/2 right-1.5 flex size-5 -translate-y-1/2 items-center justify-center rounded text-muted-foreground hover:bg-muted hover:text-foreground"
          >
            <X className="size-3.5" />
          </button>
        )}
      </div>
      <PopoverContent
        align="start"
        className="w-auto overflow-visible rounded-xl border border-border bg-popover p-0 shadow-lg"
      >
        <Calendar
          mode="single"
          selected={value}
          onSelect={(date) => {
            onSelect(date);
            setOpen(false);
          }}
          defaultMonth={value || new Date()}
          disabled={disabled}
          showOutsideDays={false}
          captionLayout="label"
          autoFocus
        />
      </PopoverContent>
    </Popover>
  );
}

export function FilterDateRange({
  dateFrom,
  dateTo,
  onChange,
  className,
  placeholder = 'Select date',
}: FilterDateRangeProps) {
  const from = parseDate(dateFrom);
  const to = parseDate(dateTo);

  return (
    <div className={cn('flex items-center gap-1.5', className)} aria-label="Date range">
      <DateFilterField
        label="From"
        value={from}
        placeholder={placeholder}
        onSelect={(date) => {
          const nextFrom = toIsoDate(date);
          onChange(nextFrom, to && date && date > to ? null : dateTo);
        }}
        onClear={() => onChange(null, dateTo)}
      />
      <DateFilterField
        label="To"
        value={to}
        placeholder={placeholder}
        disabled={from ? [{ before: from }] : undefined}
        onSelect={(date) => onChange(dateFrom, toIsoDate(date))}
        onClear={() => onChange(dateFrom, null)}
      />
    </div>
  );
}
