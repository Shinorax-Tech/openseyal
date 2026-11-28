import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState, type FormEvent } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  seyalFeaturesPayrollFbpDeclarationsApproveFbpDeclarationEndpoint as approveOne,
  seyalFeaturesPayrollFbpDeclarationsBatchApproveFbpDeclarationEndpoint as approveBatch,
  seyalFeaturesPayrollFbpDeclarationsRejectFbpDeclarationEndpoint as rejectOne,
} from '@/api/endpoints/fbp-declarations/fbp-declarations';
import { BatchResults, type BatchSummary } from '@/components/common/BatchResults';
import { NumberInput } from '@/components/common/NumberInput';
import { Field, FormError } from '@/components/leaves/earned/EarnedFields';
import { formatSalaryAmount } from '@/components/salaries/SalaryDetails';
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
import { Textarea } from '@/components/ui/textarea';
import { toast } from '@/components/ui/toast';
import { parseBatchOperationResult } from '@/lib/batchOperations';
import { getErrorStatus } from '@/lib/errorUtils';
import { refreshFbp, type Declaration } from './fbpQueries';

type Props = { onClose: () => void } & (
  | { action: 'approve' | 'reject'; declaration: Declaration; rows?: never; onProcessed?: never }
  | { action: 'batch'; declaration?: never; rows: Declaration[]; onProcessed: () => void }
);

const maxRejectionReasonLength = 2000;

export function FbpDecisionDialog({ action, declaration, rows, onClose, onProcessed }: Props) {
  const client = useQueryClient();
  const [busy, setBusy] = useState(false);
  const [stale, setStale] = useState(false);
  const [reason, setReason] = useState('');
  const [error, setError] = useState<unknown>(null);
  const [result, setResult] = useState<BatchSummary | null>(null);
  const items = declaration?.allocations ?? [];
  const [initialAmounts] = useState(() => items.map((item) => String(item.declaredAmount ?? '')));
  const [amounts, setAmounts] = useState(initialAmounts);
  const batch = rows?.flatMap((row) =>
    row.id && row.concurrencyToken
      ? [
          {
            id: row.id,
            ifMatch: row.concurrencyToken,
            name: [row.employeeName || row.employeeCode || 'Employee', row.fiscalYear]
              .filter(Boolean)
              .join(' · '),
          },
        ]
      : [],
  );
  const rejectionReason = reason.trim();
  const invalidReason =
    action === 'reject' && (!rejectionReason || rejectionReason.length > maxRejectionReasonLength);
  const invalidAmount =
    action === 'approve' &&
    items.some((item, index) => {
      const amount = Number(amounts[index]);
      return (
        amounts[index]?.trim() === '' ||
        !Number.isFinite(amount) ||
        amount < 0 ||
        amount > (item.declaredAmount ?? 0)
      );
    });
  const title =
    action === 'approve'
      ? 'Approve FBP declaration'
      : action === 'reject'
        ? 'Reject FBP declaration'
        : result
          ? 'Approval results'
          : `Approve ${batch?.length ?? 0} declarations?`;

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || stale || result || invalidAmount || invalidReason) return;
    setBusy(true);
    setError(null);
    try {
      if (action === 'batch' && batch?.length) {
        const response = await approveBatch({
          items: batch.map(({ id, ifMatch }) => ({ id, ifMatch })),
        });
        setResult(parseBatchOperationResult(response, batch));
        onProcessed?.();
      } else if (declaration?.id && declaration.concurrencyToken) {
        const options = { headers: { 'If-Match': declaration.concurrencyToken } };
        if (action === 'reject') {
          await rejectOne(declaration.id, { reason: rejectionReason }, options);
        } else {
          const allocations = items.flatMap((item, index) => {
            const approvedAmount = Number(amounts[index]);
            return item.reimbursementComponentId && approvedAmount !== item.declaredAmount
              ? [{ reimbursementComponentId: item.reimbursementComponentId, approvedAmount }]
              : [];
          });
          await approveOne(declaration.id, { allocations }, options);
        }
        toast.add({
          type: 'success',
          title: action === 'reject' ? 'Declaration rejected' : 'Declaration approved',
        });
        onClose();
      }
    } catch (error) {
      setError(error);
      const status = getErrorStatus(error);
      if (action === 'batch' || status === 404 || status === 409 || status === 412) {
        setStale(true);
        onProcessed?.();
      }
    } finally {
      await refreshFbp(client);
      setBusy(false);
    }
  }

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      !result &&
      (Boolean(reason.trim()) || JSON.stringify(amounts) !== JSON.stringify(initialAmounts)),
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent
        layout={action === 'approve' ? 'two-column' : 'one-column'}
        aria-describedby={undefined}
      >
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
        </DialogHeader>
        <form className="dialog-form" onSubmit={submit}>
          <DialogBody className="space-y-4">
            {declaration && (
              <p className="text-sm font-medium">
                {[declaration.employeeName, declaration.fiscalYear].filter(Boolean).join(' · ')}
              </p>
            )}
            {action === 'approve' && items.length > 0 && (
              <DialogGrid>
                {items.map((item, index) => (
                  <Field
                    key={index}
                    label={`${item.reimbursementComponentName || 'Component'} · Declared ${formatSalaryAmount(item.declaredAmount)}`}
                  >
                    {(id) => (
                      <NumberInput
                        id={id}
                        aria-label={`Approved amount for ${item.reimbursementComponentName || `allocation ${index + 1}`}`}
                        value={amounts[index]}
                        min={0}
                        max={item.declaredAmount}
                        step={0.01}
                        required
                        disabled={busy || stale || !item.reimbursementComponentId}
                        onChange={(event) => {
                          const amount = event.target.value;
                          setAmounts((current) =>
                            current.map((value, itemIndex) =>
                              itemIndex === index ? amount : value,
                            ),
                          );
                        }}
                      />
                    )}
                  </Field>
                ))}
              </DialogGrid>
            )}
            {action === 'reject' && (
              <DialogGrid columns={1}>
                <Field label="Rejection reason">
                  {(id) => (
                    <Textarea
                      id={id}
                      required
                      maxLength={maxRejectionReasonLength}
                      disabled={busy || stale}
                      value={reason}
                      onChange={(event) => setReason(event.target.value)}
                    />
                  )}
                </Field>
              </DialogGrid>
            )}
            {result ? (
              <BatchResults result={result} />
            ) : (
              batch &&
              !error && (
                <ul className="space-y-2 text-sm">
                  {batch.map(({ id, name }) => (
                    <li key={id}>{name}</li>
                  ))}
                </ul>
              )
            )}
            <FormError error={error} fallback="Could not update the declaration." />
          </DialogBody>
          <DialogFooter>
            <Button type="button" variant="outline" disabled={busy} onClick={requestClose}>
              {result || stale ? 'Close' : 'Cancel'}
            </Button>
            {!result && !stale && (
              <Button
                type="submit"
                variant={action === 'reject' ? 'destructive' : 'default'}
                disabled={
                  busy || invalidAmount || invalidReason || (action === 'batch' && !batch?.length)
                }
              >
                {busy
                  ? 'Working…'
                  : action === 'reject'
                    ? 'Reject'
                    : action === 'batch'
                      ? 'Approve declared amounts'
                      : 'Approve'}
              </Button>
            )}
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
