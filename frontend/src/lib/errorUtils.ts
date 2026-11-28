function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null;
}

export function getErrorStatus(error: unknown): number | undefined {
  if (!isRecord(error) || !isRecord(error.response)) return undefined;
  return typeof error.response.status === 'number' ? error.response.status : undefined;
}

export function getErrorMessage(err: unknown, fallback = 'An unexpected error occurred.'): string {
  if (typeof err === 'string') return err;
  if (!isRecord(err)) return fallback;

  const data =
    isRecord(err.response) && isRecord(err.response.data) ? err.response.data : undefined;
  for (const value of [data?.detail, data?.message, data?.title]) {
    if (typeof value === 'string' && value.trim()) return value;
  }

  if (isRecord(data?.errors)) {
    const messages = Object.values(data.errors)
      .flatMap((value) => (Array.isArray(value) ? value : [value]))
      .filter((value): value is string => typeof value === 'string' && Boolean(value.trim()));
    if (messages.length) return messages.join('; ');
  }

  return typeof err.message === 'string' && err.message.trim() ? err.message : fallback;
}
