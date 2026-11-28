import type { QueryClient } from '@tanstack/react-query';

export async function refreshLeave(queryClient: QueryClient) {
  await queryClient.invalidateQueries({
    predicate: ({ queryKey }) =>
      typeof queryKey[0] === 'string' && /^\/api\/v1\/(?:leaves|payroll)(?:\/|$)/.test(queryKey[0]),
  });
}
