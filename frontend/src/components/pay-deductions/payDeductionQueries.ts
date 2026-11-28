import type { QueryClient } from '@tanstack/react-query';
import {
  getSeyalFeaturesPayrollPayDeductionsGetPayDeductionEndpointQueryKey as detailKey,
  getSeyalFeaturesPayrollPayDeductionsGetPayDeductionsEndpointQueryKey as listKey,
} from '@/api/endpoints/pay-deductions-lop/pay-deductions-lop';
import type { SeyalFeaturesPayrollPayDeductionsPayDeductionResponse as Deduction } from '@/api/models';
import { usePermissions } from '@/hooks/usePermissions';

export function usePayDeductionAccess() {
  const { check, scopeFor } = usePermissions();
  const canManage = check('pay_deductions.manage').allowed;
  return {
    canManage,
    canChange: (row: Deduction) => {
      if (!canManage || !row.id || !row.concurrencyToken) return false;
      const decision = check('pay_deductions.manage', row);
      // The server verifies reporting relationships for direct-report grants.
      return (
        decision.allowed ||
        (decision.status === 'unknown' &&
          Boolean(scopeFor('pay_deductions.manage')?.directReportsOnly))
      );
    },
  };
}

export function refreshPayDeductions(client: QueryClient, ids: string[] = []) {
  return Promise.all([
    client.invalidateQueries({ queryKey: listKey() }),
    ...ids.map((id) => client.invalidateQueries({ queryKey: detailKey(id) })),
  ]);
}
