import { Checkbox } from '@/components/ui/checkbox';
import { useId, useMemo, type ReactNode } from 'react';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { seyalFeaturesCoreHRDesignationsGetDesignationsEndpoint as listDesignations } from '@/api/endpoints/core-hr/core-hr';
import { DatePicker } from '@/components/common/DatePicker';
import { NumberInput } from '@/components/common/NumberInput';
import { SearchSelect } from '@/components/common/SearchSelect';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';
import { getErrorMessage, getErrorStatus } from '@/lib/errorUtils';

export const readOptions = { query: { retry: false, refetchOnWindowFocus: false } } as const;

export function enumLabel(value?: string | null) {
  return value?.replace(/([a-z])([A-Z])/g, '$1 $2').replace(/^Osh\b/, 'OSH') || '-';
}
export function enumOptions<T extends string>(values: Record<string, T>) {
  return Object.values(values).map((value) => ({ value, label: enumLabel(value) }));
}

export function Field({ label, children }: { label: string; children: (id: string) => ReactNode }) {
  const id = useId();
  return (
    <div className="min-w-0 space-y-1.5">
      <Label htmlFor={id}>{label}</Label>
      {children(id)}
    </div>
  );
}

export function Choice<T extends string>({
  label,
  value,
  options,
  onChange,
  placeholder = 'Select an option',
}: {
  label: string;
  value?: T | null;
  options: readonly { value: T; label: string }[];
  onChange: (value: T) => void;
  placeholder?: string;
}) {
  return (
    <Field label={label}>
      {(id) => (
        <Select
          value={value ?? null}
          onValueChange={(next) => {
            if (next !== null) onChange(next);
          }}
        >
          <SelectTrigger id={id} className="w-full">
            <SelectValue placeholder={placeholder}>
              {options.find((option) => option.value === value)?.label}
            </SelectValue>
          </SelectTrigger>
          <SelectContent>
            {options.map((option) => (
              <SelectItem key={option.value} value={option.value}>
                {option.label}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      )}
    </Field>
  );
}

export function DateField({
  label,
  value,
  onChange,
  placeholder,
}: {
  label: string;
  value?: string | null;
  onChange: (value: string) => void;
  placeholder?: string;
}) {
  return (
    <Field label={label}>
      {(id) => (
        <DatePicker
          id={id}
          value={value || null}
          onChange={(date) => onChange(date ?? '')}
          placeholder={placeholder}
        />
      )}
    </Field>
  );
}

export function TextField({
  label,
  value,
  onChange,
  required,
  maxLength,
}: {
  label: string;
  value?: string | null;
  onChange: (value: string) => void;
  required?: boolean;
  maxLength?: number;
}) {
  return (
    <Field label={label}>
      {(id) => (
        <Input
          id={id}
          value={value ?? ''}
          required={required}
          maxLength={maxLength}
          onChange={(event) => onChange(event.target.value)}
        />
      )}
    </Field>
  );
}

export function DaysField({
  label,
  value,
  onChange,
  step = 'any',
  min = 0,
  max,
}: {
  label: string;
  value?: number;
  onChange: (value?: number) => void;
  step?: string | number;
  min?: number;
  max?: number;
}) {
  return (
    <Field label={label}>
      {(id) => (
        <NumberInput
          id={id}
          value={value}
          min={min}
          max={max}
          step={step}
          onChange={(event) =>
            onChange(event.target.value === '' ? undefined : Number(event.target.value))
          }
        />
      )}
    </Field>
  );
}

async function loadDesignations(search: string, signal?: AbortSignal) {
  const builder = createResourceQueryBuilder('Designations').setPageSize(10);
  if (search) builder.addResourceCondition('title', ConditionalOperator.Contains, search, false);
  const result = await listDesignations(
    { ...builder.build(), includeDeleted: false },
    undefined,
    signal,
  );
  return (result.data ?? []).flatMap(({ id, title }) =>
    id && title ? [{ value: id, label: title }] : [],
  );
}

export function ScopeField({
  kind,
  value,
  onChange,
  context,
  branchId,
  date,
  label,
  empty,
  name,
}: {
  kind: 'branch' | 'employee' | 'designation';
  value?: string | null;
  onChange: (value: string | null) => void;
  context?: LookupContext;
  branchId?: string | null;
  date?: string | null;
  label: string;
  empty?: string;
  name?: string;
}) {
  const loaders = useMemo(
    () =>
      createLookupLoaders(
        context ??
          (kind === 'branch' ? LookupContext.LeavePolicyFilter : LookupContext.LeaveBalanceTarget),
        { branchId, date },
      ),
    [context, branchId, date, kind],
  );
  return (
    <Field label={label}>
      {(id) => (
        <SearchSelect
          id={id}
          aria-label={label}
          value={value ?? null}
          onValueChange={onChange}
          placeholder={empty ?? `Select ${kind}`}
          defaultOption={empty ? { value: null, label: empty } : undefined}
          initialOption={value && name ? { value, label: name } : undefined}
          loadOptions={
            kind === 'branch'
              ? loaders.loadBranchOptions
              : kind === 'employee'
                ? loaders.loadEmployeeOptions
                : loadDesignations
          }
        />
      )}
    </Field>
  );
}

export function FormError({ error, fallback }: { error: unknown; fallback?: string }) {
  if (!error) return null;
  return (
    <p role="alert" className="text-sm text-destructive">
      {getErrorStatus(error) === 412
        ? 'This record changed. Review the latest record before submitting your draft again.'
        : getErrorMessage(error, fallback)}
    </p>
  );
}

export function CheckField({
  label,
  checked,
  onChange,
}: {
  label: string;
  checked?: boolean;
  onChange: (checked: boolean) => void;
}) {
  return (
    <label className="flex items-center gap-2 text-sm">
      <Checkbox checked={checked ?? false} onCheckedChange={onChange} />
      {label}
    </label>
  );
}
