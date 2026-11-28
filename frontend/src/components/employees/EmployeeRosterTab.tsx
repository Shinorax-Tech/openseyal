import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { AccessAction } from '@/components/auth/AccessAction';
import { allowed, denied, employeeTarget, roleAssignmentAccess } from '@/lib/access/permissions';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { usePageSelection } from '@/hooks/usePageSelection';
import { EmployeeAssignmentsBatchEditor } from './EmployeeAssignmentsBatchEditor';
import { BatchOperationsBar } from '@/components/organization/batch/BatchOperationsBar';
import { Checkbox } from '@/components/ui/checkbox';
import type { SeyalFeaturesCoreHREmployeesEmployeeResponse } from '@/api/models';
import React, { useState, useEffect, useMemo, useTransition } from 'react';
import { useOutletContext } from 'react-router-dom';
import { Users, Loader2, Mail, ShieldCheck, X, UserPlus } from '@/components/ui/icons';
import { useSeyalFeaturesCoreHREmployeesGetEmployeesEndpoint } from '@/api/endpoints/core-hr/core-hr';
import { getEnumLabel, getFieldOptions } from '@/schema';
import { useEmployeeDirectoryFilters } from '@/hooks/useEmployeeDirectoryFilters';
import { SearchSelect } from '@/components/common/SearchSelect';
import { loadDesignationOptions, loadShiftOptions } from '@/api/searchLoaders';
import {
  FilterBar,
  FilterDateRange,
  FilterSearch,
  FilterSelect,
} from '@/components/common/filters';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import { EntityLink } from '@/components/entity-inspector/EntityLink';

import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { ProfileAvatar } from '@/components/ui/avatar';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { PageHeaderActions } from '@/components/common/PageHeaderActions';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { usePermissions } from '@/hooks/usePermissions';

const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
  LookupContext.EmployeeFilter,
);

export interface EmployeeRosterTabProps {
  onOpenInviteModal?: () => void;
}

