import {
  seyalFeaturesCommonLookupsGetBranchesOptionsEndpoint,
  seyalFeaturesCommonLookupsGetDepartmentsOptionsEndpoint,
  seyalFeaturesCommonLookupsGetEmployeesOptionsEndpoint,
} from '@/api/endpoints/core-hr/core-hr';
import type { SeyalFeaturesCommonLookupsLookupContext as LookupContext } from '@/api/models';
import type { SearchSelectOption } from '@/components/common/SearchSelect';

export { SeyalFeaturesCommonLookupsLookupContext as LookupContext } from '@/api/models';
export interface LookupFilters {
  branchId?: string | null;
  departmentId?: string | null;
  date?: string | null;
}

/** Search and authorization are performed by the consuming operation's backend lookup. */
export function createLookupLoaders(context: LookupContext, filters: LookupFilters = {}) {
  const load = async (
    kind: 'branches' | 'departments' | 'employees',
    search: string,
    signal?: AbortSignal,
    branchId?: string | null,
  ): Promise<SearchSelectOption[]> => {
    const endpoint = {
      branches: seyalFeaturesCommonLookupsGetBranchesOptionsEndpoint,
      departments: seyalFeaturesCommonLookupsGetDepartmentsOptionsEndpoint,
      employees: seyalFeaturesCommonLookupsGetEmployeesOptionsEndpoint,
    }[kind];
    const result = await endpoint(
      {
        context,
        search: search || undefined,
        page: 1,
        pageSize: 10,
        ...filters,
        ...(branchId !== undefined ? { branchId } : {}),
      },
      undefined,
      signal,
    );
    return (result.data ?? []).map((option) => {
      if (!option.id || !option.name) throw new Error('Lookup options are unavailable.');
      return { value: option.id, label: option.name };
    });
  };
  return {
    loadBranchOptions: (search: string, signal?: AbortSignal) => load('branches', search, signal),
    loadDepartmentOptions: (search: string, signal?: AbortSignal, branchId?: string | null) =>
      load('departments', search, signal, branchId),
    loadEmployeeOptions: (search: string, signal?: AbortSignal) =>
      load('employees', search, signal),
  };
}
