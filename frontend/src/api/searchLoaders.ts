import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import {
  seyalFeaturesCoreHRDepartmentsGetDepartmentsEndpoint,
  seyalFeaturesCoreHRDesignationsGetDesignationsEndpoint,
  seyalFeaturesCoreHRBranchesGetBranchesEndpoint,
  seyalFeaturesCoreHREmployeesGetEmployeesEndpoint,
} from '@/api/endpoints/core-hr/core-hr';
import {
  seyalFeaturesAttendanceShiftsGetShiftsEndpoint,
  seyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfilesEndpoint,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import {
  seyalFeaturesIdentityRolesGetAssignableRolesEndpoint,
  seyalFeaturesIdentityRolesGetRolesEndpoint,
} from '@/api/endpoints/identity-access/identity-access';
import { SearchSelectOption } from '@/components/common/SearchSelect';

function requireOptionValue(value: string | undefined, field: 'ID' | 'name'): string {
  if (!value?.trim()) throw new Error(`A search result is missing its ${field}.`);
  return value;
}

/**
 * Gridify-backed async search loader for Departments
 */
export async function loadDepartmentOptions(
  query: string,
  signal?: AbortSignal,
  branchId?: string | null,
): Promise<SearchSelectOption[]> {
  const builder = createResourceQueryBuilder('Departments');
  builder.setPage(1).setPageSize(20);

  if (query.trim()) {
    builder.addResourceCondition('name', ConditionalOperator.Contains, query.trim(), false);
  }
  if (branchId) {
    if (query.trim()) builder.and();
    builder.addResourceCondition('branchId', ConditionalOperator.Equal, branchId);
  }
  builder.addResourceOrderBy('name', false);
  const q = builder.build();

  const res = await seyalFeaturesCoreHRDepartmentsGetDepartmentsEndpoint(
    {
      page: q.page,
      pageSize: q.pageSize,
      filter: q.filter || undefined,
      orderBy: q.orderBy || undefined,
      includeDeleted: false,
    },
    undefined,
    signal,
  );

  const data = res.data ?? [];
  return data.map((d) => ({
    value: requireOptionValue(d.id, 'ID'),
    label: requireOptionValue(d.name, 'name'),
  }));
}

/**
 * Gridify-backed async search loader for Designations
 */
export async function loadDesignationOptions(
  query: string,
  signal?: AbortSignal,
  departmentId?: string | null,
): Promise<SearchSelectOption[]> {
  const builder = createResourceQueryBuilder('Designations');
  builder.setPage(1).setPageSize(20);

  if (query.trim()) {
    builder.addResourceCondition('title', ConditionalOperator.Contains, query.trim(), false);
  }
  if (departmentId) {
    if (query.trim()) builder.and();
    builder.addResourceCondition('departmentId', ConditionalOperator.Equal, departmentId);
  }
  builder.addResourceOrderBy('title', false);
  const q = builder.build();

  const res = await seyalFeaturesCoreHRDesignationsGetDesignationsEndpoint(
    {
      page: q.page,
      pageSize: q.pageSize,
      filter: q.filter || undefined,
      orderBy: q.orderBy || undefined,
      includeDeleted: false,
    },
    undefined,
    signal,
  );

  const data = res.data ?? [];
  return data.map((d) => ({
    value: requireOptionValue(d.id, 'ID'),
    label: requireOptionValue(d.title, 'name'),
    subLabel: d.level ? `Level ${d.level}` : undefined,
  }));
}

/**
 * Gridify-backed async search loader for Branches
 */
export async function loadBranchOptions(
  query: string,
  signal?: AbortSignal,
): Promise<SearchSelectOption[]> {
  const builder = createResourceQueryBuilder('Branches');
  builder.setPage(1).setPageSize(20);

  if (query.trim()) {
    builder
      .startGroup()
      .addResourceCondition('name', ConditionalOperator.Contains, query.trim(), false)
      .or()
      .addResourceCondition('code', ConditionalOperator.Contains, query.trim(), false)
      .endGroup();
  }
  builder.addResourceOrderBy('name', false);
  const q = builder.build();

  const res = await seyalFeaturesCoreHRBranchesGetBranchesEndpoint(
    {
      page: q.page,
      pageSize: q.pageSize,
      filter: q.filter || undefined,
      orderBy: q.orderBy || undefined,
      includeDeleted: false,
    },
    undefined,
    signal,
  );

  const data = res.data ?? [];
  return data.map((b) => ({
    value: requireOptionValue(b.id, 'ID'),
    label: requireOptionValue(b.name, 'name'),
    badge: b.code || (b.isHq ? 'HQ' : undefined),
  }));
}

/**
 * Gridify-backed async search loader for Shifts
 */
export async function loadShiftOptions(
  query: string,
  signal?: AbortSignal,
): Promise<SearchSelectOption[]> {
  const builder = createResourceQueryBuilder('Shifts');
  builder.setPage(1).setPageSize(20);

  if (query.trim()) {
    builder.addResourceCondition('name', ConditionalOperator.Contains, query.trim(), false);
  }
  builder.addResourceOrderBy('name', false);
  const q = builder.build();

  const res = await seyalFeaturesAttendanceShiftsGetShiftsEndpoint(
    {
      page: q.page,
      pageSize: q.pageSize,
      filter: q.filter || undefined,
      orderBy: q.orderBy || undefined,
      includeDeleted: false,
    },
    undefined,
    signal,
  );

  const data = res.data ?? [];
  return data.map((s) => ({
    value: requireOptionValue(s.id, 'ID'),
    label: requireOptionValue(s.name, 'name'),
    subLabel: s.startTime && s.endTime ? `${s.startTime} - ${s.endTime}` : undefined,
  }));
}

/**
 * Gridify-backed async search loader for Employees / Supervisors
 */
export async function loadEmployeeOptions(
  query: string,
  signal?: AbortSignal,
): Promise<SearchSelectOption[]> {
  const builder = createResourceQueryBuilder('Employees');
  builder.setPage(1).setPageSize(20);

  if (query.trim()) {
    builder
      .startGroup()
      .addResourceCondition('firstName', ConditionalOperator.Contains, query.trim(), false)
      .or()
      .addResourceCondition('lastName', ConditionalOperator.Contains, query.trim(), false)
      .or()
      .addResourceCondition('employeeCode', ConditionalOperator.Contains, query.trim(), false)
      .endGroup();
  }
  builder.addResourceOrderBy('firstName', false);
  const q = builder.build();

  const res = await seyalFeaturesCoreHREmployeesGetEmployeesEndpoint(
    {
      page: q.page,
      pageSize: q.pageSize,
      filter: q.filter || undefined,
      orderBy: q.orderBy || undefined,
      includeDeleted: false,
    },
    undefined,
    signal,
  );

  const data = res.data ?? [];
  return data.map((e) => ({
    value: requireOptionValue(e.id, 'ID'),
    label: requireOptionValue([e.firstName, e.lastName].filter(Boolean).join(' '), 'name'),
    subLabel: e.designationTitle || e.departmentName || undefined,
    badge: e.employeeCode || undefined,
  }));
}

export async function loadEmployeeOptionsByIds(
  employeeIds: string[],
  signal?: AbortSignal,
): Promise<SearchSelectOption[]> {
  const ids = [...new Set(employeeIds.filter(Boolean))];
  if (!ids.length) return [];

  const builder = createResourceQueryBuilder('Employees');
  builder.setPage(1).setPageSize(ids.length).startGroup();
  ids.forEach((id, index) => {
    if (index) builder.or();
    builder.addResourceCondition('id', ConditionalOperator.Equal, id);
  });
  builder.endGroup().addResourceOrderBy('firstName');
  const query = builder.build();
  const response = await seyalFeaturesCoreHREmployeesGetEmployeesEndpoint(
    {
      page: query.page,
      pageSize: query.pageSize,
      filter: query.filter,
      orderBy: query.orderBy,
      includeDeleted: false,
    },
    undefined,
    signal,
  );
  const employees = response.data ?? [];
  return employees.map((employee) => ({
    value: requireOptionValue(employee.id, 'ID'),
    label: requireOptionValue(
      [employee.firstName, employee.lastName].filter(Boolean).join(' '),
      'name',
    ),
    subLabel: employee.designationTitle || employee.departmentName || undefined,
    badge: employee.employeeCode || undefined,
  }));
}

export async function loadRoleOptions(
  query: string,
  signal?: AbortSignal,
  branchId?: string | null,
  departmentId?: string | null,
  directReportsOnly = false,
): Promise<SearchSelectOption[]> {
  const builder = createResourceQueryBuilder('Roles');
  builder.setPage(1).setPageSize(20);
  if (query.trim()) {
    builder.addResourceCondition('name', ConditionalOperator.Contains, query.trim(), false);
  }
  builder.addResourceOrderBy('name', false);
  const q = builder.build();
  const params = {
    page: q.page,
    pageSize: q.pageSize,
    filter: q.filter || undefined,
    orderBy: q.orderBy || undefined,
  };
  const res = branchId
    ? await seyalFeaturesIdentityRolesGetAssignableRolesEndpoint(
        { ...params, branchId, departmentId, directReportsOnly },
        undefined,
        signal,
      )
    : await seyalFeaturesIdentityRolesGetRolesEndpoint(
        { ...params, includeDeleted: false },
        undefined,
        signal,
      );
  const data = res.data ?? [];
  return data.map((role) => ({
    value: requireOptionValue(role.id, 'ID'),
    label: requireOptionValue(role.name, 'name'),
  }));
}

export async function loadWorkWeekProfileOptions(
  query: string,
  signal?: AbortSignal,
): Promise<SearchSelectOption[]> {
  const builder = createResourceQueryBuilder('WorkWeekProfiles');
  builder.setPage(1).setPageSize(20);
  if (query.trim()) {
    builder.addResourceCondition('name', ConditionalOperator.Contains, query.trim(), false);
  }
  builder.addResourceOrderBy('name', false);
  const q = builder.build();
  const res = await seyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfilesEndpoint(
    {
      page: q.page,
      pageSize: q.pageSize,
      filter: q.filter || undefined,
      orderBy: q.orderBy || undefined,
      includeDeleted: false,
    },
    undefined,
    signal,
  );
  const data = res.data ?? [];
  return data.map((profile) => ({
    value: requireOptionValue(profile.id, 'ID'),
    label: requireOptionValue(profile.name, 'name'),
    subLabel: profile.description || undefined,
  }));
}