export const EmployeeRosterTab: React.FC<EmployeeRosterTabProps> = ({
  onOpenInviteModal: onOpenInviteModalProp,
}) => {
  const outletCtx = useOutletContext<{ onOpenInviteModal?: () => void }>() || {};
  const handleOpenInvite = onOpenInviteModalProp || outletCtx.onOpenInviteModal || (() => {});
  const permissions = usePermissions();
  const { can, check, profile } = permissions;
  const shiftFilterAccess = {
    ...(permissions.canAny(['attendance.read', 'attendance.manage', 'employees.manage'])
      ? allowed
      : denied('You cannot browse shift schedules.')),
    mutation: false,
  };
  const canManageEmployees = can('employees.manage');
  const canSelectEmployees =
    canManageEmployees || permissions.canAny(['role_assignments.manage', 'roles.manage']);
  const [assignmentEditor, setAssignmentEditor] = useState<'roles' | 'supervisors' | null>(null);

  const { inspect } = useEntityInspector();

  // URL-driven filters and Gridify query
  const {
    filters,
    activeFilterCount,
    gridifyQuery,
    setSearch,
    setStatus,
    setDepartment,
    setDesignation,
    setBranch,
    setShift,
    setDateRange,
    toggleSort,
    setPage,
    setPageSize,
    resetFilters,
  } = useEmployeeDirectoryFilters();

  // Local search query for immediate typing feedback + 300ms debounce
  const [localSearch, setLocalSearch] = useState(filters.q);
  const [, startTransition] = useTransition();

  useEffect(() => {
    setLocalSearch(filters.q);
  }, [filters.q]);

  useEffect(() => {
    const handler = setTimeout(() => {
      if (localSearch !== filters.q) {
        startTransition(() => {
          setSearch(localSearch);
        });
      }
    }, 300);

    return () => clearTimeout(handler);
  }, [localSearch, filters.q, setSearch]);

  // Main Employees Query
  const { data: employeesResponse, isLoading: isLoadingEmployees } =
    useSeyalFeaturesCoreHREmployeesGetEmployeesEndpoint({
      page: gridifyQuery.page,
      pageSize: gridifyQuery.pageSize,
      filter: gridifyQuery.filter || undefined,
      orderBy: gridifyQuery.orderBy || undefined,
      includeDeleted: false,
    });

  // Server data mapping
  const employees = useMemo<SeyalFeaturesCoreHREmployeesEmployeeResponse[]>(
    () => employeesResponse?.data ?? [],
    [employeesResponse],
  );

  const totalEmployeesCount = employeesResponse?.count ?? 0;
  const selection = usePageSelection(
    employees,
    (row) =>
      check('employees.manage', employeeTarget(row, profile?.employeeId)).allowed ||
      roleAssignmentAccess(permissions, row, profile?.employeeId).allowed,
    JSON.stringify([
      gridifyQuery.page,
      gridifyQuery.pageSize,
      gridifyQuery.filter,
      gridifyQuery.orderBy,
    ]),
  );
  const { selectedIds, setSelectedIds } = selection;

  return (
    <div className="flex flex-1 animate-in flex-col gap-4 fade-in">
      {assignmentEditor && (
        <EmployeeAssignmentsBatchEditor
          type={assignmentEditor}
          employees={selection.selectedRows}
          onClose={() => setAssignmentEditor(null)}
          onSaved={() => setSelectedIds(new Set())}
        />
      )}
      {
        <BatchOperationsBar
          selectedCount={selection.selectedIds.size}
          entityNamePlural="employees"
          onClearSelection={selection.clearSelection}
          customActions={
            <>
              <Button
                access={
                  selection.selectedRows.every(
                    (row) => roleAssignmentAccess(permissions, row, profile?.employeeId).allowed,
                  )
                    ? allowed
                    : denied('Some selected employees are outside your role-assignment access.')
                }
                variant="secondary"
                size="xs"
                onClick={() => setAssignmentEditor('roles')}
              >
                Edit roles
              </Button>
              <Button
                variant="secondary"
                size="xs"
                access={
                  selection.selectedRows.every(
                    (row) =>
                      check('employees.manage', employeeTarget(row, profile?.employeeId)).allowed,
                  )
                    ? allowed
                    : denied('Some selected employees are outside your editing access.')
                }
                onClick={() => setAssignmentEditor('supervisors')}
              >
                Edit supervisors
              </Button>
            </>
          }
        />
      }
      <PageHeaderActions>
        <PageHeaderButton access={check('employees.manage')} onClick={handleOpenInvite}>
          <UserPlus />
          Invite Team Member
        </PageHeaderButton>
      </PageHeaderActions>
      <FilterBar>
        <FilterSearch
          value={localSearch}
          onValueChange={(value) => {
            setLocalSearch(value);
            if (!value) setSearch('');
          }}
          placeholder="Search by name, code, email, designation..."
        />
        <FilterSelect
          value={filters.status}
          onValueChange={setStatus}
          placeholder="All statuses"
          width="w-36"
          options={[
            { value: 'all', label: 'All statuses' },
            ...getFieldOptions('Employees', 'status'),
          ]}
        />
        <SearchSelect
          value={filters.branchId}
          onValueChange={(value) => {
            if (value !== filters.branchId) setDepartment(null);
            setBranch(value);
          }}
          loadOptions={loadBranchOptions}
          initialOption={
            filters.branchId
              ? {
                  value: filters.branchId,
                  label:
                    employees.find((employee) => employee.branchId === filters.branchId)
                      ?.branchName || 'Selected branch',
                }
              : null
          }
          placeholder="All branches"
          defaultOption={{ value: null, label: 'All branches' }}
          searchPlaceholder="Search branches..."
          triggerClassName="w-44"
        />
        <SearchSelect
          value={filters.departmentId}
          onValueChange={setDepartment}
          loadOptions={(query, signal) => loadDepartmentOptions(query, signal, filters.branchId)}
          initialOption={
            filters.departmentId
              ? {
                  value: filters.departmentId,
                  label:
                    employees.find((employee) => employee.departmentId === filters.departmentId)
                      ?.departmentName || 'Selected department',
                }
              : null
          }
          placeholder="All departments"
          defaultOption={{ value: null, label: 'All departments' }}
          searchPlaceholder="Search departments..."
          triggerClassName="w-44"
        />
        <SearchSelect
          value={filters.designationId}
          onValueChange={setDesignation}
          loadOptions={loadDesignationOptions}
          initialOption={
            filters.designationId
              ? {
                  value: filters.designationId,
                  label:
                    employees.find((employee) => employee.designationId === filters.designationId)
                      ?.designationTitle || 'Selected designation',
                }
              : null
          }
          placeholder="All designations"
          defaultOption={{ value: null, label: 'All designations' }}
          searchPlaceholder="Search designations..."
          triggerClassName="w-44"
        />
        <AccessAction access={shiftFilterAccess}>
          <SearchSelect
            value={filters.shiftId}
            onValueChange={setShift}
            loadOptions={loadShiftOptions}
            initialOption={
              filters.shiftId
                ? {
                    value: filters.shiftId,
                    label:
                      employees.find((employee) => employee.shiftId === filters.shiftId)
                        ?.shiftName || 'Selected shift',
                  }
                : null
            }
            placeholder="All shifts"
            defaultOption={{ value: null, label: 'All shifts' }}
            searchPlaceholder="Search shifts..."
            triggerClassName="w-44"
          />
        </AccessAction>
        <FilterDateRange
          dateFrom={filters.joinedAfter}
          dateTo={filters.joinedBefore}
          onChange={setDateRange}
          placeholder="Join date range"
        />
      </FilterBar>

      {/* Layer 4: Main Employee Table & Pagination */}
      <div className="flex flex-1 flex-col">
        {isLoadingEmployees ? (
          <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
            <Loader2 className="mb-2 h-6 w-6 animate-spin text-primary" />
            <p className="text-xs">Loading employee roster...</p>
          </div>
        ) : employees.length === 0 ? (
          <div className="flex flex-col items-center justify-center py-12 text-center text-muted-foreground">
            <div className="mb-3 flex h-12 w-12 items-center justify-center rounded-lg bg-muted text-muted-foreground">
              <Users className="h-6 w-6" />
            </div>
            {activeFilterCount > 0 || localSearch ? (
              <>
                <h4 className="mb-1 text-sm font-bold text-foreground">
                  No Employees Match Criteria
                </h4>
                <p className="mb-4 max-w-sm text-xs text-muted-foreground">
                  We could not find any employees matching your current filter or search criteria.
                </p>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() => {
                    setLocalSearch('');
                    resetFilters();
                  }}
                  className="h-8 cursor-pointer gap-1.5 px-3 text-xs font-semibold shadow-xs"
                >
                  <X className="h-3.5 w-3.5" />
                  <span>Clear All Filters</span>
                </Button>
              </>
            ) : (
              <>
                <h4 className="mb-1 text-sm font-bold text-foreground">No Team Members Found</h4>
                <p className="mb-4 max-w-sm text-xs text-muted-foreground">
                  Send email invitations to onboard your staff into the workspace.
                </p>
                {canManageEmployees && (
                  <Button
                    type="button"
                    access={check('employees.manage')}
                    onClick={handleOpenInvite}
                    className="h-8 cursor-pointer gap-1.5 px-3 text-xs font-semibold shadow-xs"
                  >
                    <UserPlus className="h-3.5 w-3.5" />
                    <span>Invite First Team Member</span>
                  </Button>
                )}
              </>
            )}
          </div>
        ) : (
          <div className="overflow-hidden rounded-xl border border-border bg-card shadow-xs">
            <Table>
              <TableHeader className="bg-muted/40">
                <TableRow className="text-[11px] font-semibold tracking-wider text-muted-foreground uppercase">
                  {/* Employee Name (Sortable) */}
                  {canSelectEmployees && (
                    <TableHead className="w-10">
                      <Checkbox
                        aria-label="Select employees on this page"
                        checked={selection.allSelected}
                        indeterminate={selection.someSelected}
                        disabled={!selection.hasEligibleRows}
                        onCheckedChange={(checked) => selection.selectPage(checked === true)}
                      />
                    </TableHead>
                  )}
                  <TableHead className="font-semibold">
                    <SortableTableHead
                      field="firstName"
                      label="Employee"
                      sortField={filters.sortField}
                      sortDirection={filters.sortDirection}
                      onSort={toggleSort}
                      className="h-auto px-0 font-semibold"
                    />
                  </TableHead>

                  {/* Designation (Sortable) */}
                  <TableHead className="font-semibold">
                    <SortableTableHead
                      field="designationTitle"
                      label="Designation"
                      sortField={filters.sortField}
                      sortDirection={filters.sortDirection}
                      onSort={toggleSort}
                      className="h-auto px-0 font-semibold"
                    />
                  </TableHead>

                  {/* Department (Sortable) */}
                  <TableHead className="font-semibold">
                    <SortableTableHead
                      field="departmentName"
                      label="Department"
                      sortField={filters.sortField}
                      sortDirection={filters.sortDirection}
                      onSort={toggleSort}
                      className="h-auto px-0 font-semibold"
                    />
                  </TableHead>

                  {/* Role & Access */}
                  <TableHead className="font-semibold">Role & Access</TableHead>

                  {/* Status (Sortable) */}
                  <TableHead className="font-semibold">
                    <SortableTableHead
                      field="status"
                      label="Status"
                      sortField={filters.sortField}
                      sortDirection={filters.sortDirection}
                      onSort={toggleSort}
                      className="h-auto px-0 font-semibold"
                    />
                  </TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {employees.map((emp) => {
                  const fullName = [emp.firstName, emp.lastName].filter(Boolean).join(' ');
                  const primaryRole = emp.roles?.[0];
                  const primaryRoleId = emp.roleAssignments?.find(
                    (assignment) => assignment.roleName === primaryRole,
                  )?.roleId;

                  return (
                    <TableRow
                      key={emp.id}
                      onActivate={() => {
                        if (emp.id) inspect('employee', emp.id);
                      }}
                      className="group cursor-pointer text-xs transition-colors hover:bg-muted/50"
                    >
                      {canSelectEmployees && (
                        <TableCell onClick={(event) => event.stopPropagation()}>
                          <Checkbox
                            aria-label={`Select ${fullName}`}
                            disabled={
                              !check('employees.manage', employeeTarget(emp, profile?.employeeId))
                                .allowed &&
                              !roleAssignmentAccess(permissions, emp, profile?.employeeId).allowed
                            }
                            checked={Boolean(emp.id && selectedIds.has(emp.id))}
                            onCheckedChange={(checked) =>
                              emp.id && selection.toggleRow(emp.id, checked === true)
                            }
                          />
                        </TableCell>
                      )}
                      <TableCell className="py-3">
                        <div className="flex items-center gap-3">
                          <ProfileAvatar
                            fallback="user"
                            src={emp.profileImageUrl}
                            name={fullName}
                            className="size-9 border border-border"
                          />
                          <div>
                            <div className="flex items-center gap-2">
                              <EntityLink
                                type="employee"
                                id={emp.id}
                                label={fullName || 'Name missing'}
                                className="font-bold text-foreground"
                              />
                              {emp.employeeCode && (
                                <Badge
                                  variant="outline"
                                  className="border-border bg-muted/60 px-1.5 py-0 font-mono text-[10px] font-semibold text-foreground"
                                >
                                  <EntityLink
                                    type="employee"
                                    id={emp.id}
                                    label={emp.employeeCode}
                                  />
                                </Badge>
                              )}
                            </div>
                            <p className="mt-0.5 flex items-center gap-1 text-[11px] text-muted-foreground">
                              <Mail className="h-3 w-3" />
                              <span>{emp.email}</span>
                            </p>
                          </div>
                        </div>
                      </TableCell>
                      <TableCell className="py-3 font-medium text-foreground">
                        {emp.designationTitle ? (
                          <EntityLink
                            type="designation"
                            id={emp.designationId}
                            label={emp.designationTitle}
                          />
                        ) : (
                          <span className="text-muted-foreground/60 italic">Unassigned</span>
                        )}
                      </TableCell>
                      <TableCell className="py-3">
                        {emp.departmentName ? (
                          <Badge variant="secondary" className="text-[10px] font-semibold">
                            <EntityLink
                              type="department"
                              id={emp.departmentId}
                              label={emp.departmentName}
                            />
                          </Badge>
                        ) : (
                          <span className="text-muted-foreground/60 italic">Unassigned</span>
                        )}
                      </TableCell>
                      <TableCell className="py-3">
                        <Badge
                          variant="outline"
                          className="gap-1 border-primary/20 bg-primary/5 text-[10px] font-semibold text-primary"
                        >
                          <ShieldCheck className="h-3 w-3 text-primary" />
                          {primaryRole ? (
                            <EntityLink type="role" id={primaryRoleId} label={primaryRole} />
                          ) : (
                            <span className="text-muted-foreground">No role assigned</span>
                          )}
                        </Badge>
                      </TableCell>
                      <TableCell className="py-3">
                        <Badge
                          variant="secondary"
                          className={
                            emp.status === 'Inactive'
                              ? 'border-warning/20 bg-warning-soft text-[10px] font-semibold text-warning'
                              : emp.status === 'Separated'
                                ? 'border-destructive/20 bg-destructive-soft text-[10px] font-semibold text-destructive'
                                : emp.status === 'Active'
                                  ? 'border-success/20 bg-success-soft text-[10px] font-semibold text-success'
                                  : 'text-[10px] font-semibold text-muted-foreground'
                          }
                        >
                          {emp.status
                            ? getEnumLabel('Employees', 'status', emp.status)
                            : 'Status missing'}
                        </Badge>
                      </TableCell>
                    </TableRow>
                  );
                })}
              </TableBody>
            </Table>
            <GridifyPagination
              page={filters.page}
              pageSize={filters.pageSize}
              totalCount={totalEmployeesCount}
              onPageChange={setPage}
              onPageSizeChange={setPageSize}
            />
          </div>
        )}
      </div>
    </div>
  );
};
