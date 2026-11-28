import type { QueryFilters, QueryKey } from '@tanstack/react-query';

/** Keep the authenticated profile and one-time bootstrap; discard all protected data. */
export function workspaceDataFilter(profileKey: QueryKey): QueryFilters {
  return {
    predicate: ({ queryKey }) =>
      queryKey[0] !== profileKey[0] && queryKey[0] !== 'workspace-bootstrap',
  };
}

/** Suppress repeated refreshes for the same failing request until access or its result changes. */
export function markDeniedRefresh(
  seen: Map<string, string>,
  url: string,
  fingerprint: string,
): boolean {
  if (seen.get(url) === fingerprint) return false;
  seen.set(url, fingerprint);
  return true;
}
