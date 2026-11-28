import { useState } from 'react';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { NumberInput } from '@/components/common/NumberInput';
import { SearchSelect } from '@/components/common/SearchSelect';
import { TableActionButton } from '@/components/common/TableActionButton';
import { Badge } from '@/components/ui/badge';
import { Loader2, Save, X } from '@/components/ui/icons';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { TableCell, TableRow } from '@/components/ui/table';
import { usePermissions } from '@/hooks/usePermissions';
import { MONTH_OPTIONS } from '@/lib/dateOptions';
import { getFieldOptions } from '@/schema';
import type { LeavePolicyFormData } from './LeavePolicyModal';

const { loadBranchOptions } = createLookupLoaders(LookupContext.LeavePolicyTarget);
const leaveTypes = getFieldOptions('LeavePolicies', 'type');
const frequencies = getFieldOptions('LeavePolicies', 'frequency');

export function LeavePolicyEditRow({
  policy,
  isSaving,
  error,
  onSave,
  onCancel,
}: {
  policy: LeavePolicyFormData;
  isSaving: boolean;
  error: string | null;
  onSave: (data: LeavePolicyFormData) => Promise<void>;
  onCancel: () => void;
}) {
  const { check } = usePermissions();
  const [draft, setDraft] = useState(policy);
  const [numbers, setNumbers] = useState({
    accrualRate: String(policy.accrualRate),
    maxBalance: String(policy.maxBalance),
    maxCarryForward: String(policy.maxCarryForward),
  });
  const invalidNumbers = Object.entries(numbers).some(([field, text]) => {
    const value = Number(text);
    return (
      !text.trim() ||
      !Number.isFinite(value) ||
      value > 365 ||
      (field === 'accrualRate'
        ? value < 0.5 || !Number.isInteger(value * 2)
        : value < 0 || !Number.isInteger(value))
    );
  });
  const originalAccess = check('leaves.manage', {
    branchId: policy.branchId,
    global: !policy.branchId,
  });
  const targetAccess = check('leaves.manage', {
    branchId: draft.branchId,
    global: !draft.branchId,
  });
  const invalid =
    invalidNumbers ||
    !policy.id ||
    !policy.concurrencyToken ||
    !leaveTypes.some((option) => option.value === draft.type) ||
    !frequencies.some((option) => option.value === draft.frequency) ||
    !MONTH_OPTIONS.some((option) => option.value === String(draft.resetMonth));

  const numberInput = (field: keyof typeof numbers, label: string) => (
    <NumberInput
      aria-label={label}
      value={numbers[field]}
      min={field === 'accrualRate' ? 0.5 : 0}
      max={365}
      step={field === 'accrualRate' ? 0.5 : 1}
      required
      disabled={isSaving}
      className="h-8 w-28"
      onChange={(event) => setNumbers({ ...numbers, [field]: event.target.value })}
    />
  );

  return (
    <TableRow className="bg-muted/30" aria-busy={isSaving}>
      <TableCell>
        <SearchSelect
          aria-label="Policy branch"
          value={draft.branchId ?? null}
          onValueChange={(branchId) => setDraft({ ...draft, branchId })}
          loadOptions={loadBranchOptions}
          initialOption={
            policy.branchId
              ? { value: policy.branchId, label: policy.branchName || 'Selected branch' }
              : null
          }
          defaultOption={{
            value: null,
            label: 'Organization default / all branches',
            disabled: !check('leaves.manage', { global: true }).allowed,
          }}
          placeholder="Organization default / all branches"
          triggerClassName="w-56"
          disabled={isSaving}
        />
      </TableCell>
      <TableCell>
        <Select
          value={draft.type}
          disabled={isSaving}
          onValueChange={(value) =>
            value && setDraft({ ...draft, type: value as LeavePolicyFormData['type'] })
          }
        >
          <SelectTrigger aria-label="Leave type" className="h-8 w-40">
            <SelectValue>
              {leaveTypes.find((option) => option.value === draft.type)?.label}
            </SelectValue>
          </SelectTrigger>
          <SelectContent>
            {leaveTypes.map((option) => (
              <SelectItem key={option.value} value={option.value}>
                {option.label}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </TableCell>
      <TableCell>{numberInput('accrualRate', 'Accrual rate in days')}</TableCell>
      <TableCell>
        <Select
          value={draft.frequency}
          disabled={isSaving}
          onValueChange={(value) =>
            value && setDraft({ ...draft, frequency: value as LeavePolicyFormData['frequency'] })
          }
        >
          <SelectTrigger aria-label="Accrual frequency" className="h-8 w-40">
            <SelectValue>
              {frequencies.find((option) => option.value === draft.frequency)?.label}
            </SelectValue>
          </SelectTrigger>
          <SelectContent>
            {frequencies.map((option) => (
              <SelectItem key={option.value} value={option.value}>
                {option.label}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </TableCell>
      <TableCell>{numberInput('maxBalance', 'Maximum balance in days')}</TableCell>
      <TableCell>{numberInput('maxCarryForward', 'Maximum carry-forward in days')}</TableCell>
      <TableCell>
        <Select
          value={String(draft.resetMonth)}
          disabled={isSaving}
          onValueChange={(value) => value && setDraft({ ...draft, resetMonth: Number(value) })}
        >
          <SelectTrigger aria-label="Reset month" className="h-8 w-36">
            <SelectValue>
              {MONTH_OPTIONS.find((option) => option.value === String(draft.resetMonth))?.label}
            </SelectValue>
          </SelectTrigger>
          <SelectContent>
            {MONTH_OPTIONS.map((option) => (
              <SelectItem key={option.value} value={option.value}>
                {option.label}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </TableCell>
      <TableCell>
        <Badge variant="secondary">Active</Badge>
        {error && (
          <p role="alert" className="mt-2 max-w-64 text-xs whitespace-normal text-destructive">
            {error}
          </p>
        )}
      </TableCell>
      <TableCell>
        <div className="flex items-center justify-end gap-1">
          <TableActionButton
            label={isSaving ? 'Saving policy…' : 'Save policy'}
            tone="success"
            access={!originalAccess.allowed ? originalAccess : targetAccess}
            disabled={isSaving || Boolean(invalid)}
            onClick={() =>
              void onSave({
                ...draft,
                accrualRate: Number(numbers.accrualRate),
                maxBalance: Number(numbers.maxBalance),
                maxCarryForward: Number(numbers.maxCarryForward),
              })
            }
          >
            {isSaving ? <Loader2 className="animate-spin" /> : <Save />}
          </TableActionButton>
          <TableActionButton label="Cancel editing" disabled={isSaving} onClick={onCancel}>
            <X />
          </TableActionButton>
        </div>
      </TableCell>
    </TableRow>
  );
}
