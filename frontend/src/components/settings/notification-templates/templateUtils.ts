import { isAxiosError } from 'axios';
import { seyalFeaturesNotificationsTemplatesGetTemplateBranchesEndpoint } from '@/api/endpoints/notifications-templating/notifications-templating';
import type { SearchSelectOption } from '@/components/common/SearchSelect';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';

export async function loadTemplateBranches(
  query: string,
  signal?: AbortSignal,
): Promise<SearchSelectOption[]> {
  const builder = createResourceQueryBuilder('NotificationTemplateBranches');
  if (query.trim())
    builder.addResourceCondition('name', ConditionalOperator.Contains, query.trim(), false);
  const result = await seyalFeaturesNotificationsTemplatesGetTemplateBranchesEndpoint(
    { page: 1, pageSize: 25, orderBy: 'name', filter: builder.build().filter },
    undefined,
    signal,
  );
  return (result.data ?? []).map((branch) => ({ value: branch.id!, label: branch.name ?? '' }));
}

export function templateFieldErrors(error: unknown): Record<string, string> {
  if (!isAxiosError<unknown>(error)) return {};
  const data = error.response?.data;
  if (!data || typeof data !== 'object' || !('errors' in data)) return {};
  const result: Record<string, string> = {};
  if (Array.isArray(data.errors)) {
    for (const item of data.errors) {
      if (
        item &&
        typeof item === 'object' &&
        'name' in item &&
        'reason' in item &&
        typeof item.name === 'string' &&
        typeof item.reason === 'string'
      ) {
        const key = item.name.charAt(0).toLowerCase() + item.name.slice(1);
        result[key] = item.reason;
      }
    }
  } else if (data.errors && typeof data.errors === 'object') {
    for (const [key, value] of Object.entries(data.errors)) {
      result[key.charAt(0).toLowerCase() + key.slice(1)] = Array.isArray(value)
        ? value.join(' ')
        : String(value);
    }
  }
  return result;
}

export function previewDocument(body: string): string {
  return `<!doctype html><html><head><meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; form-action 'none'; base-uri 'none'"><style>body{font:14px system-ui,sans-serif;padding:16px;overflow-wrap:anywhere}a{pointer-events:none}</style></head><body>${body}</body></html>`;
}
