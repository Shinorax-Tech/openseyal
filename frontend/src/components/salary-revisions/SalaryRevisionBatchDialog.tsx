import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { seyalFeaturesPayrollSalaryRevisionsBatchApproveSalaryRevisionEndpoint as approveBatch } from '@/api/endpoints/salary-revisions/salary-revisions';
import type { SeyalFeaturesPayrollSalaryRevisionsSalaryRevisionResponse as Revision } from '@/api/models';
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
import { refreshRevisions } from './revisionAccess';

export function SalaryRevisionBatchDialog({
  rows,
  onClose,
  onProcessed,
}: {
  rows: Revision[];
  onClose: () => void;
  onProcessed: () => void;
}) {
  const client = useQueryClient();
  const [busy, setBusy] = useState(false);
  const [result, setResult] = useState<BatchSummary | null>(null);
  const [error, setError] = useState('');
  const [orderedRows] = useState(() =>
    [...rows].sort((a, b) => (a.effectiveFrom ?? '').localeCompare(b.effectiveFrom ?? '')),
  );
  const names = orderedRows.map((row) => ({
    id: row.id!,
    name: [row.employeeName || row.employeeCode || 'Employee', row.effectiveFrom]
      .filter(Boolean)
      .join(' · '),
  }));

  async function confirm() {
    if (busy || result) return;
    setBusy(true);
    setError('');
    try {
      const response = await approveBatch({
        items: orderedRows.map((row) => ({ id: row.id!, ifMatch: row.concurrencyToken! })),
      });
      setResult(parseBatchOperationResult(response, names));
      onProcessed();
      await refreshRevisions(
        client,
        names.map(({ id }) => id),
        Boolean(response.successful?.length),
      );
    } catch (error) {
      setError(getErrorMessage(error, 'Could not approve revisions.'));
      onProcessed();
      await refreshRevisions(
        client,
        names.map(({ id }) => id),
        true,
      );
    } finally {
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
            Approve {orderedRows.length} salary{' '}
            {orderedRows.length === 1 ? 'revision' : 'revisions'}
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
              {names.map(({ id, name }) => (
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
            <Button disabled={busy} onClick={() => void confirm()}>
              {busy ? 'Approving…' : 'Approve'}
            </Button>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
