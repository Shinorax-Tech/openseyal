import { Search, X } from '@/components/ui/icons';
import { Input } from '@/components/ui/input';
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip';
import { cn } from 'cn';

interface FilterSearchProps {
  value: string;
  onValueChange: (value: string) => void;
  placeholder?: string;
  className?: string;
  'aria-label'?: string;
}

export function FilterSearch({
  value,
  onValueChange,
  placeholder = 'Search...',
  className,
  'aria-label': ariaLabel,
}: FilterSearchProps) {
  return (
    <div className={cn('relative w-56 lg:w-64', className)}>
      <Search className="pointer-events-none absolute top-1/2 left-2.5 size-3.5 -translate-y-1/2 text-muted-foreground" />
      <Input
        value={value}
        onChange={(event) => onValueChange(event.target.value)}
        placeholder={placeholder}
        aria-label={ariaLabel || placeholder}
        className={cn('h-8 pr-8 pl-8 text-xs', value && 'pr-8')}
      />
      {value && (
        <Tooltip>
          <TooltipTrigger
            render={
              <button
                type="button"
                aria-label="Clear search"
                onClick={() => onValueChange('')}
                className="absolute top-1/2 right-1.5 flex size-5 -translate-y-1/2 items-center justify-center rounded text-muted-foreground hover:bg-muted hover:text-foreground"
              >
                <X className="size-3.5" />
              </button>
            }
          />
          <TooltipContent>Clear search</TooltipContent>
        </Tooltip>
      )}
    </div>
  );
}
