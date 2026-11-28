import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useCallback, useEffect, useRef, useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { v7 as uuidv7 } from 'uuid';
import {
  getSeyalFeaturesLeaveManagementBalancesGetBalancesEndpointQueryKey,
  getSeyalFeaturesLeaveManagementBalancesGetMyBalancesEndpointQueryKey,
  getSeyalFeaturesLeaveManagementTransactionsGetMyTransactionsEndpointQueryKey,
  getSeyalFeaturesLeaveManagementTransactionsGetTransactionsEndpointQueryKey,
  seyalFeaturesLeaveManagementBalancesSetBalanceEndpoint,
  useSeyalFeaturesLeaveManagementBalancesGetBalanceEndpoint,
} from '@/api/endpoints/leave-management/leave-management';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { usePermissions } from '@/hooks/usePermissions';
import { capability } from '@/lib/access/permissions';
import { getErrorMessage, getErrorStatus } from '@/lib/errorUtils';
import { getEnumLabel, getFieldOptions } from '@/schema';
import { NumberInput } from '@/components/common/NumberInput';
import { SearchSelect } from '@/components/common/SearchSelect';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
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

const directions = [
  { value: 'add', label: 'Add days' },
  { value: 'deduct', label: 'Deduct days' },
];

const formatDays = (value: number | null | undefined) => {
  if (value == null || !Number.isFinite(value)) return '-';
  return Number.isInteger(value) ? String(value) : value.toFixed(2).replace(/\.?0+$/, '');
};

