import {
  useSeyalFeaturesCoreHREmployeesGetEmployeeEndpoint as useEmployee,
  useSeyalFeaturesCoreHREmployeesGetEmployeeAssignmentsEndpoint as useAssignments,
  useSeyalFeaturesCoreHRBranchesGetBranchEndpoint as useBranch,
  useSeyalFeaturesCoreHRDesignationsGetDesignationEndpoint as useDesignation,
} from '@/api/endpoints/core-hr/core-hr';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { usePermissions } from '@/hooks/usePermissions';
import { ConditionalOperator as Op, GridifyQueryBuilder } from '@/lib/gridify';
import { readOptions } from './EarnedFields';

export function useEarnedEmployee(id?: string | null) {
  const { can } = usePermissions();
  const query = useEmployee(id ?? '', {
    query: { ...readOptions.query, enabled: !!id && can('employees.read'), staleTime: 60_000 },
  });
  return {
    ...query,
    name: query.data
      ? [query.data.firstName, query.data.lastName].filter(Boolean).join(' ')
      : undefined,
  };
}

export function EmployeeName({ id }: { id?: string | null }) {
  const employee = useEarnedEmployee(id);
  return (
    <EntityLink
      type="employee"
      id={id}
      label={
        employee.name ||
        (id ? (employee.isFetching ? 'Loading employee…' : `Employee ${id.slice(-8)}`) : '-')
      }
      code={employee.data?.employeeCode}
    />
  );
}

export function useDatedAssignment(employeeId?: string | null, date?: string | null) {
  const { can } = usePermissions();
  const asOf = date ?? '';
  const params = new GridifyQueryBuilder()
    .setPageSize(1)
    .addCondition('cancelledAt', Op.Equal, 'null')
    .and()
    .addCondition('effectiveFrom', Op.LessThanOrEqual, asOf)
    .and()
    .startGroup()
    .addCondition('effectiveTo', Op.Equal, 'null')
    .or()
    .addCondition('effectiveTo', Op.GreaterThan, asOf)
    .endGroup()
    .addOrderBy('effectiveFrom', true)
    .build();
  const query = useAssignments(employeeId ?? '', params, {
    query: { ...readOptions.query, enabled: !!employeeId && !!date && can('employees.read') },
  });
  return query.data?.data?.[0];
}

export function BranchName({ id }: { id?: string | null }) {
  const branch = useBranch(id ?? '', {
    query: { ...readOptions.query, enabled: !!id, staleTime: 60_000 },
  });
  return id ? (
    <EntityLink
      type="branch"
      id={id}
      label={branch.data?.name ?? (branch.isPending ? 'Loading branch…' : `Branch ${id.slice(-8)}`)}
    />
  ) : (
    'Organization'
  );
}

export function DesignationName({ id }: { id: string }) {
  const designation = useDesignation(id, { query: { ...readOptions.query, staleTime: 60_000 } });
  return <EntityLink type="designation" id={id} label={designation.data?.title ?? 'Designation'} />;
}
