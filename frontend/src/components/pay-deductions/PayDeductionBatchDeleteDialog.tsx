import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { seyalFeaturesPayrollPayDeductionsBatchDeletePayDeductionEndpoint as deleteBatch } from '@/api/endpoints/pay-deductions-lop/pay-deductions-lop';
import type { SeyalFeaturesPayrollPayDeductionsPayDeductionResponse as Deduction } from '@/api/models';
import { BatchResults, type BatchSummary } from '@/components/common/BatchResults';
import { Button } from '@/components/ui/button';
import {
  Dialog,
  DialogBody,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { parseBatchOperationResult } from '@/lib/batchOperations';
import { getErrorMessage } from '@/lib/errorUtils';
import { refreshPayDeductions } from './payDeductionQueries';

export function PayDeductionBatchDeleteDialog({
  rows,
  onProcessed,
  onClose,
}: {
  rows: Deduction[];
  onProcessed: () => void;
  onClose: () => void;
}) {
  const client = useQueryClient();
  const [busy, setBusy] = useState(false);
  const [result, setResult] = useState<BatchSummary | null>(null);
  const [error, setError] = useState('');
  const items = rows.map((row) => ({
    id: row.id!,
    name: [
      row.employeeName || row.employeeCode || 'Employee',
      row.date,
      row.days == null ? null : `${row.days} d`,
    ]
      .filter(Boolean)
      .join(' · '),
    ifMatch: row.concurrencyToken!,
  }));

  async function confirm() {
    if (busy || result || !items.length) return;
    setBusy(true);
    try {
      const response = await deleteBatch({
        items: items.map(({ id, ifMatch }) => ({ id, ifMatch })),
      });
      setResult(parseBatchOperationResult(response, items));
    } catch (error) {
      setError(getErrorMessage(error, 'Could not delete pay deductions.'));
    } finally {
      onProcessed();
      await refreshPayDeductions(
        client,
        items.map(({ id }) => id),
      );
      setBusy(false);
    }
  }

  return (
    <Dialog
      open
      onOpenChange={(open) => {
        if (!open && !busy) onClose();
      }}
    >
      <DialogContent layout="one-column" aria-describedby={undefined}>
        <DialogHeader>
          <DialogTitle>
            {result
              ? 'Pay deduction deletion results'
              : `Delete ${items.length} pay ${items.length === 1 ? 'deduction' : 'deductions'}?`}
          </DialogTitle>
        </DialogHeader>
        <DialogBody>
          {result ? (
            <BatchResults result={result} />
          ) : error ? (
            <p role="alert" className="text-sm text-destructive">
              {error}
            </p>
          ) : (
            <ul className="space-y-2 text-sm">
              {items.map(({ id, name }) => (
                <li key={id}>{name}</li>
              ))}
            </ul>
          )}
        </DialogBody>
        <DialogFooter>
          <Button variant="outline" disabled={busy} onClick={onClose}>
            {result || error ? 'Close' : 'Cancel'}
          </Button>
          {!result && !error && (
            <Button variant="destructive" disabled={busy} onClick={() => void confirm()}>
              {busy ? 'Deleting…' : 'Delete'}
            </Button>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
