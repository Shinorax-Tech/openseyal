import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState } from 'react';
import type {
  SeyalFeaturesPayrollComponentsBenefitsCreateBenefitComponentRequest as Draft,
  SeyalFeaturesPayrollComponentsBenefitsBenefitComponentResponse as Component,
} from '@/api/models';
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

type EnumField =
  'benefitPlan' | 'benefitCategory' | 'taxExemptionSubType' | 'taxExemptSection' | 'status';
type Flag =
  | 'isPreTax'
  | 'isOneTime'
  | 'isProRata'
  | 'isSuperannuationBenefit'
  | 'isIncludedInCtc'
  | 'isIncludedInSalaryStructure'
  | 'canAllowEmployerContribution'
  | 'canAllowEmployeeContribution';
const flags: { key: Flag; label: string }[] = [
  { key: 'isPreTax', label: 'Pre-tax' },
  { key: 'isOneTime', label: 'One-time benefit' },
  { key: 'isProRata', label: 'Prorate benefit' },
  { key: 'isSuperannuationBenefit', label: 'Superannuation benefit' },
  { key: 'isIncludedInCtc', label: 'Include in CTC' },
  { key: 'isIncludedInSalaryStructure', label: 'Include in salary structure' },
  { key: 'canAllowEmployerContribution', label: 'Allow employer contribution' },
  { key: 'canAllowEmployeeContribution', label: 'Allow employee contribution' },
];
export function BenefitComponentDialog({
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
    benefitName: component?.benefitName ?? '',
    benefitPlan: component?.benefitPlan,
    benefitCategory: component?.benefitCategory,
    taxExemptionSubType: component?.taxExemptionSubType,
    taxExemptSection: component?.taxExemptSection,
    status: component?.status,
    ...Object.fromEntries(flags.map(({ key }) => [key, component?.[key] ?? false])),
  }));
  const [draft, setDraft] = useState<Draft>(initialDraft);
  const select = (field: EnumField, label: string) => {
    const options = getFieldOptions('BenefitComponents', field);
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
  const invalid =
    !draft.benefitName.trim() ||
    !draft.benefitPlan ||
    !draft.benefitCategory ||
    !draft.taxExemptionSubType ||
    !draft.taxExemptSection ||
    !draft.status;
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: !readOnly && JSON.stringify(draft) !== JSON.stringify(initialDraft),
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader>
          <DialogTitle>
            {readOnly
              ? 'Benefit component'
              : component
                ? 'Edit benefit component'
                : 'Add benefit component'}
          </DialogTitle>
        </DialogHeader>
        <DialogBody>
          <DialogGrid columns={2}>
            <div className="dialog-span-full space-y-2">
              <Label htmlFor="benefit-name">Name</Label>
              <Input
                id="benefit-name"
                maxLength={256}
                value={draft.benefitName}
                disabled={busy || readOnly}
                onChange={(event) => setDraft({ ...draft, benefitName: event.target.value })}
              />
            </div>
            {select('benefitPlan', 'Benefit plan')}
            {select('benefitCategory', 'Category')}
            {select('taxExemptionSubType', 'Tax exemption type')}
            {select('taxExemptSection', 'Tax exemption section')}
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
              onClick={() => onSave({ ...draft, benefitName: draft.benefitName.trim() })}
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
