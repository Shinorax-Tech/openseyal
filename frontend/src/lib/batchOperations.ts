import { SeyalFeaturesCommonBatchOperationResponse } from '@/api/models';

export interface BatchItemSummary {
  id?: string;
  name?: string;
  status?: number;
  success?: boolean;
  errorMessage?: string;
}

export function parseBatchOperationResult(
  response: SeyalFeaturesCommonBatchOperationResponse,
  originalItems: Array<{ id?: string; name?: string }>,
): {
  totalProcessed: number;
  successCount: number;
  failureCount: number;
  items: BatchItemSummary[];
} {
  const successful = response.successful || [];
  const failed = response.failed || [];
  const totalProcessed = response.totalProcessed ?? successful.length + failed.length;

  const results: BatchItemSummary[] = [];

  // Index original items by ID for reliable lookups across multi-status responses
  const itemById = new Map<string, { id?: string; name?: string }>();
  originalItems.forEach((item) => {
    if (item.id) {
      itemById.set(item.id, item);
    }
  });

  // Map successes
  successful.forEach((s) => {
    const item =
      (s.id && itemById.get(s.id)) || (s.index !== undefined ? originalItems[s.index] : undefined);
    results.push({
      id: s.id || item?.id,
      name: item?.name || `Item #${(s.index ?? 0) + 1}`,
      status: s.status ?? 200,
      success: true,
    });
  });

  // Map failures
  failed.forEach((f) => {
    const failureId = (f as { id?: string }).id;
    const item =
      (failureId && itemById.get(failureId)) ||
      (f.index !== undefined ? originalItems[f.index] : undefined);
    let errorMessage = 'Operation failed';
    if (f.errors && Object.keys(f.errors).length > 0) {
      errorMessage = Object.entries(f.errors)
        .map(([k, v]) => (k !== 'General' && k !== '' ? `${k}: ${v.join(', ')}` : v.join(', ')))
        .join('; ');
    } else if (f.status === 409) {
      errorMessage = 'Cannot delete: Active employees or subordinate child dependencies exist.';
    } else if (f.status === 412) {
      errorMessage = 'Concurrency Conflict: Record was modified by another administrator.';
    }

    results.push({
      id: failureId || item?.id,
      name: item?.name || `Item #${(f.index ?? 0) + 1}`,
      status: f.status ?? 400,
      success: false,
      errorMessage,
    });
  });

  return {
    totalProcessed,
    successCount: successful.length,
    failureCount: failed.length,
    items: results,
  };
}
