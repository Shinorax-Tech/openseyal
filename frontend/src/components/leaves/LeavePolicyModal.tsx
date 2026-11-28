import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { NumberInput } from '@/components/common/NumberInput';
import { usePermissions } from '@/hooks/usePermissions';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { MONTH_OPTIONS } from '@/lib/dateOptions';
import React, { useState, useEffect } from 'react';
import { Save, Loader2, AlertCircle, CalendarOff } from '@/components/ui/icons';
import type { SeyalFeaturesLeaveManagementLeavePoliciesCreateLeavePolicyRequest } from '@/api/models';
import { SeyalDomainEnumsAccrualFrequency } from '../../api/models/seyalDomainEnumsAccrualFrequency';
import { getFieldOptions } from '../../schema';
import { SearchSelect } from '@/components/common/SearchSelect';

import {
  DialogFooter,
  DialogBody,
  DialogGrid,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Label } from '@/components/ui/label';
import { Button } from '@/components/ui/button';
import { Alert, AlertDescription } from '@/components/ui/alert';
import {
  Select,
  SelectTrigger,
  SelectValue,
  SelectContent,
  SelectItem,
} from '@/components/ui/select';

const { loadBranchOptions } = createLookupLoaders(LookupContext.LeavePolicyTarget);

export interface LeavePolicyFormData {
  id?: string;
  type: NonNullable<SeyalFeaturesLeaveManagementLeavePoliciesCreateLeavePolicyRequest['type']>;
  accrualRate: number;
  frequency: SeyalDomainEnumsAccrualFrequency;
  maxBalance: number;
  maxCarryForward: number;
  resetMonth: number;
  concurrencyToken?: string;
  branchId?: string | null;
  branchName?: string | null;
}

interface LeavePolicyModalProps {
  isOpen: boolean;
  onClose: () => void;
  onSubmit: (data: LeavePolicyFormData) => Promise<void>;
  initialData?: LeavePolicyFormData | null;
  isSubmitting: boolean;
  error?: string | null;
}

const LEAVE_TYPES = getFieldOptions('LeavePolicies', 'type');
const ACCRUAL_FREQUENCIES = getFieldOptions('LeavePolicies', 'frequency');

const defaultFormData: LeavePolicyFormData = {
  type: 'Casual',
  accrualRate: 1,
  frequency: 'Monthly',
  maxBalance: 12,
  maxCarryForward: 0,
  resetMonth: 1,
};

