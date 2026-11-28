import type { QueryClient } from '@tanstack/react-query';
import { getSeyalFeaturesPayrollFbpDeclarationsGetFbpDeclarationsEndpointQueryKey as listKey } from '@/api/endpoints/fbp-declarations/fbp-declarations';
import type { SeyalFeaturesPayrollFbpDeclarationsFbpDeclarationResponse } from '@/api/models';
import { SeyalDomainEnumsFbpDeclarationStatus as Status } from '@/api/models';
import { usePermissions } from '@/hooks/usePermissions';
import { getEnumLabel } from '@/schema';

export type Declaration = SeyalFeaturesPayrollFbpDeclarationsFbpDeclarationResponse;
export const resource = 'EmployeeFbpDeclarations';

export function statusLabel(status?: Status) {
  return status ? getEnumLabel(resource, 'status', status) : '—';
}

export function refreshFbp(client: QueryClient) {
  const root = listKey()[0];
  return client.invalidateQueries({
    predicate: ({ queryKey: [path] }) =>
      typeof path === 'string' && (path === root || path.startsWith(root + '/')),
  });
}

export function useFbpReview() {
  const { check, scopeFor, profile } = usePermissions();
  const permission = 'payroll.approve';
  const scope = scopeFor(permission);
  const canReview = check(permission).allowed;

  function canDecide(row: Declaration) {
    if (
      !canReview ||
      !row.id ||
      !row.concurrencyToken ||
      row.deletedAt ||
      row.status !== Status.Submitted
    )
      return false;
    const decision = check(permission, row);
    return decision.allowed || (decision.status === 'unknown' && Boolean(scope?.directReportsOnly));
  }

  return {
    canReview,
    canReject: canDecide,
    canApprove: (row: Declaration) =>
      canDecide(row) && (row.employeeId !== profile?.employeeId || Boolean(scope?.isGlobal)),
  };
}
