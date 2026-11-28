import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';

export function buildDepartmentsFilter(branchId: string | null, search: string) {
  const builder = createResourceQueryBuilder('Departments');
  let hasCondition = false;
  if (branchId) {
    builder.addResourceCondition('branchId', ConditionalOperator.Equal, branchId);
    hasCondition = true;
  }
  if (search.trim()) {
    if (hasCondition) builder.and();
    builder.addResourceCondition('name', ConditionalOperator.Contains, search.trim(), false);
    hasCondition = true;
  }
  return hasCondition ? builder.build().filter : undefined;
}
