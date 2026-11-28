import { buildInspectorRosterQuery, type InspectorRosterField } from '@/lib/inspectorRosterQuery';
import type { ReactNode } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { Input } from '@/components/ui/input';
import { Badge } from '@/components/ui/badge';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import { useDebounce } from '@/hooks/useDebounce';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import {
  useSeyalFeaturesCoreHREmployeesGetEmployeesEndpoint,
  useSeyalFeaturesCoreHRDepartmentsGetDepartmentsEndpoint,
  useSeyalFeaturesCoreHRDesignationsGetDesignationsEndpoint,
} from '@/api/endpoints/core-hr/core-hr';
import { getEnumLabel } from '@/schema';
import { EntityLink } from './EntityLink';
import { QueryContent, useInspectorPage } from './InspectorShared';

function ListFrame({
  query,
  count,
  page,
  setPage,
  children,
  empty,
  pagination = true,
  paginationClassName,
}: {
  query: { isPending: boolean; isError: boolean; refetch: () => unknown };
  count: number;
  page: number;
  setPage: (value: number) => void;
  children: ReactNode;
  empty: boolean;
  pagination?: boolean;
  paginationClassName?: string;
}) {
  return (
    <QueryContent query={query} empty={empty}>
      <ul className="divide-y">{children}</ul>
      {pagination && (
        <GridifyPagination
          sticky
          className={paginationClassName}
          compact
          page={page}
          pageSize={10}
          totalCount={count}
          onPageChange={setPage}
        />
      )}
    </QueryContent>
  );
}

export function WorkforceRoster({
  field,
  id,
  compact = false,
}: {
  field: InspectorRosterField;
  id: string;
  compact?: boolean;
}) {
  const { params, setParam } = useEntityInspector();
  const { page, setPage } = useInspectorPage('inspectRosterPage');
  const search = params.get('inspectSearch') ?? '';
  const debounced = useDebounce(search, 300);
  const query = useSeyalFeaturesCoreHREmployeesGetEmployeesEndpoint(
    buildInspectorRosterQuery({ field, id, page, search: debounced, compact }),
  );
  return (
    <div className="space-y-3">
      {!compact && (
        <Input
          aria-label="Search staff"
          placeholder="Search staff…"
          value={search}
          onChange={(event) => {
            setParam('inspectSearch', event.target.value);
          }}
        />
      )}
      {compact && query.data && (
        <p className="text-xs text-muted-foreground">{query.data.count ?? 0} staff</p>
      )}
      <ListFrame
        query={query}
        empty={query.data?.data?.length === 0}
        count={query.data?.count ?? 0}
        page={page}
        setPage={setPage}
        pagination={!compact}
      >
        {query.data?.data?.map((employee) => (
          <li key={employee.id} className="space-y-2 py-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <EntityLink
                type="employee"
                id={employee.id}
                label={[employee.firstName, employee.lastName].filter(Boolean).join(' ')}
                avatarUrl={employee.profileImageUrl ?? null}
                code={employee.employeeCode}
              />
              {!compact && (
                <Badge variant="secondary">
                  {getEnumLabel('Employees', 'status', employee.status ?? '')}
                </Badge>
              )}
              {field === 'supervisorId' &&
                employee.supervisors?.find((supervisor) => supervisor.employeeId === id)?.type && (
                  <Badge variant="outline">
                    {employee.supervisors.find((supervisor) => supervisor.employeeId === id)?.type}
                  </Badge>
                )}
            </div>
            {!compact && (
              <div className="flex flex-wrap gap-x-3 gap-y-1 text-xs text-muted-foreground">
                <EntityLink
                  type="designation"
                  id={employee.designationId}
                  label={employee.designationTitle}
                />
                <span>{employee.email}</span>
              </div>
            )}
          </li>
        ))}
      </ListFrame>
    </div>
  );
}

export function DepartmentList({ branchId }: { branchId: string }) {
  const { page, setPage } = useInspectorPage('inspectDepartmentsPage');
  const query = useSeyalFeaturesCoreHRDepartmentsGetDepartmentsEndpoint({
    ...createResourceQueryBuilder('Departments')
      .addResourceCondition('branchId', ConditionalOperator.Equal, branchId)
      .addResourceOrderBy('name')
      .setPage(page)
      .setPageSize(10)
      .build(),
    includeDeleted: false,
  });
  return (
    <ListFrame
      query={query}
      empty={query.data?.data?.length === 0}
      count={query.data?.count ?? 0}
      page={page}
      setPage={setPage}
    >
      {query.data?.data?.map((department) => (
        <li key={department.id} className="flex items-center justify-between gap-3 py-3">
          <EntityLink
            type="department"
            id={department.id}
            label={department.name}
            avatarUrl={department.profileImageUrl ?? null}
          />
          <span className="text-xs text-muted-foreground">
            {department.employeeCount ?? 0} staff
          </span>
        </li>
      ))}
    </ListFrame>
  );
}

export function DesignationList({
  field,
  id,
  paginationClassName,
}: {
  field: 'branchId' | 'departmentId' | 'parentDesignationId';
  id: string;
  paginationClassName?: string;
}) {
  const { page, setPage } = useInspectorPage('inspectDesignationsPage');
  const query = useSeyalFeaturesCoreHRDesignationsGetDesignationsEndpoint({
    ...createResourceQueryBuilder('Designations')
      .addResourceCondition(field, ConditionalOperator.Equal, id)
      .addResourceOrderBy('title')
      .setPage(page)
      .setPageSize(10)
      .build(),
    includeDeleted: false,
  });
  return (
    <ListFrame
      query={query}
      empty={query.data?.data?.length === 0}
      count={query.data?.count ?? 0}
      page={page}
      setPage={setPage}
      paginationClassName={paginationClassName}
    >
      {query.data?.data?.map((designation) => (
        <li key={designation.id} className="space-y-1 py-3">
          <div className="flex items-center justify-between gap-3">
            <EntityLink
              type="designation"
              id={designation.id}
              label={designation.title}
              avatarUrl={designation.profileImageUrl ?? null}
            />
          </div>
          <div className="text-xs text-muted-foreground">
            <EntityLink
              type="department"
              id={designation.departmentId}
              label={designation.departmentName}
            />
          </div>
        </li>
      ))}
    </ListFrame>
  );
}

export function useRefreshOrganization(
  id: string,
  resource: 'branches' | 'departments' | 'designations',
) {
  const client = useQueryClient();
  return () => {
    for (const key of [resource, `${resource}/${id}`, 'employees'])
      void client.invalidateQueries({ queryKey: [`/api/v1/${key}`] });
  };
}
