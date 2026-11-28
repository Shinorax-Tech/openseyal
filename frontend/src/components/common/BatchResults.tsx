import type { parseBatchOperationResult } from '@/lib/batchOperations';

export type BatchSummary = ReturnType<typeof parseBatchOperationResult>;

export function BatchResults({ result }: { result: BatchSummary | null }) {
  if (!result) return null;
  return (
    <section aria-live="polite" className="space-y-2 rounded-xl border p-4 text-sm">
      <p>
        {result.successCount} succeeded · {result.failureCount} failed
      </p>
      <ul className="max-h-48 space-y-1 overflow-y-auto text-xs">
        {result.items.map((item, index) => (
          <li
            key={`${item.id ?? index}-${item.success}`}
            className={item.success ? 'text-success' : 'text-destructive'}
          >
            <strong>{item.name}</strong>: {item.success ? 'Succeeded' : item.errorMessage}
          </li>
        ))}
      </ul>
    </section>
  );
}
