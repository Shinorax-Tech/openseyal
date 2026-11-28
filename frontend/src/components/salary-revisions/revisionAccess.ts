import type { QueryClient } from '@tanstack/react-query';
import {
  getSeyalFeaturesPayrollSalaryRevisionsGetSalaryRevisionEndpointQueryKey as detailKey,
  getSeyalFeaturesPayrollSalaryRevisionsGetSalaryRevisionsEndpointQueryKey as listKey,
} from '@/api/endpoints/salary-revisions/salary-revisions';
import { getSeyalFeaturesPayrollSalariesGetSalariesEndpointQueryKey as salariesKey } from '@/api/endpoints/salaries-compensation/salaries-compensation';
import {
  SeyalDomainEnumsRevisionStatus as Status,
  type SeyalFeaturesPayrollSalaryRevisionsSalaryRevisionResponse as Revision,
} from '@/api/models';
import { usePermissions } from '@/hooks/usePermissions';

export function useRevisionAccess() {
  const { check, scopeFor, profile } = usePermissions();
  const canAct = (permission: 'payroll.manage' | 'payroll.approve', revision: Revision) => {
    if (revision.deletedAt || !revision.id || !revision.concurrencyToken) return false;
    const decision = check(permission, revision);
    // For direct-report grants, the server also checks the employee's reporting relationship.
    return (
      decision.allowed ||
      (decision.status === 'unknown' &&
        check(permission).allowed &&
        Boolean(scopeFor(permission)?.directReportsOnly))
    );
  };
  const canReject = (revision: Revision) =>
    revision.revisionStatus === Status.Pending && canAct('payroll.approve', revision);

  return {
    canCreate: check('payroll.manage').allowed,
    canReview: check('payroll.approve').allowed,
    canManage: (revision: Revision) => canAct('payroll.manage', revision),
    canReject,
    canApprove: (revision: Revision) =>
      canReject(revision) &&
      (revision.employeeId !== profile?.employeeId ||
        Boolean(scopeFor('payroll.approve')?.isGlobal)),
  };
}

export function refreshRevisions(client: QueryClient, ids: string[], salaryChanged = false) {
  const salaryPath = salariesKey()[0];
  return Promise.all([
    client.invalidateQueries({ queryKey: listKey() }),
    ...ids.map((id) => client.invalidateQueries({ queryKey: detailKey(id) })),
    ...(salaryChanged
      ? [
          client.invalidateQueries({
            predicate: ({ queryKey: [path] }) =>
              typeof path === 'string' &&
              (path === salaryPath || path.startsWith(salaryPath + '/')),
          }),
        ]
      : []),
  ]);
}
