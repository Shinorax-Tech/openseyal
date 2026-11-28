import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { seyalFeaturesPayrollAdjustmentsBatchDeletePayrollAdjustmentEndpoint as deleteBatch } from '@/api/endpoints/payroll-adjustments/payroll-adjustments';
import type { SeyalFeaturesPayrollAdjustmentsPayrollAdjustmentResponse as Adjustment } from '@/api/models';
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
import { refreshAdjustments } from './adjustmentQueries';

export function PayrollAdjustmentBatchDialog({
  rows,
  onClose,
  onProcessed,
}: {
  rows: Adjustment[];
  onClose: () => void;
  onProcessed: () => void;
}) {
  const client = useQueryClient();
  const [busy, setBusy] = useState(false);
  const [result, setResult] = useState<BatchSummary | null>(null);
  const [error, setError] = useState('');
  const items = rows.map((row) => ({
    id: row.id!,
    ifMatch: row.concurrencyToken!,
    name: [
      row.employeeName || row.employeeCode || 'Employee',
      row.componentName,
      row.attributionDate,
    ]
      .filter(Boolean)
      .join(' · '),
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
      setError(getErrorMessage(error, 'Could not delete payroll adjustments.'));
    } finally {
      onProcessed();
      await refreshAdjustments(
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
              ? 'Adjustment deletion results'
              : `Delete ${items.length} payroll ${items.length === 1 ? 'adjustment' : 'adjustments'}?`}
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
