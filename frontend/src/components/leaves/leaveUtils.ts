import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import type { ResourceName } from '@/schema';

export const leaveDate = (value?: string | null) => value?.slice(0, 10) || '-';

export const leaveFilter = (
  resource: ResourceName,
  values: { search?: string; fields?: string[]; conditions?: Array<[string, string]> },
) => {
  const builder = createResourceQueryBuilder(resource);
  let hasCondition = false;
  const and = () => {
    if (hasCondition) builder.and();
    hasCondition = true;
  };
  if (values.search?.trim() && values.fields?.length) {
    and();
    builder.startGroup();
    values.fields.forEach((field, index) => {
      if (index) builder.or();
      builder.addResourceCondition(
        field as never,
        ConditionalOperator.Contains,
        values.search!.trim(),
        false,
      );
    });
    builder.endGroup();
  }
  values.conditions?.forEach(([field, value]) => {
    if (!value) return;
    and();
    builder.addResourceCondition(field as never, ConditionalOperator.Equal, value);
  });
  return builder.build().filter;
};

export const errorStatus = (error: unknown) =>
  (error as { response?: { status?: number } } | undefined)?.response?.status;
