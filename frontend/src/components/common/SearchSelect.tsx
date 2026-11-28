import { isAxiosError, isCancel } from 'axios';
import * as React from 'react';
import { ChevronDown, X, Loader2 } from '@/components/ui/icons';
import { cn } from 'cn';
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover';
import {
  Command,
  CommandEmpty,
  CommandGroup,
  CommandInput,
  CommandItem,
  CommandList,
  CommandSeparator,
} from '@/components/ui/command';
import { Badge } from '@/components/ui/badge';

export interface DefaultSearchSelectOption {
  disabled?: boolean;
  value: string | null;
  label: string;
  subLabel?: string;
  badge?: string;
}

export interface SearchSelectOption {
  value: string;
  label: string;
  subLabel?: string;
  badge?: string;
  disabled?: boolean;
}

export interface SearchSelectProps {
  value: string | null;
  onValueChange: (value: string | null) => void;
  options?: SearchSelectOption[];
  loadOptions?: (query: string, signal?: AbortSignal) => Promise<SearchSelectOption[]>;
  initialOption?: SearchSelectOption | null;
  defaultOption?: DefaultSearchSelectOption;
  placeholder?: string;
  searchPlaceholder?: string;
  emptyText?: string;
  icon?: React.ElementType;
  disabled?: boolean;
  className?: string;
  triggerClassName?: string;
  clearable?: boolean;
  debounceMs?: number;
  'aria-label'?: string;
  id?: string;
}

