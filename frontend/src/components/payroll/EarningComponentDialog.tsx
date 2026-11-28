import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState } from 'react';
import type {
  SeyalFeaturesPayrollComponentsEarningsCreateEarningComponentRequest as Draft,
  SeyalFeaturesPayrollComponentsEarningsEarningComponentResponse as Component,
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

type EnumField = 'earningType' | 'valueType' | 'status' | 'epfInclusionType';
type Flag =
  | 'isFormulaBasedCalculationSupported'
  | 'isProRata'
  | 'isIncludedInCtc'
  | 'isIncludedInSalaryStructure'
  | 'isFbpComponent'
  | 'isVariable'
  | 'isIncludedInEpf'
  | 'isIncludedInEsi'
  | 'isTaxable'
  | 'showInPayslip'
  | 'canCalculateTaxWithoutProjection'
  | 'isOptIn';
const flags: { key: Flag; label: string }[] = [
  { key: 'isFormulaBasedCalculationSupported', label: 'Use a calculation formula' },
  { key: 'isProRata', label: 'Prorate earnings' },
  { key: 'isIncludedInCtc', label: 'Include in CTC' },
  { key: 'isIncludedInSalaryStructure', label: 'Include in salary structure' },
  { key: 'isFbpComponent', label: 'Flexible benefit component' },
  { key: 'isVariable', label: 'Variable earning' },
  { key: 'isIncludedInEpf', label: 'Include in EPF' },
  { key: 'isIncludedInEsi', label: 'Include in ESI' },
  { key: 'isTaxable', label: 'Taxable' },
  { key: 'showInPayslip', label: 'Show in payslip' },
  { key: 'canCalculateTaxWithoutProjection', label: 'Calculate tax without projection' },
  { key: 'isOptIn', label: 'Employee opt-in' },
];
export function EarningComponentDialog({
  component,
  busy,
  onClose,
  onSave,
}: {
  component: Component | null;
  busy: boolean;
  onClose: () => void;
  onSave: (draft: Draft) => void;
}) {
  const [initialDraft] = useState<Draft>(() => ({
    displayName: component?.displayName ?? '',
    earningType: component?.earningType,
    valueType: component?.valueType,
    status: component?.status,
    epfInclusionType: component?.epfInclusionType,
    formulaBasedOn: component?.formulaBasedOn ?? [],
    calculationFormula: component?.calculationFormula ?? '',
    ...Object.fromEntries(flags.map(({ key }) => [key, component?.[key] ?? false])),
  }));
  const [draft, setDraft] = useState<Draft>(initialDraft);
  const [initialFormulaBases] = useState((component?.formulaBasedOn ?? []).join(', '));
  const [formulaBases, setFormulaBases] = useState(initialFormulaBases);
  const select = (field: EnumField, label: string) => {
    const options = getFieldOptions('EarningComponents', field);
    return (
      <div className="space-y-2">
        <Label>{label}</Label>
        <Select
          value={draft[field] ?? ''}
          onValueChange={(value) =>
            setDraft((current) => ({ ...current, [field]: value ?? undefined }))
          }
          disabled={busy}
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
    !draft.displayName.trim() ||
    !draft.earningType ||
    !draft.valueType ||
    !draft.status ||
    !draft.epfInclusionType ||
    (draft.isFormulaBasedCalculationSupported && !draft.calculationFormula?.trim());
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      JSON.stringify(draft) !== JSON.stringify(initialDraft) ||
      formulaBases !== initialFormulaBases,
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader>
          <DialogTitle>
            {component ? 'Edit earning component' : 'Add earning component'}
          </DialogTitle>
        </DialogHeader>
        <DialogBody>
          <DialogGrid columns={2}>
            <div className="dialog-span-full space-y-2">
              <Label htmlFor="earning-name">Name</Label>
              <Input
                id="earning-name"
                maxLength={256}
                value={draft.displayName}
                disabled={busy}
                onChange={(e) => setDraft({ ...draft, displayName: e.target.value })}
              />
            </div>
            {select('earningType', 'Earning type')}
            {select('valueType', 'Value type')}
            {select('status', 'Status')}
            {select('epfInclusionType', 'EPF inclusion')}
            <DialogGrid columns={2} className="dialog-span-full gap-3">
              {flags.map(({ key, label }) => (
                <label key={key} className="flex items-center gap-2 text-sm">
                  <Checkbox
                    checked={!!draft[key]}
                    disabled={busy}
                    onCheckedChange={(checked) =>
                      setDraft((current) => ({ ...current, [key]: checked }))
                    }
                  />
                  {label}
                </label>
              ))}
            </DialogGrid>
            {draft.isFormulaBasedCalculationSupported && (
              <>
                <div className="dialog-span-full space-y-2">
                  <Label htmlFor="earning-formula">Calculation formula</Label>
                  <Input
                    id="earning-formula"
                    value={draft.calculationFormula ?? ''}
                    disabled={busy}
                    onChange={(e) => setDraft({ ...draft, calculationFormula: e.target.value })}
                  />
                </div>
                <div className="dialog-span-full space-y-2">
                  <Label htmlFor="earning-bases">Formula bases, separated by commas</Label>
                  <Input
                    id="earning-bases"
                    value={formulaBases}
                    disabled={busy}
                    onChange={(e) => setFormulaBases(e.target.value)}
                  />
                </div>
              </>
            )}
          </DialogGrid>
        </DialogBody>
        <DialogFooter>
          <Button variant="outline" disabled={busy} onClick={requestClose}>
            Cancel
          </Button>
          <Button
            disabled={busy || invalid}
            onClick={() =>
              onSave({
                ...draft,
                displayName: draft.displayName.trim(),
                formulaBasedOn: formulaBases
                  .split(',')
                  .map((value) => value.trim())
                  .filter(Boolean),
              })
            }
          >
            {busy ? 'Saving…' : 'Save component'}
          </Button>
        </DialogFooter>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
