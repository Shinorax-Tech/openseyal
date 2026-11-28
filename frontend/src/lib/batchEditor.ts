import type { SeyalFeaturesCommonBatchOperationResponse as BatchResponse } from '@/api/models';

export interface BatchRowFailure {
  status?: number;
  message: string;
}

export function batchRowFailures(
  response: BatchResponse,
  keys: string[],
): Record<string, BatchRowFailure> {
  const failures: Record<string, BatchRowFailure> = {};
  for (const failure of response.failed ?? []) {
    const key = failure.index === undefined ? undefined : keys[failure.index];
    if (!key) continue;
    failures[key] = {
      status: failure.status,
      message:
        Object.entries(failure.errors ?? {})
          .map(([field, messages]) => `${field}: ${messages.join(' ')}`)
          .join('; ') || 'This item could not be saved.',
    };
  }
  return failures;
}

export function batchSuccessKeys(response: BatchResponse, keys: string[]): Set<string> {
  return new Set(
    (response.successful ?? []).flatMap((item) =>
      item.index !== undefined && keys[item.index] ? [keys[item.index]] : [],
    ),
  );
}

export function ifMatch(token?: string): string {
  return token ? `"${token.replace(/^"|"$/g, '')}"` : '';
}
