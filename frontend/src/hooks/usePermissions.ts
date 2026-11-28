import { useMemo } from 'react';
import { useSeyalFeaturesIdentityProfileGetMeEndpoint } from '@/api/endpoints/identity-access/identity-access';
import { canAccessScreen } from '@/lib/access/screens';
import { allowed, denied, createPermissions } from '@/lib/access/permissions';

export function usePermissions() {
  const { data, isPending, isError } = useSeyalFeaturesIdentityProfileGetMeEndpoint();
  return useMemo(() => {
    const permissions = createPermissions(isError ? undefined : data);
    return {
      ...permissions,
      check: (...args: Parameters<typeof permissions.check>) => {
        const mutation = !args[0].endsWith('.read');
        return { ...permissions.check(...args), mutation };
      },
      screen: (path: string) => ({
        ...(canAccessScreen(path, isError ? undefined : data)
          ? allowed
          : denied('You do not have access to this page.')),
        mutation: false,
      }),
      profile: data,
      status: isPending ? ('loading' as const) : isError ? ('error' as const) : ('ready' as const),
    };
  }, [data, isPending, isError]);
}
