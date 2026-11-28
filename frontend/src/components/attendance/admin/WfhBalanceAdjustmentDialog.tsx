import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useEffect, useRef, useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { v7 as uuidv7 } from 'uuid';
import {
  seyalFeaturesAttendanceWfhAdjustWfhBalanceEndpoint,
  useSeyalFeaturesAttendanceWfhGetWfhBalanceEndpoint,
} from '@/api/endpoints/attendance-wfh/attendance-wfh';
import { usePermissions } from '@/hooks/usePermissions';
import { capability } from '@/lib/access/permissions';
import { getErrorMessage, getErrorStatus } from '@/lib/errorUtils';
import { getEnumLabel } from '@/schema';
import { NumberInput } from '@/components/common/NumberInput';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogBody,
  DialogFooter,
} from '@/components/ui/dialog';
import { toast } from '@/components/ui/toast';
import { formatWfhDate, formatWfhDays, invalidateWfhBalances } from './wfhBalanceUtils';

const directions = [
  { value: 'add', label: 'Add days' },
  { value: 'deduct', label: 'Deduct days' },
];

export function WfhBalanceAdjustmentDialog({
  employeeId,
  onClose,
}: {
  employeeId: string;
  onClose: () => void;
}) {
  const client = useQueryClient();
  const { check } = usePermissions();
  const rowQuery = useSeyalFeaturesAttendanceWfhGetWfhBalanceEndpoint(employeeId, {
    query: { staleTime: 0, refetchOnWindowFocus: false, refetchOnReconnect: false, retry: false },
  });
  const row = rowQuery.data;
  const [direction, setDirection] = useState('add');
  const [days, setDays] = useState('');
  const [error, setError] = useState('');
  const submission = useRef<{ fingerprint: string; key: string } | null>(null);
  const submitting = useRef(false);
  useEffect(() => {
    setDays('');
    submission.current = null;
  }, [row?.adjustmentToken]);
  const mutation = useMutation({
    mutationFn: ({ delta, token, key }: { delta: number; token: string; key: string }) =>
      seyalFeaturesAttendanceWfhAdjustWfhBalanceEndpoint(
        employeeId,
        { days: delta },
        {
          headers: { 'If-Match': token, 'Idempotency-Key': key },
        },
      ),
    retry: false,
  });
  const permission = check('attendance.manage');
  const access = permission.allowed
    ? capability(row?.canAdjust, row?.adjustDenialReason ?? undefined)
    : permission;
  const amount = Number(days);
  const validAmount = /^\d+(?:\.\d{1,2})?$/.test(days) && Number.isFinite(amount) && amount > 0;
  const delta = direction === 'deduct' ? -amount : amount;
  const projected =
    validAmount && row?.availableDays != null
      ? Math.round((row.availableDays + delta) * 100) / 100
      : null;
  const validation =
    days && !validAmount
      ? 'Enter a positive number with up to two decimal places.'
      : projected != null && projected < 0
        ? 'The deduction exceeds the available days.'
        : '';
  const busy = mutation.isPending || rowQuery.isFetching;
  const clearSubmission = () => {
    submission.current = null;
    setError('');
  };

  const save = async (event: React.FormEvent) => {
    event.preventDefault();
    if (
      submitting.current ||
      busy ||
      !access.allowed ||
      !row?.adjustmentToken ||
      !validAmount ||
      validation
    )
      return;
    submitting.current = true;
    setError('');
    const fingerprint = JSON.stringify([employeeId, row.adjustmentToken, delta]);
    if (submission.current?.fingerprint !== fingerprint)
      submission.current = { fingerprint, key: uuidv7() };
    try {
      await mutation.mutateAsync({
        delta,
        token: row.adjustmentToken,
        key: submission.current.key,
      });
      await invalidateWfhBalances(client);
      toast.add({ title: 'WFH balance updated', type: 'success' });
      onClose();
    } catch (caught: unknown) {
      if (getErrorStatus(caught) === 412) {
        setDays('');
        submission.current = null;
        setError(
          'The balance or policy changed. Review the latest balance and enter the adjustment again.',
        );
        await invalidateWfhBalances(client);
      } else {
        setError(getErrorMessage(caught, 'Could not update the balance. Please try again.'));
      }
    } finally {
      submitting.current = false;
    }
  };

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: Boolean(days.trim()) || direction !== 'add',
    disabled: mutation.isPending,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="one-column">
        <DialogHeader>
          <DialogTitle>Adjust WFH balance</DialogTitle>
        </DialogHeader>
        <form className="dialog-form" onSubmit={save}>
          <DialogBody className="space-y-4">
            {rowQuery.isFetching ? (
              <p role="status">Loading balance…</p>
            ) : rowQuery.isError ? (
              <div role="alert" className="space-y-2">
                <p>{getErrorMessage(rowQuery.error, 'Could not load the balance.')}</p>
                <Button type="button" variant="outline" onClick={() => void rowQuery.refetch()}>
                  Try again
                </Button>
              </div>
            ) : (
              row && (
                <>
                  <div>
                    <p className="font-medium">{row.employeeName}</p>
                    <p className="text-sm text-muted-foreground">{row.employeeCode}</p>
                  </div>
                  <p className="text-sm text-muted-foreground">
                    {row.period ? getEnumLabel('WfhBalances', 'period', row.period) : '-'} ·{' '}
                    {formatWfhDate(row.periodStart)} – {formatWfhDate(row.periodEnd)}
                  </p>
                  <dl className="grid grid-cols-2 gap-2 text-sm">
                    {(
                      [
                        ['Allotted', row.allottedDays],
                        ['Adjustments', row.adjustmentDays],
                        ['Used', row.usedDays],
                        ['Pending', row.pendingDays],
                        ['Available', row.availableDays],
                      ] as const
                    ).map(([label, value]) => (
                      <div key={label}>
                        <dt className="text-muted-foreground">{label}</dt>
                        <dd className="font-medium tabular-nums">{formatWfhDays(value)}</dd>
                      </div>
                    ))}
                  </dl>
                  {!access.allowed && (
                    <p role="status" className="text-sm text-muted-foreground">
                      {access.reason}
                    </p>
                  )}
                  <div className="space-y-2">
                    <Label htmlFor="wfh-direction">Adjustment</Label>
                    <Select
                      value={direction}
                      onValueChange={(value) => {
                        if (value) {
                          setDirection(value);
                          clearSubmission();
                        }
                      }}
                      disabled={busy || !access.allowed}
                    >
                      <SelectTrigger id="wfh-direction">
                        <SelectValue>
                          {directions.find((option) => option.value === direction)?.label}
                        </SelectValue>
                      </SelectTrigger>
                      <SelectContent>
                        {directions.map((option) => (
                          <SelectItem key={option.value} value={option.value}>
                            {option.label}
                          </SelectItem>
                        ))}
                      </SelectContent>
                    </Select>
                  </div>
                  <div className="space-y-2">
                    <Label htmlFor="wfh-days">Days</Label>
                    <NumberInput
                      id="wfh-days"
                      value={days}
                      min="0.5"
                      step="0.5"
                      required
                      disabled={busy || !access.allowed}
                      aria-invalid={Boolean(validation)}
                      aria-describedby="wfh-adjustment-feedback"
                      onChange={(event) => {
                        setDays(event.target.value);
                        clearSubmission();
                      }}
                    />
                  </div>
                  <p className="text-sm" aria-live="polite">
                    Available after adjustment:{' '}
                    <strong className="tabular-nums">{formatWfhDays(projected)}</strong>
                  </p>
                </>
              )
            )}
            <div id="wfh-adjustment-feedback" aria-live="polite">
              {(error || validation) && (
                <p role="alert" className="text-sm text-destructive">
                  {error || validation}
                </p>
              )}
            </div>
          </DialogBody>
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              disabled={mutation.isPending}
              onClick={requestClose}
            >
              Cancel
            </Button>
            <Button
              type="submit"
              access={access}
              disabled={
                busy ||
                rowQuery.isError ||
                !row?.adjustmentToken ||
                !validAmount ||
                Boolean(validation)
              }
            >
              {mutation.isPending ? 'Saving…' : 'Save adjustment'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
