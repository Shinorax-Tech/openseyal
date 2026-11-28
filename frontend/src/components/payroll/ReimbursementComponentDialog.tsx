import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState } from 'react';
import type {
  SeyalFeaturesPayrollComponentsReimbursementsCreateReimbursementComponentRequest as Draft,
  SeyalFeaturesPayrollComponentsReimbursementsReimbursementComponentResponse as Component,
} from '@/api/models';
import { NumberInput } from '@/components/common/NumberInput';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import {
  Dialog,
  DialogBody,
  DialogGrid,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { getFieldOptions } from '@/schema';

type EnumField = 'reimbursementType' | 'carryForwardOption' | 'status';
type Flag = 'isIncludedInCtc' | 'isIncludedInSalaryStructure' | 'isFbpComponent' | 'isOptIn';
const flags: { key: Flag; label: string }[] = [
  { key: 'isIncludedInCtc', label: 'Include in CTC' },
  { key: 'isIncludedInSalaryStructure', label: 'Include in salary structure' },
  { key: 'isFbpComponent', label: 'Flexible benefit component' },
  { key: 'isOptIn', label: 'Employee opt-in' },
];
export function ReimbursementComponentDialog({
  component,
  busy,
  readOnly = false,
  onClose,
  onSave,
}: {
  component: Component | null;
  busy: boolean;
  readOnly?: boolean;
  onClose: () => void;
  onSave: (draft: Draft) => void;
}) {
  const [initialDraft] = useState<Draft>(() => ({
    displayName: component?.displayName ?? '',
    reimbursementType: component?.reimbursementType,
    carryForwardOption: component?.carryForwardOption,
    status: component?.status,
    ...Object.fromEntries(flags.map(({ key }) => [key, component?.[key] ?? false])),
  }));
  const [draft, setDraft] = useState<Draft>(initialDraft);
  const [initialLimit] = useState(component?.maxLimit == null ? '' : String(component.maxLimit));
  const [limit, setLimit] = useState(initialLimit);
  const select = (field: EnumField, label: string) => {
    const options = getFieldOptions('ReimbursementComponents', field);
    return (
      <div className="space-y-2">
        <Label>{label}</Label>
        <Select
          value={draft[field] ?? ''}
          onValueChange={(value) =>
            setDraft((current) => ({ ...current, [field]: value ?? undefined }))
          }
          disabled={busy || readOnly}
        >
          <SelectTrigger className="w-full" aria-label={label}>
            <SelectValue placeholder={`Select ${label.toLowerCase()}`}>
              {options.find((option) => option.value === draft[field])?.label}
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
      </div>
    );
  };
  const amount = Number(limit);
  const invalid =
    !draft.displayName.trim() ||
    !draft.reimbursementType ||
    !draft.carryForwardOption ||
    !draft.status ||
    !limit.trim() ||
    !Number.isFinite(amount) ||
    amount < 0;
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      !readOnly &&
      (JSON.stringify(draft) !== JSON.stringify(initialDraft) || limit !== initialLimit),
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader>
          <DialogTitle>
            {readOnly
              ? 'Reimbursement component'
              : component
                ? 'Edit reimbursement component'
                : 'Add reimbursement component'}
          </DialogTitle>
        </DialogHeader>
        <DialogBody>
          <DialogGrid columns={2}>
            <div className="dialog-span-full space-y-2">
              <Label htmlFor="reimbursement-component-name">Name</Label>
              <Input
                id="reimbursement-component-name"
                maxLength={256}
                value={draft.displayName}
                disabled={busy || readOnly}
                onChange={(event) => setDraft({ ...draft, displayName: event.target.value })}
              />
            </div>
            {select('reimbursementType', 'Reimbursement type')}
            <div className="space-y-2">
              <Label htmlFor="reimbursement-component-limit">Maximum limit</Label>
              <NumberInput
                id="reimbursement-component-limit"
                min={0}
                step="any"
                value={limit}
                disabled={busy || readOnly}
                onChange={(event) => setLimit(event.target.value)}
              />
            </div>
            {select('carryForwardOption', 'Carry forward')}
            {select('status', 'Status')}
            <DialogGrid columns={2} className="dialog-span-full gap-3">
              {flags.map(({ key, label }) => (
                <label key={key} className="flex items-center gap-2 text-sm">
                  <Checkbox
                    checked={!!draft[key]}
                    disabled={busy || readOnly}
                    onCheckedChange={(checked) =>
                      setDraft((current) => ({ ...current, [key]: checked }))
                    }
                  />
                  {label}
                </label>
              ))}
            </DialogGrid>
          </DialogGrid>
        </DialogBody>
        <DialogFooter>
          <Button variant="outline" disabled={busy} onClick={requestClose}>
            {readOnly ? 'Close' : 'Cancel'}
          </Button>
          {!readOnly && (
            <Button
              disabled={busy || invalid}
              onClick={() =>
                onSave({ ...draft, displayName: draft.displayName.trim(), maxLimit: amount })
              }
            >
              {busy ? 'Saving…' : 'Save component'}
            </Button>
          )}
        </DialogFooter>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
