import { useSeyalFeaturesLeaveManagementLeavePoliciesListLeavePoliciesEndpoint } from '@/api/endpoints/leave-policies/leave-policies';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { getEnumLabel } from '@/schema';
import { Badge } from '@/components/ui/badge';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { EntityLink } from './EntityLink';
import { QueryContent, useInspectorPage } from './InspectorShared';

export function BranchLeavePolicies({ id }: { id: string }) {
  const { page, setPage } = useInspectorPage('inspectPoliciesPage');
  const query = useSeyalFeaturesLeaveManagementLeavePoliciesListLeavePoliciesEndpoint({
    ...createResourceQueryBuilder('LeavePolicies')
      .startGroup()
      .addResourceCondition('branchId', ConditionalOperator.Equal, id)
      .or()
      .addResourceCondition('branchId', ConditionalOperator.Equal, 'null')
      .endGroup()
      .addResourceOrderBy('type')
      .setPage(page)
      .setPageSize(10)
      .build(),
    includeDeleted: false,
  });
  return (
    <QueryContent query={query} empty={query.data?.data?.length === 0}>
      <ul className="divide-y">
        {query.data?.data?.map((policy) => (
          <li key={policy.id} className="space-y-2 py-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <EntityLink
                type="leavePolicy"
                id={policy.id}
                label={getEnumLabel('LeavePolicies', 'type', policy.type ?? '')}
              />
              <Badge variant="outline">
                {policy.branchId ? 'Branch policy' : 'Organization-wide'}
              </Badge>
            </div>
            <p className="text-xs text-muted-foreground">
              {policy.accrualRate} days ·{' '}
              {getEnumLabel('LeavePolicies', 'frequency', policy.frequency ?? '')}
            </p>
          </li>
        ))}
      </ul>
      <GridifyPagination
        sticky
        page={page}
        pageSize={10}
        totalCount={query.data?.count ?? 0}
        onPageChange={setPage}
        compact
      />
    </QueryContent>
  );
}
