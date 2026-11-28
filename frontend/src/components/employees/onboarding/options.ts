import { GridifyQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { useQuery } from '@tanstack/react-query';
import {
  seyalFeaturesCoreHRInvitationsGetOnboardingDepartmentsEndpoint as getDepartments,
  seyalFeaturesCoreHRInvitationsGetOnboardingDesignationsEndpoint as getDesignations,
  seyalFeaturesCoreHRInvitationsGetOnboardingEmployeeCodePreviewEndpoint as getEmployeeCode,
  seyalFeaturesCoreHRInvitationsGetOnboardingRolesEndpoint as getRoles,
  seyalFeaturesCoreHRInvitationsGetOnboardingShiftsEndpoint as getShifts,
  seyalFeaturesCoreHRInvitationsGetOnboardingWorkWeekProfilesEndpoint as getWorkWeekProfiles,
} from '@/api/endpoints/core-hr/core-hr';

export const onboardingOptionsQueryKey = ['onboarding-options'] as const;

const referenceEndpoints = {
  departments: getDepartments,
  designations: getDesignations,
  shifts: getShifts,
  workWeekProfiles: getWorkWeekProfiles,
};

export const onboardingRolesQueryKey = (branchId: string, departmentId: string) =>
  [...onboardingOptionsQueryKey, 'roles', { branchId, departmentId }] as const;

export function useOnboardingRoles(branchId: string, departmentId: string, selectedId = '') {
  return useQuery({
    queryKey: [...onboardingRolesQueryKey(branchId, departmentId), selectedId],
    enabled: Boolean(branchId),
    queryFn: async ({ signal }) => {
      const params = { branchId, departmentId: departmentId || undefined };
      const selected = selectedId
        ? await getRoles(
            {
              ...params,
              ...new GridifyQueryBuilder()
                .setPage(1)
                .setPageSize(1)
                .addCondition('id', ConditionalOperator.Equal, selectedId)
                .build(),
            },
            undefined,
            signal,
          )
        : undefined;
      return { data: selected?.data ?? [], selected: selected?.data?.[0] };
    },
  });
}

export function useOnboardingOptions(
  branchId: string,
  departmentId: string,
  joinedAt: string,
  enabled = true,
  selected: {
    departmentId?: string | null;
    designationId?: string | null;
    shiftId?: string | null;
    workWeekProfileId?: string | null;
  } = {},
) {
  return useQuery({
    queryKey: [
      ...onboardingOptionsQueryKey,
      'assignment',
      { branchId, departmentId, joinedAt, selected },
    ],
    enabled,
    queryFn: async ({ signal }) => {
      const target = { branchId, departmentId: departmentId || undefined };
      const selectedParams = (id?: string | null) =>
        id
          ? new GridifyQueryBuilder()
              .setPage(1)
              .setPageSize(1)
              .addCondition('id', ConditionalOperator.Equal, id)
              .build()
          : null;
      const loadSelected = <T>(
        endpoint: (
          params: {
            branchId: string;
            departmentId?: string;
            page: number;
            pageSize: number;
            filter?: string;
          },
          options: undefined,
          signal?: AbortSignal,
        ) => Promise<{ data?: T[] }>,
        id?: string | null,
      ) => {
        const params = selectedParams(id);
        return params
          ? endpoint({ ...target, ...params }, undefined, signal)
          : Promise.resolve({ data: [] as T[] });
      };
      const [departments, designations, shifts, workWeekProfiles, employeeCode] = await Promise.all(
        [
          branchId
            ? loadSelected(getDepartments, selected.departmentId ?? departmentId)
            : { data: [] },
          branchId ? loadSelected(getDesignations, selected.designationId) : { data: [] },
          loadSelected(getShifts, selected.shiftId),
          loadSelected(getWorkWeekProfiles, selected.workWeekProfileId),
          branchId
            ? getEmployeeCode({ ...target, joinedAt: joinedAt || undefined }, undefined, signal)
            : undefined,
        ],
      );
      return { departments, designations, shifts, workWeekProfiles, employeeCode };
    },
  });
}

export async function loadOnboardingReferenceOptions(
  collection: keyof typeof referenceEndpoints,
  target: { branchId: string; departmentId?: string | null; joinedAt?: string | null },
  search: string,
  signal?: AbortSignal,
) {
  if (!target.branchId) return [];
  const builder = new GridifyQueryBuilder().setPage(1).setPageSize(10);
  if (search.trim())
    builder.addCondition('name', ConditionalOperator.Contains, search.trim(), false);
  const response = await referenceEndpoints[collection](
    {
      ...builder.build(),
      branchId: target.branchId,
      departmentId: target.departmentId || undefined,
    },
    undefined,
    signal,
  );
  return (response.data ?? []).map((option) => {
    if (!option.id || !option.name) throw new Error('Options are unavailable.');
    return { value: option.id, label: option.name };
  });
}