export const SearchSelect: React.FC<SearchSelectProps> = ({
  value,
  onValueChange,
  options,
  loadOptions,
  initialOption,
  defaultOption,
  placeholder = 'Select option...',
  searchPlaceholder = 'Search...',
  emptyText = 'No options found.',
  icon: Icon,
  disabled = false,
  className,
  triggerClassName,
  clearable = true,
  debounceMs = 300,
  'aria-label': ariaLabel,
  id,
}) => {
  const [open, setOpen] = React.useState(false);
  const [searchQuery, setSearchQuery] = React.useState('');
  const [remoteOptions, setRemoteOptions] = React.useState<SearchSelectOption[]>([]);
  const [isLoading, setIsLoading] = React.useState(false);
  const [loadError, setLoadError] = React.useState<string | null>(null);
  const [cachedOption, setCachedOption] = React.useState<SearchSelectOption | null>(
    initialOption || null,
  );

  const isAsync = Boolean(loadOptions);
  const activeOptions = React.useMemo(() => {
    if (!isAsync) return options || [];
    const remoteValues = new Set(remoteOptions.map((option) => option.value));
    return [
      ...(options || []).filter((option) => !remoteValues.has(option.value)),
      ...remoteOptions,
    ];
  }, [isAsync, options, remoteOptions]);

  const abortControllerRef = React.useRef<AbortController | null>(null);

  // Fetcher trigger
  const executeFetch = React.useCallback(
    async (query: string) => {
      if (!loadOptions || disabled) return;

      if (abortControllerRef.current) {
        abortControllerRef.current.abort();
      }
      const controller = new AbortController();
      abortControllerRef.current = controller;

      setLoadError(null);
      setIsLoading(true);
      try {
        const results = await loadOptions(query, controller.signal);
        if (!controller.signal.aborted) {
          setRemoteOptions(results);
          setIsLoading(false);
        }
      } catch (err: unknown) {
        if (!isCancel(err) && !(err instanceof Error && err.name === 'AbortError')) {
          if (!controller.signal.aborted) {
            setRemoteOptions([]);
            setLoadError(
              isAxiosError(err) && err.response?.status === 403
                ? 'You do not have access to these options.'
                : 'Could not load options. Try again.',
            );
            setIsLoading(false);
          }
        }
      }
    },
    [loadOptions, disabled],
  );

  React.useEffect(() => {
    if (disabled) {
      abortControllerRef.current?.abort();
      setOpen(false);
      setRemoteOptions([]);
      setIsLoading(false);
    }
    return () => {
      abortControllerRef.current?.abort();
    };
  }, [disabled]);

  // Fetch on popover open: preload records immediately
  React.useEffect(() => {
    if (open && isAsync) {
      executeFetch(searchQuery);
    }
    if (!open) {
      setSearchQuery('');
    }
  }, [open, isAsync]); // eslint-disable-line react-hooks/exhaustive-deps

  // Debounced search typing handler
  React.useEffect(() => {
    if (!open || !isAsync) return;

    const timer = setTimeout(() => {
      executeFetch(searchQuery);
    }, debounceMs);

    return () => clearTimeout(timer);
  }, [searchQuery, open, isAsync, executeFetch, debounceMs]);

  // Update cached option when matching in options or initialOption
  React.useEffect(() => {
    if (!value || value === 'all') {
      return;
    }
    const match = activeOptions.find((opt) => opt.value === value);
    if (match) {
      setCachedOption(match);
    } else if (initialOption && initialOption.value === value) {
      setCachedOption(initialOption);
    }
  }, [value, activeOptions, initialOption]);

  // Determine if default option is currently selected
  const isDefaultSelected =
    defaultOption !== undefined &&
    (value === defaultOption.value || (value === null && defaultOption.value === null));

  // Resolve currently selected option
  const selectedOption = React.useMemo(() => {
    if (isDefaultSelected && defaultOption) {
      return defaultOption;
    }
    if (!value || value === 'all') return null;
    const directMatch = activeOptions.find((opt) => opt.value === value);
    if (directMatch) return directMatch;
    if (cachedOption && cachedOption.value === value) return cachedOption;
    if (initialOption && initialOption.value === value) return initialOption;
    return null;
  }, [value, isDefaultSelected, defaultOption, activeOptions, cachedOption, initialOption]);

  // Display label: NEVER show raw UUID
  const displayLabel = React.useMemo(() => {
    if (selectedOption) {
      return selectedOption.label;
    }
    return placeholder;
  }, [selectedOption, placeholder]);

  const hasValue = selectedOption !== null && (!defaultOption || value !== defaultOption.value);

  const handleClear = (e: React.MouseEvent) => {
    e.stopPropagation();
    e.preventDefault();
    if (disabled || defaultOption?.disabled) return;
    setCachedOption(null);
    onValueChange(defaultOption ? defaultOption.value : null);
  };

  // Determine whether defaultOption should be visible:
  // Show when search query is empty OR search query matches label/subLabel OR no results from API/options
  const shouldShowDefault = React.useMemo(() => {
    if (!defaultOption) return false;
    const trimmed = searchQuery.trim().toLowerCase();
    if (!trimmed) return true;
    const labelMatches =
      defaultOption.label.toLowerCase().includes(trimmed) ||
      Boolean(defaultOption.subLabel?.toLowerCase().includes(trimmed));
    if (labelMatches) return true;
    if (activeOptions.length === 0 && !isLoading) return true;
    return false;
  }, [defaultOption, searchQuery, activeOptions.length, isLoading]);

  return (
    <Popover
      open={open}
      onOpenChange={(next) => {
        if (!disabled || !next) setOpen(next);
      }}
    >
      <PopoverTrigger
        nativeButton={false}
        render={
          <div
            role="combobox"
            aria-expanded={open}
            tabIndex={disabled ? -1 : 0}
            id={id}
            aria-label={ariaLabel || displayLabel}
            className={cn(
              'flex h-8 w-full cursor-pointer items-center justify-between gap-2 rounded-lg border border-input bg-card px-3 py-1 text-xs text-foreground shadow-2xs transition-colors select-none hover:bg-accent/40 focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-hidden disabled:cursor-not-allowed disabled:opacity-50',
              disabled && 'pointer-events-none opacity-50',
              !selectedOption && 'text-muted-foreground',
              className,
              triggerClassName,
            )}
            onKeyDown={(e) => {
              if (disabled) return;
              if (e.key === 'Enter' || e.key === ' ') {
                e.preventDefault();
                setOpen((prev) => !prev);
              }
            }}
          />
        }
      >
        <div className="flex min-w-0 flex-1 items-center gap-2">
          {Icon && <Icon className="h-3.5 w-3.5 shrink-0 text-muted-foreground" />}
          <span className="block truncate">{displayLabel}</span>
          {selectedOption?.badge && (
            <Badge variant="secondary" className="h-4 shrink-0 px-1.5 py-0 text-[10px] font-normal">
              {selectedOption.badge}
            </Badge>
          )}
        </div>

        <div className="ml-1 flex shrink-0 items-center gap-1 text-muted-foreground">
          {clearable && hasValue && !defaultOption?.disabled && !disabled && (
            <button
              type="button"
              onClick={handleClear}
              className="cursor-pointer rounded-sm p-0.5 text-muted-foreground transition-colors hover:bg-muted hover:text-foreground"
              title="Clear selection"
              aria-label="Clear selection"
            >
              <X className="h-3.5 w-3.5" />
            </button>
          )}
          <ChevronDown className="h-3.5 w-3.5 opacity-60" />
        </div>
      </PopoverTrigger>

      <PopoverContent
        align="start"
        sideOffset={4}
        className="w-(--anchor-width) max-w-sm min-w-[220px] overflow-hidden rounded-xl border border-border bg-popover p-0 shadow-lg"
      >
        <Command className="w-full" shouldFilter={!isAsync}>
          <CommandInput
            placeholder={searchPlaceholder}
            value={searchQuery}
            onValueChange={setSearchQuery}
          />
          <CommandList className="max-h-60 overflow-y-auto p-1">
            {isLoading && (
              <div className="flex items-center justify-center gap-2 py-6 text-xs text-muted-foreground">
                <Loader2 className="h-3.5 w-3.5 animate-spin text-primary" />
                <span>Loading options...</span>
              </div>
            )}

            {!isLoading && !loadError && activeOptions.length === 0 && !shouldShowDefault && (
              <CommandEmpty className="py-4 text-center text-xs text-muted-foreground">
                {emptyText}
              </CommandEmpty>
            )}

            {loadError && (
              <p role="alert" className="px-3 py-4 text-xs text-destructive">
                {loadError}
              </p>
            )}
            {shouldShowDefault && defaultOption && (
              <>
                <CommandGroup>
                  <CommandItem
                    value={
                      isAsync
                        ? `__default_${defaultOption.value}`
                        : `${defaultOption.label} ${defaultOption.subLabel || ''} ${defaultOption.badge || ''}`
                    }
                    disabled={defaultOption.disabled}
                    data-checked={isDefaultSelected ? 'true' : undefined}
                    onSelect={() => {
                      if (defaultOption.disabled) return;
                      setCachedOption(null);
                      onValueChange(defaultOption.value);
                      setOpen(false);
                    }}
                    className="flex cursor-pointer items-center justify-between rounded-md px-2.5 py-2 text-xs"
                  >
                    <div className="flex min-w-0 flex-1 flex-col">
                      <div className="flex items-center gap-1.5">
                        <span
                          className={cn(
                            'truncate font-medium text-foreground',
                            isDefaultSelected && 'font-semibold text-primary',
                          )}
                        >
                          {defaultOption.label}
                        </span>
                        {defaultOption.badge && (
                          <Badge
                            variant="secondary"
                            className="h-4 px-1.5 py-0 text-[10px] font-normal"
                          >
                            {defaultOption.badge}
                          </Badge>
                        )}
                      </div>
                      {defaultOption.subLabel && (
                        <span className="mt-0.5 truncate text-[11px] text-muted-foreground">
                          {defaultOption.subLabel}
                        </span>
                      )}
                    </div>
                  </CommandItem>
                </CommandGroup>
                {activeOptions.length > 0 && <CommandSeparator className="my-1" />}
              </>
            )}

            {!isLoading && activeOptions.length > 0 && (
              <CommandGroup>
                {activeOptions.map((option) => {
                  const isSelected = option.value === value;
                  return (
                    <CommandItem
                      key={option.value}
                      value={
                        isAsync
                          ? option.value
                          : `${option.label} ${option.subLabel || ''} ${option.badge || ''}`
                      }
                      disabled={option.disabled}
                      data-checked={isSelected ? 'true' : undefined}
                      onSelect={() => {
                        setCachedOption(option);
                        onValueChange(option.value);
                        setOpen(false);
                      }}
                      className="flex cursor-pointer items-center justify-between gap-2 rounded-md px-2.5 py-2 text-xs"
                    >
                      <div className="flex min-w-0 flex-1 flex-col">
                        <div className="flex items-center gap-1.5">
                          <span
                            className={cn(
                              'truncate font-medium text-foreground',
                              isSelected && 'font-semibold text-primary',
                            )}
                          >
                            {option.label}
                          </span>
                          {option.badge && (
                            <Badge
                              variant="secondary"
                              className="h-4 px-1 py-0 text-[10px] font-normal"
                            >
                              {option.badge}
                            </Badge>
                          )}
                        </div>
                        {option.subLabel && (
                          <span className="mt-0.5 truncate text-[11px] text-muted-foreground">
                            {option.subLabel}
                          </span>
                        )}
                      </div>
                    </CommandItem>
                  );
                })}
              </CommandGroup>
            )}
          </CommandList>
        </Command>
      </PopoverContent>
    </Popover>
  );
};
