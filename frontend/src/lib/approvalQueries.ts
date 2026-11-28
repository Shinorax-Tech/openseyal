import type { QueryClient } from '@tanstack/react-query';
import type { SeyalDomainEntitiesApprovalsApprovalRequestType as RequestType } from '@/api/models';

const approvalPath = '/api/v1/approvals';

export function invalidateApprovalQueries(client: QueryClient) {
  return client.invalidateQueries({
    predicate: ({ queryKey: [path] }) =>
      typeof path === 'string' &&
      (path === approvalPath || new RegExp(`^${approvalPath}/[\\da-f-]{36}$`, 'i').test(path)),
  });
}

const domainPaths: Record<RequestType, string[]> = {
  Leave: ['/api/v1/leaves', '/api/v1/attendance'],
  Wfh: ['/api/v1/attendance'],
  AttendanceRegularization: ['/api/v1/attendance'],
  ReimbursementClaim: ['/api/v1/payroll/reimbursements'],
  Resignation: ['/api/v1/resignations', '/api/v1/employees', '/api/v1/me', '/api/v1/leaves'],
};

export async function invalidateApprovalDecision(client: QueryClient, type?: RequestType) {
  await Promise.all([
    invalidateApprovalQueries(client),
    ...(type
      ? [
          client.invalidateQueries({
            predicate: ({ queryKey: [path] }) =>
              typeof path === 'string' &&
              domainPaths[type].some((root) => path === root || path.startsWith(`${root}/`)),
          }),
        ]
      : []),
  ]);
}
