import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';

export function buildDesignationsFilter(
  branchId: string | null,
  departmentId: string | null,
  level: string,
  search: string,
) {
  const builder = createResourceQueryBuilder('Designations');
  let hasCondition = false;
  if (branchId) {
    builder.addResourceCondition('branchId', ConditionalOperator.Equal, branchId);
    hasCondition = true;
  }
  if (departmentId) {
    if (hasCondition) builder.and();
    builder.addResourceCondition('departmentId', ConditionalOperator.Equal, departmentId);
    hasCondition = true;
  }
  if (level !== 'all') {
    if (hasCondition) builder.and();
    builder.addResourceCondition('level', ConditionalOperator.Equal, Number(level));
    hasCondition = true;
  }
  if (search.trim()) {
    if (hasCondition) builder.and();
    builder.addResourceCondition('title', ConditionalOperator.Contains, search.trim(), false);
    hasCondition = true;
  }
  return hasCondition ? builder.build().filter : undefined;
}
