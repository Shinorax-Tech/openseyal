import type { QueryClient } from '@tanstack/react-query';

export function invalidateRoleQueries(client: QueryClient) {
  return client.invalidateQueries({
    predicate: ({ queryKey }) => {
      const path = queryKey[0];
      return (
        typeof path === 'string' &&
        (path === '/api/v1/roles' ||
          path.startsWith('/api/v1/roles/') ||
          path === '/api/v1/me' ||
          path === '/api/v1/employees' ||
          path.startsWith('/api/v1/employees/'))
      );
    },
  });
}
