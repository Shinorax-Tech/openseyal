import { useState } from 'react';
import { isAxiosError } from 'axios';
import type { SeyalFeaturesCommonBatchOperationResponse } from '@/api/models';
import { batchRowFailures, batchSuccessKeys, type BatchRowFailure } from '@/lib/batchEditor';
import { parseBatchOperationResult } from '@/lib/batchOperations';
import { getErrorMessage } from '@/lib/errorUtils';
import type { BatchSummary } from '@/components/common/BatchResults';

export function useHrBatchEditor<T extends { key: string; name: string }>(initial: T[]) {
  const [rows, setRows] = useState(initial);
  const [busy, setBusy] = useState(false);
  const [dirty, setDirty] = useState(false);
  const [failures, setFailures] = useState<Record<string, BatchRowFailure>>({});
  const [result, setResult] = useState<BatchSummary | null>(null);
  const [error, setError] = useState('');
  const update = (key: string, patch: Partial<T>) => {
    setDirty(true);
    setRows((current) => current.map((row) => (row.key === key ? { ...row, ...patch } : row)));
  };
  const submit = async (
    save: (items: T[]) => Promise<SeyalFeaturesCommonBatchOperationResponse>,
    onSaved: () => Promise<unknown>,
  ) => {
    if (busy || !rows.length || Object.values(failures).some((failure) => failure.status === 412))
      return;
    setBusy(true);
    setError('');
    const submitted = [...rows];
    try {
      const response = await save(submitted);
      const keys = submitted.map((row) => row.key);
      const successful = batchSuccessKeys(response, keys);
      setResult(parseBatchOperationResult(response, submitted));
      setFailures(batchRowFailures(response, keys));
      setRows((current) => current.filter((row) => !successful.has(row.key)));
      setDirty(successful.size !== submitted.length);
      if (successful.size) await onSaved();
    } catch (err) {
      setError(getErrorMessage(err));
      if (isAxiosError(err) && err.response?.status === 412) {
        setFailures(
          Object.fromEntries(
            submitted.map((row) => [
              row.key,
              { status: 412, message: 'Reload and review this record before saving again.' },
            ]),
          ),
        );
      }
    } finally {
      setBusy(false);
    }
  };
  return {
    rows,
    setRows,
    busy,
    dirty,
    setDirty,
    failures,
    setFailures,
    result,
    error,
    setError,
    update,
    submit,
  };
}
