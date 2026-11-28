import { queryOptions, type QueryClient } from '@tanstack/react-query';
import {
  getSeyalFeaturesIdentityProfileGetMeEndpointQueryOptions,
  seyalFeaturesIdentityProfileIdentityBootstrapEndpoint,
} from '@/api/endpoints/identity-access/identity-access';
import { SeyalInfrastructureAuthenticationIdentityBootstrapStatus as BootstrapStatus } from '@/api/models/seyalInfrastructureAuthenticationIdentityBootstrapStatus';

export function workspaceBootstrapOptions(
  queryClient: QueryClient,
  sessionId: string | null | undefined,
) {
  return queryOptions({
    queryKey: ['workspace-bootstrap', sessionId],
    queryFn: async ({ signal }) => {
      const result = await seyalFeaturesIdentityProfileIdentityBootstrapEndpoint(undefined, signal);
      if (result.status === BootstrapStatus.Ready) {
        const profileOptions = getSeyalFeaturesIdentityProfileGetMeEndpointQueryOptions({
          query: { staleTime: 0, retry: false },
        });
        await queryClient.cancelQueries({ queryKey: profileOptions.queryKey, exact: true });
        signal.throwIfAborted();
        const profile = await queryClient.fetchQuery(profileOptions);
        if (
          !result.organizationId ||
          !result.employeeId ||
          profile.organizationId !== result.organizationId ||
          profile.employeeId !== result.employeeId
        ) {
          throw new Error('Workspace membership could not be verified.');
        }
      }
      return result;
    },
    // Session setup must not repeat when ordinary workspace mutations invalidate queries.
    staleTime: 'static',
    retry: false,
  });
}