export const LeavePolicyModal: React.FC<LeavePolicyModalProps> = ({
  isOpen,
  onClose,
  onSubmit,
  initialData,
  isSubmitting,
  error,
}) => {
  const branchLoader = React.useCallback(
    (query: string, signal?: AbortSignal) => loadBranchOptions(query, signal),
    [],
  );
  const { check } = usePermissions();
  const [formData, setFormData] = useState(defaultFormData);

  useEffect(() => {
    setFormData(initialData ?? defaultFormData);
  }, [initialData, isOpen]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    await onSubmit(formData);
  };

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: JSON.stringify(formData) !== JSON.stringify(initialData ?? defaultFormData),
    disabled: isSubmitting,
    onClose: onClose,
    active: isOpen,
  });
  return (
    <Dialog open={isOpen} onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader icon={<CalendarOff />} className="mb-2">
          <DialogTitle>{initialData?.id ? 'Edit Leave Policy' : 'Create Leave Policy'}</DialogTitle>
        </DialogHeader>

        <form onSubmit={handleSubmit} className="dialog-form">
          <DialogBody>
            <div className="space-y-1.5">
              <Label className="text-xs font-semibold">Branch scope</Label>
              <SearchSelect
                value={formData.branchId ?? null}
                onValueChange={(branchId) => setFormData({ ...formData, branchId })}
                loadOptions={branchLoader}
                initialOption={
                  formData.branchId && formData.branchName
                    ? { value: formData.branchId, label: formData.branchName }
                    : null
                }
                defaultOption={{
                  value: null,
                  label: 'Organization default / all branches',
                  disabled: !check('leaves.manage', { global: true }).allowed,
                }}
                placeholder="Organization default / all branches"
              />
            </div>
            {/* Leave Type Selector */}
            <div className="space-y-1.5">
              <Label htmlFor="policy-type" className="text-xs font-semibold text-foreground">
                Leave Category / Type *
              </Label>
              <Select
                value={formData.type}
                onValueChange={(val) => {
                  if (val) setFormData({ ...formData, type: val as LeavePolicyFormData['type'] });
                }}
              >
                <SelectTrigger id="policy-type" className="h-9 w-full">
                  <SelectValue placeholder="Select leave category...">
                    {LEAVE_TYPES.find((option) => option.value === formData.type)?.label}
                  </SelectValue>
                </SelectTrigger>
                <SelectContent>
                  {LEAVE_TYPES.map((lt) => (
                    <SelectItem key={lt.value} value={lt.value}>
                      {lt.label}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
              <p className="text-[11px] text-muted-foreground">
                {LEAVE_TYPES.find((lt) => lt.value === formData.type)?.description}
              </p>
            </div>

            {/* Accrual Rate & Frequency Grid */}
            <DialogGrid columns={2} className="gap-3.5">
              <div className="space-y-1.5">
                <Label htmlFor="policy-accrual" className="text-xs font-semibold text-foreground">
                  Accrual Rate (Days credited) *
                </Label>
                <NumberInput
                  id="policy-accrual"
                  step="0.5"
                  min="0.5"
                  max="365"
                  required
                  value={formData.accrualRate}
                  onChange={(e) =>
                    setFormData({ ...formData, accrualRate: Number(e.target.value) })
                  }
                  className="h-9"
                />
              </div>

              <div className="space-y-1.5">
                <Label htmlFor="policy-frequency" className="text-xs font-semibold text-foreground">
                  Accrual Frequency *
                </Label>
                <Select
                  value={formData.frequency}
                  onValueChange={(val) => {
                    if (val)
                      setFormData({
                        ...formData,
                        frequency: val as SeyalDomainEnumsAccrualFrequency,
                      });
                  }}
                >
                  <SelectTrigger id="policy-frequency" className="h-9 w-full">
                    <SelectValue placeholder="Select frequency...">
                      {
                        ACCRUAL_FREQUENCIES.find((option) => option.value === formData.frequency)
                          ?.label
                      }
                    </SelectValue>
                  </SelectTrigger>
                  <SelectContent>
                    {ACCRUAL_FREQUENCIES.map((freq) => (
                      <SelectItem key={freq.value} value={freq.value}>
                        {freq.label}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              </div>
            </DialogGrid>

            {/* Max Balance & Carry Forward Grid */}
            <DialogGrid columns={2} className="gap-3.5">
              <div className="space-y-1.5">
                <Label
                  htmlFor="policy-max-balance"
                  className="text-xs font-semibold text-foreground"
                >
                  Maximum Balance Cap (Days)
                </Label>
                <NumberInput
                  id="policy-max-balance"
                  min="0"
                  max="365"
                  value={formData.maxBalance}
                  onChange={(e) => setFormData({ ...formData, maxBalance: Number(e.target.value) })}
                  placeholder="e.g. 30"
                  className="h-9"
                />
                <span className="text-[10px] text-muted-foreground">
                  Total balance ceiling allowed
                </span>
              </div>

              <div className="space-y-1.5">
                <Label
                  htmlFor="policy-carry-forward"
                  className="text-xs font-semibold text-foreground"
                >
                  Max Carry-Forward (Days)
                </Label>
                <NumberInput
                  id="policy-carry-forward"
                  min="0"
                  max="365"
                  value={formData.maxCarryForward}
                  onChange={(e) =>
                    setFormData({ ...formData, maxCarryForward: Number(e.target.value) })
                  }
                  placeholder="0 = Lapses at year end"
                  className="h-9"
                />
                <span className="text-[10px] text-muted-foreground">
                  Set 0 if unused leave lapses
                </span>
              </div>
            </DialogGrid>

            <div className="space-y-1.5">
              <Label htmlFor="policy-reset-month" className="text-xs font-semibold text-foreground">
                Annual balance reset month *
              </Label>
              <Select
                value={String(formData.resetMonth)}
                onValueChange={(value) =>
                  value && setFormData({ ...formData, resetMonth: Number(value) })
                }
              >
                <SelectTrigger id="policy-reset-month" className="h-9 w-full" aria-required="true">
                  <SelectValue placeholder="Select month">
                    {
                      MONTH_OPTIONS.find((month) => month.value === String(formData.resetMonth))
                        ?.label
                    }
                  </SelectValue>
                </SelectTrigger>
                <SelectContent>
                  {MONTH_OPTIONS.map((month) => (
                    <SelectItem key={month.value} value={month.value}>
                      {month.label}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>

            {error && (
              <Alert variant="destructive">
                <AlertCircle className="size-4" />
                <AlertDescription>{error}</AlertDescription>
              </Alert>
            )}
          </DialogBody>

          <DialogFooter className="flex justify-end gap-2.5 border-t border-border pt-4">
            <Button
              type="button"
              variant="outline"
              disabled={isSubmitting}
              onClick={requestClose}
              className="h-8 cursor-pointer text-xs font-semibold"
            >
              Cancel
            </Button>
            <Button
              type="submit"
              disabled={isSubmitting}
              className="h-8 cursor-pointer gap-1.5 px-4 text-xs font-semibold"
            >
              {isSubmitting ? (
                <>
                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  <span>Saving Policy...</span>
                </>
              ) : (
                <>
                  <Save className="h-3.5 w-3.5" />
                  <span>Save Policy</span>
                </>
              )}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
};
