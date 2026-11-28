import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { getField, type ResourceFieldName } from '@/schema';
import type { GridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import type { SeyalFeaturesApprovalsApprovalInboxView as View } from '@/api/models';

function dateBoundary(value: string | null): Date | undefined {
  if (!value || !/^\d{4}-\d{2}-\d{2}$/.test(value)) return;
  const date = new Date(`${value}T00:00:00`);
  if (Number.isNaN(date.getTime())) return;
  const [year, month, day] = value.split('-').map(Number);
  return date.getFullYear() === year && date.getMonth() === month - 1 && date.getDate() === day
    ? date
    : undefined;
}

export function approvalInboxQuery(
  state: GridifyUrlParams,
  view: View,
  requestType?: string,
  purpose?: string,
  roundStatus?: string,
) {
  const branch = requestType ? state.getParam('branch') : null;
  const department = requestType ? state.getParam('department') : null;
  const dateFrom = state.getParam('dateFrom');
  const dateTo = state.getParam('dateTo');
  const builder = createResourceQueryBuilder('Approvals');
  let hasCondition = false;
  function condition(
    field: ResourceFieldName<'Approvals'>,
    operator: ConditionalOperator,
    value: string | null | undefined,
  ) {
    if (!value) return;
    if (hasCondition) builder.and();
    builder.addResourceCondition(field, operator, value);
    hasCondition = true;
  }
  condition('requestType', ConditionalOperator.Equal, requestType);
  condition('purpose', ConditionalOperator.Equal, purpose);
  condition('roundStatus', ConditionalOperator.Equal, roundStatus);
  condition('branchId', ConditionalOperator.Equal, branch);
  condition('departmentId', ConditionalOperator.Equal, department);
  const from = dateBoundary(dateFrom);
  if (from) condition('createdAt', ConditionalOperator.GreaterThanOrEqual, from.toISOString());
  const to = dateBoundary(dateTo);
  if (to) {
    to.setDate(to.getDate() + 1);
    condition('createdAt', ConditionalOperator.LessThan, to.toISOString());
  }
  if (state.search.trim()) {
    if (hasCondition) builder.and();
    builder
      .startGroup()
      .addResourceCondition(
        'employeeName',
        ConditionalOperator.Contains,
        state.search.trim(),
        false,
      )
      .or()
      .addResourceCondition(
        'employeeCode',
        ConditionalOperator.Contains,
        state.search.trim(),
        false,
      )
      .or()
      .addResourceCondition('summary', ConditionalOperator.Contains, state.search.trim(), false)
      .endGroup();
  }
  let sorted = false;
  for (const clause of state.orderBy.split(',')) {
    const match = clause.trim().match(/^([A-Za-z]+)\s*(asc|desc)?$/i);
    const field = match?.[1] as ResourceFieldName<'Approvals'> | undefined;
    if (field && getField('Approvals', field)?.sortable) {
      builder.addResourceOrderBy(field, match?.[2]?.toLowerCase() === 'desc');
      sorted = true;
    }
  }
  if (!sorted) builder.addResourceOrderBy('createdAt', view === 'Reviewed');
  // Stable ordering across pages, including rows submitted at the same time.
  builder.addOrderBy('approvalId', view === 'Reviewed');
  return { view, ...builder.setPage(state.page).setPageSize(state.pageSize).build() };
}
