import type { SeyalFeaturesCoreHREmployeesGetEmployeesEndpointParams } from '@/api/models';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';

export type InspectorRosterField =
  | 'branchId'
  | 'departmentId'
  | 'designationId'
  | 'supervisorId'
  | 'shiftId'
  | 'workWeekProfileId'
  | 'roleId'
  | 'leavePolicyId';

export function buildInspectorRosterQuery({
  field,
  id,
  page,
  search,
  compact = false,
}: {
  field: InspectorRosterField;
  id: string;
  page: number;
  search: string;
  compact?: boolean;
}): SeyalFeaturesCoreHREmployeesGetEmployeesEndpointParams {
  const builder = createResourceQueryBuilder('Employees');
  const isLookup = field === 'supervisorId' || field === 'roleId' || field === 'leavePolicyId';
  if (!isLookup) builder.addResourceCondition(field, ConditionalOperator.Equal, id);
  if (!compact && search.trim())
    builder
      .and(true)
      .startGroup()
      .addResourceCondition('firstName', ConditionalOperator.Contains, search.trim(), false)
      .or()
      .addResourceCondition('lastName', ConditionalOperator.Contains, search.trim(), false)
      .or()
      .addResourceCondition('employeeCode', ConditionalOperator.Contains, search.trim(), false)
      .or()
      .addResourceCondition('email', ConditionalOperator.Contains, search.trim(), false)
      .endGroup();
  return {
    ...builder
      .addResourceOrderBy('firstName')
      .setPage(compact ? 1 : page)
      .setPageSize(compact ? 3 : 10)
      .build(),
    ...(isLookup ? { [field]: id } : {}),
    includeDeleted: false,
  };
}
