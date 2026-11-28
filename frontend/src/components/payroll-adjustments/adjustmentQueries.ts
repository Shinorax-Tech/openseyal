import type { QueryClient } from '@tanstack/react-query';
import {
  getSeyalFeaturesPayrollAdjustmentsGetPayrollAdjustmentEndpointQueryKey as detailKey,
  getSeyalFeaturesPayrollAdjustmentsGetPayrollAdjustmentsEndpointQueryKey as listKey,
} from '@/api/endpoints/payroll-adjustments/payroll-adjustments';
import type { SeyalFeaturesPayrollAdjustmentsPayrollAdjustmentResponse as Adjustment } from '@/api/models';
import { usePermissions } from '@/hooks/usePermissions';

export function useAdjustmentAccess() {
  const { check, scopeFor } = usePermissions();
  const canManage = check('payroll.manage').allowed;
  return {
    canManage,
    canChange: (row: Adjustment) => {
      if (!canManage || row.deletedAt || row.isLocked || !row.id || !row.concurrencyToken)
        return false;
      const access = check('payroll.manage', row);
      return (
        access.allowed ||
        (access.status === 'unknown' && Boolean(scopeFor('payroll.manage')?.directReportsOnly))
      );
    },
  };
}

export function refreshAdjustments(client: QueryClient, ids: string[] = []) {
  return Promise.all([
    client.invalidateQueries({ queryKey: listKey() }),
    ...ids.map((id) => client.invalidateQueries({ queryKey: detailKey(id) })),
  ]);
}
