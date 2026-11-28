import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useMemo, useState, type FormEvent, type ReactNode } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  seyalFeaturesPayrollPayDeductionsCreatePayDeductionEndpoint as createDeduction,
  seyalFeaturesPayrollPayDeductionsRevokePayDeductionEndpoint as revokeDeduction,
} from '@/api/endpoints/pay-deductions-lop/pay-deductions-lop';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import type { SeyalFeaturesPayrollPayDeductionsPayDeductionResponse as Deduction } from '@/api/models';
import { DatePicker } from '@/components/common/DatePicker';
import { NumberInput } from '@/components/common/NumberInput';
import { SearchSelect } from '@/components/common/SearchSelect';
import { Button } from '@/components/ui/button';
import {
  Dialog,
  DialogBody,
  DialogContent,
  DialogFooter,
  DialogGrid,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { toast } from '@/components/ui/toast';
import { getErrorMessage, getErrorStatus } from '@/lib/errorUtils';
import { refreshPayDeductions } from './payDeductionQueries';

export function isValidDeductionDays(days: number) {
  return days >= 0.01 && days <= 1 && days === Number(days.toFixed(2));
}

export function CreatePayDeductionDialog({
  onClose,
  onSaved,
}: {
  onClose: () => void;
  onSaved: (row: Deduction) => void;
}) {
  const [date, setDate] = useState<string | null>(null);
  const [employeeId, setEmployeeId] = useState<string | null>(null);
  const [days, setDays] = useState('');
  const [reason, setReason] = useState('');
  const { loadEmployeeOptions } = useMemo(
    () => createLookupLoaders(LookupContext.PayDeductionTarget, { date }),
    [date],
  );
  const deductionDays = Number(days);

  return (
    <PayDeductionForm
      title="Add pay deduction"
      action="Add deduction"
      successTitle="Pay deduction added"
      isDirty={Boolean(date || employeeId || days.trim() || reason.trim())}
      canSubmit={Boolean(
        date && employeeId && isValidDeductionDays(deductionDays) && reason.trim(),
      )}
      onClose={onClose}
      onSaved={onSaved}
      save={() =>
        createDeduction({
          date: date!,
          employeeId: employeeId!,
          days: deductionDays,
          reason: reason.trim(),
        })
      }
    >
      {(busy) => (
        <>
          <div className="space-y-2">
            <Label htmlFor="pay-deduction-date">Date</Label>
            <DatePicker
              id="pay-deduction-date"
              value={date}
              disabled={busy}
              onChange={(value) => {
                setDate(value);
                setEmployeeId(null);
              }}
            />
          </div>
          <div className="space-y-2">
            <Label htmlFor="pay-deduction-employee">Employee</Label>
            <SearchSelect
              id="pay-deduction-employee"
              key={date}
              value={employeeId}
              onValueChange={setEmployeeId}
              loadOptions={loadEmployeeOptions}
              disabled={!date || busy}
              placeholder={date ? 'Select employee' : 'Set date first'}
              searchPlaceholder="Search employees…"
            />
          </div>
          <div className="space-y-2">
            <Label htmlFor="pay-deduction-days">Days</Label>
            <NumberInput
              id="pay-deduction-days"
              value={days}
              onChange={(event) => setDays(event.target.value)}
              min={0.01}
              max={1}
              step={0.01}
              required
              disabled={busy}
            />
            {days && !isValidDeductionDays(deductionDays) && (
              <p className="text-xs text-destructive">
                Enter 0.01 to 1 day, up to two decimal places.
              </p>
            )}
          </div>
          <div className="dialog-span-full space-y-2">
            <Label htmlFor="pay-deduction-reason">Reason</Label>
            <Textarea
              id="pay-deduction-reason"
              value={reason}
              onChange={(event) => setReason(event.target.value)}
              required
              disabled={busy}
            />
          </div>
        </>
      )}
    </PayDeductionForm>
  );
}

export function RevokePayDeductionDialog({
  deduction,
  onClose,
  onSaved,
}: {
  deduction: Deduction;
  onClose: () => void;
  onSaved: (row: Deduction) => void;
}) {
  const client = useQueryClient();
  const [reason, setReason] = useState('');

  return (
    <PayDeductionForm
      title="Revoke pay deduction"
      action="Revoke deduction"
      successTitle="Pay deduction revoked"
      isDirty={Boolean(reason.trim())}
      destructive
      canSubmit={Boolean(reason.trim() && deduction.id && deduction.concurrencyToken)}
      onClose={onClose}
      onSaved={onSaved}
      save={async () => {
        try {
          return await revokeDeduction(
            deduction.id!,
            { revocationReason: reason.trim() },
            {
              headers: { 'If-Match': deduction.concurrencyToken },
            },
          );
        } catch (error) {
          void refreshPayDeductions(client, [deduction.id!]);
          if (getErrorStatus(error) === 412) {
            throw new Error(
              'This deduction has changed. Close this dialog and review the latest version.',
              { cause: error },
            );
          }
          throw error;
        }
      }}
    >
      {(busy) => (
        <div className="dialog-span-full space-y-2">
          <Label htmlFor="pay-deduction-revocation-reason">Revocation reason</Label>
          <Textarea
            id="pay-deduction-revocation-reason"
            value={reason}
            onChange={(event) => setReason(event.target.value)}
            required
            disabled={busy}
          />
        </div>
      )}
    </PayDeductionForm>
  );
}

function PayDeductionForm({
  title,
  action,
  successTitle,
  canSubmit,
  isDirty,
  destructive = false,
  onClose,
  onSaved,
  save,
  children,
}: {
  title: string;
  action: string;
  successTitle: string;
  canSubmit: boolean;
  isDirty: boolean;
  destructive?: boolean;
  onClose: () => void;
  onSaved: (row: Deduction) => void;
  save: () => Promise<Deduction>;
  children: (busy: boolean) => ReactNode;
}) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!canSubmit || busy) return;
    setBusy(true);
    setError('');
    try {
      const row = await save();
      toast.add({ title: successTitle, type: 'success' });
      onSaved(row);
    } catch (error) {
      setError(getErrorMessage(error, 'Could not save pay deduction.'));
    } finally {
      setBusy(false);
    }
  }

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty,
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent
        layout={destructive ? 'one-column' : 'two-column'}
        aria-describedby={undefined}
      >
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
        </DialogHeader>
        <form className="dialog-form" onSubmit={submit}>
          <DialogBody>
            <DialogGrid>{children(busy)}</DialogGrid>
            {error && (
              <p role="alert" className="text-sm text-destructive">
                {error}
              </p>
            )}
          </DialogBody>
          <DialogFooter>
            <Button type="button" variant="outline" disabled={busy} onClick={requestClose}>
              Cancel
            </Button>
            <Button
              type="submit"
              variant={destructive ? 'destructive' : 'default'}
              disabled={!canSubmit || busy}
            >
              {busy ? 'Saving…' : action}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