export function LeaveBalanceAdjustmentDialog({
  balanceId,
  onClose,
}: {
  balanceId?: string | null;
  onClose: () => void;
}) {
  const client = useQueryClient();
  const { check } = usePermissions();
  const isEditing = Boolean(balanceId);

  const rowQuery = useSeyalFeaturesLeaveManagementBalancesGetBalanceEndpoint(balanceId ?? '', {
    query: {
      enabled: isEditing,
      staleTime: 0,
      refetchOnWindowFocus: false,
      refetchOnReconnect: false,
      retry: false,
    },
  });
  const row = isEditing ? rowQuery.data : undefined;

  const [employeeId, setEmployeeId] = useState('');
  const [leaveType, setLeaveType] = useState('');
  const [direction, setDirection] = useState('add');
  const [days, setDays] = useState('');
  const [note, setNote] = useState('');
  const [error, setError] = useState('');
  const submission = useRef<{ fingerprint: string; key: string } | null>(null);
  const submitting = useRef(false);

  const leaveOptions = getFieldOptions('LeaveBalances', 'leaveType');
  const employeeLoader = useCallback(
    (text: string, signal?: AbortSignal) =>
      createLookupLoaders(LookupContext.LeaveBalanceTarget).loadEmployeeOptions(text, signal),
    [],
  );

  useEffect(() => {
    submission.current = null;
  }, [row?.concurrencyToken]);

  const mutation = useMutation({
    mutationFn: ({
      targetEmployeeId,
      targetLeaveType,
      delta,
      noteText,
      token,
      key,
    }: {
      targetEmployeeId: string;
      targetLeaveType: string;
      delta: number;
      noteText: string;
      token?: string;
      key: string;
    }) =>
      seyalFeaturesLeaveManagementBalancesSetBalanceEndpoint(
        targetEmployeeId,
        {
          leaveType: targetLeaveType as never,
          days: delta,
          note: noteText || null,
        },
        {
          skipCachedConcurrency: true,
          headers: {
            ...(token ? { 'If-Match': token } : {}),
            'Idempotency-Key': key,
          },
        },
      ),
    retry: false,
  });

  const permission = check('leaves.manage');
  const access =
    isEditing && permission.allowed
      ? capability(row?.canEdit, row?.editDenialReason ?? undefined)
      : permission;

  const amount = Number(days);
  const validAmount = /^\d+(?:\.\d{1,2})?$/.test(days) && Number.isFinite(amount) && amount > 0;
  const delta = direction === 'deduct' ? -amount : amount;
  const currentAvailable = isEditing ? (row?.availableBalance ?? 0) : 0;
  const projected =
    validAmount && (!isEditing || row != null)
      ? Math.round((currentAvailable + delta) * 100) / 100
      : null;

  const validation =
    days && !validAmount
      ? 'Enter a positive number with up to two decimal places.'
      : projected != null && projected < 0
        ? 'The deduction exceeds the available days.'
        : '';

  const busy = mutation.isPending || (isEditing && rowQuery.isFetching);

  const clearSubmission = () => {
    submission.current = null;
    setError('');
  };

  const targetEmployeeId = isEditing ? (row?.employeeId ?? '') : employeeId;
  const targetLeaveType = isEditing ? String(row?.leaveType ?? '') : leaveType;

  const refresh = () =>
    Promise.all([
      client.invalidateQueries({
        queryKey: getSeyalFeaturesLeaveManagementBalancesGetBalancesEndpointQueryKey(),
      }),
      client.invalidateQueries({
        queryKey: getSeyalFeaturesLeaveManagementBalancesGetMyBalancesEndpointQueryKey(),
      }),
      client.invalidateQueries({
        queryKey: getSeyalFeaturesLeaveManagementTransactionsGetTransactionsEndpointQueryKey(),
      }),
      client.invalidateQueries({
        queryKey: getSeyalFeaturesLeaveManagementTransactionsGetMyTransactionsEndpointQueryKey(),
      }),
    ]);

  const save = async (event: React.FormEvent) => {
    event.preventDefault();
    if (
      submitting.current ||
      busy ||
      !access.allowed ||
      !targetEmployeeId ||
      !targetLeaveType ||
      (isEditing && !row?.concurrencyToken) ||
      !validAmount ||
      validation
    )
      return;

    submitting.current = true;
    setError('');
    const fingerprint = JSON.stringify([
      targetEmployeeId,
      targetLeaveType,
      row?.concurrencyToken ?? null,
      delta,
      note,
    ]);
    if (submission.current?.fingerprint !== fingerprint)
      submission.current = { fingerprint, key: uuidv7() };

    try {
      await mutation.mutateAsync({
        targetEmployeeId,
        targetLeaveType,
        delta,
        noteText: note,
        token: row?.concurrencyToken ?? undefined,
        key: submission.current.key,
      });
      await refresh();
      toast.add({ title: 'Leave balance updated', type: 'success' });
      onClose();
    } catch (caught: unknown) {
      if (getErrorStatus(caught) === 412) {
        submission.current = null;
        setError(
          'The balance changed. Review the latest balance before submitting your adjustment.',
        );
        await refresh();
        if (isEditing) await rowQuery.refetch();
      } else {
        setError(getErrorMessage(caught, 'Could not update the balance. Please try again.'));
      }
    } finally {
      submitting.current = false;
    }
  };

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: Boolean(days.trim() || note.trim() || employeeId || leaveType) || direction !== 'add',
    disabled: mutation.isPending,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="one-column">
        <DialogHeader>
          <DialogTitle>Adjust leave balance</DialogTitle>
        </DialogHeader>
        <form className="dialog-form" onSubmit={save}>
          <DialogBody className="space-y-4">
            {isEditing && rowQuery.isFetching ? (
              <p role="status">Loading balance…</p>
            ) : isEditing && rowQuery.isError ? (
              <div role="alert" className="space-y-2">
                <p>{getErrorMessage(rowQuery.error, 'Could not load the balance.')}</p>
                <Button type="button" variant="outline" onClick={() => void rowQuery.refetch()}>
                  Try again
                </Button>
              </div>
            ) : (
              <>
                {isEditing && row ? (
                  <>
                    <div>
                      <p className="font-medium">{row.employeeName}</p>
                      <p className="text-sm text-muted-foreground">{row.employeeCode}</p>
                    </div>
                    <p className="text-sm text-muted-foreground">
                      {getEnumLabel('LeaveBalances', 'leaveType', String(row.leaveType))}
                    </p>
                    <dl className="grid grid-cols-3 gap-2 text-sm">
                      {(
                        [
                          ['Accrued', row.accruedBalance],
                          ['Pending', row.pendingDays],
                          ['Available', row.availableBalance],
                        ] as const
                      ).map(([label, value]) => (
                        <div key={label}>
                          <dt className="text-muted-foreground">{label}</dt>
                          <dd className="font-medium tabular-nums">{formatDays(value)}</dd>
                        </div>
                      ))}
                    </dl>
                  </>
                ) : (
                  <>
                    <div className="space-y-2">
                      <Label>Employee</Label>
                      <SearchSelect
                        value={employeeId || null}
                        onValueChange={(value) => {
                          setEmployeeId(value ?? '');
                          clearSubmission();
                        }}
                        loadOptions={employeeLoader}
                        disabled={busy || !access.allowed}
                        placeholder="Select employee"
                      />
                    </div>
                    <div className="space-y-2">
                      <Label htmlFor="leave-type">Leave type</Label>
                      <Select
                        value={leaveType}
                        onValueChange={(value) => {
                          setLeaveType(value ?? '');
                          clearSubmission();
                        }}
                        disabled={busy || !access.allowed}
                      >
                        <SelectTrigger id="leave-type">
                          <SelectValue placeholder="Select leave type">
                            {leaveOptions.find((option) => option.value === leaveType)?.label}
                          </SelectValue>
                        </SelectTrigger>
                        <SelectContent>
                          {leaveOptions.map((option) => (
                            <SelectItem key={option.value} value={option.value}>
                              {option.label}
                            </SelectItem>
                          ))}
                        </SelectContent>
                      </Select>
                    </div>
                  </>
                )}

                {!access.allowed && (
                  <p role="status" className="text-sm text-muted-foreground">
                    {access.reason}
                  </p>
                )}

                <div className="space-y-2">
                  <Label htmlFor="leave-direction">Adjustment</Label>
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
                    <SelectTrigger id="leave-direction">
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
                  <Label htmlFor="leave-days">Days</Label>
                  <NumberInput
                    id="leave-days"
                    value={days}
                    min="0.5"
                    step="0.5"
                    required
                    disabled={busy || !access.allowed}
                    aria-invalid={Boolean(validation)}
                    aria-describedby="leave-adjustment-feedback"
                    onChange={(event) => {
                      setDays(event.target.value);
                      clearSubmission();
                    }}
                  />
                </div>

                <div className="space-y-2">
                  <Label htmlFor="leave-note">Adjustment note</Label>
                  <Textarea
                    id="leave-note"
                    value={note}
                    maxLength={1024}
                    disabled={busy || !access.allowed}
                    onChange={(event) => {
                      setNote(event.target.value);
                      clearSubmission();
                    }}
                  />
                </div>

                {isEditing && (
                  <p className="text-sm" aria-live="polite">
                    Available after adjustment:{' '}
                    <strong className="tabular-nums">{formatDays(projected)}</strong>
                  </p>
                )}
              </>
            )}
            <div id="leave-adjustment-feedback" aria-live="polite">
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
                (isEditing && (rowQuery.isError || !row?.concurrencyToken)) ||
                !targetEmployeeId ||
                !targetLeaveType ||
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
