import { PermissionButton } from '@/components/auth/PermissionButton';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { usePageSelection } from '@/hooks/usePageSelection';
import { SeparationDetails, SeparationEditor } from './SeparationEditor';
import { usePermissions } from '@/hooks/usePermissions';
import { Checkbox } from '@/components/ui/checkbox';

import { BatchOperationsBar } from '@/components/organization/batch/BatchOperationsBar';
import { getEnumLabel } from '@/schema';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import React, { useMemo, useState } from 'react';
import { UserMinus, Loader2, CheckCircle2, Clock } from '@/components/ui/icons';
import { useSeyalFeaturesCoreHRSeparationsGetSeparationsEndpoint } from '@/api/endpoints/core-hr/core-hr';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { Badge } from '@/components/ui/badge';
import { SearchSelect } from '@/components/common/SearchSelect';

import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { FilterBar } from '@/components/common/filters';
import { GridifyPagination } from '@/components/common/GridifyPagination';

const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
  LookupContext.EmployeeFilter,
);

export const EmployeeSeparationsTab: React.FC = () => {
  const state = useGridifyUrlParams({
    defaultPageSize: 20,
    allowedPageSizes: [10, 20, 50, 100],
  });
  const { can } = usePermissions();
  const manage = can('employees.manage');
  const [editing, setEditing] = useState(false);
  const selectedSeparation = state.getParam('separation');
  const branchId = state.getParam('branch') || '';
  const departmentId = state.getParam('dept') || '';
  const filter = useMemo(() => {
    const builder = createResourceQueryBuilder('EmployeeSeparations');
    let hasCondition = false;
    if (branchId) {
      builder.addResourceCondition('branchId', ConditionalOperator.Equal, branchId);
      hasCondition = true;
    }
    if (departmentId) {
      if (hasCondition) builder.and();
      builder.addResourceCondition('departmentId', ConditionalOperator.Equal, departmentId);
    }
    return builder.build().filter;
  }, [branchId, departmentId]);
  const { data: separationsResponse, isLoading } =
    useSeyalFeaturesCoreHRSeparationsGetSeparationsEndpoint({
      page: state.page,
      pageSize: state.pageSize,
      includeDeleted: false,
      filter,
    });

  const separations = separationsResponse?.data ?? [];
  const selection = usePageSelection(
    separations,
    (row) => row.canEdit === true && !row.deletedAt && Boolean(row.concurrencyToken),
    JSON.stringify([state.page, state.pageSize, state.orderBy, filter]),
  );
  const { selectedIds: selected, selectedRows } = selection;

  return (
    <div className="flex flex-1 animate-in flex-col gap-5 fade-in">
      {selectedSeparation && (
        <SeparationDetails
          id={selectedSeparation}
          onClose={() => state.setParam('separation', null, false)}
        />
      )}
      {editing && (
        <SeparationEditor
          items={selectedRows}
          onClose={() => setEditing(false)}
          onSaved={selection.clearSelection}
        />
      )}

      <FilterBar>
        <SearchSelect
          value={branchId || null}
          onValueChange={(value) => state.setParams({ branch: value, dept: null })}
          loadOptions={loadBranchOptions}
          initialOption={
            branchId
              ? {
                  value: branchId,
                  label:
                    separations.find((separation) => separation.branchId === branchId)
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
          value={departmentId || null}
          onValueChange={(value) => state.setParam('dept', value)}
          loadOptions={(query, signal) => loadDepartmentOptions(query, signal, branchId || null)}
          initialOption={
            departmentId
              ? {
                  value: departmentId,
                  label:
                    separations.find((separation) => separation.departmentId === departmentId)
                      ?.departmentName || 'Selected department',
                }
              : null
          }
          placeholder="All departments"
          defaultOption={{ value: null, label: 'All departments' }}
          searchPlaceholder="Search departments..."
          triggerClassName="w-44"
          disabled={!branchId}
        />
      </FilterBar>

      {isLoading ? (
        <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
          <Loader2 className="mb-2 h-6 w-6 animate-spin text-primary" />
          <p className="text-xs">Loading separations ledger...</p>
        </div>
      ) : (
        <div className="overflow-hidden rounded-xl border border-border bg-card shadow-xs">
          <div className="overflow-x-auto">
            <Table>
              <TableHeader>
                <TableRow className="text-[11px] font-semibold tracking-wider text-muted-foreground uppercase">
                  {manage && (
                    <TableHead className="w-10">
                      <Checkbox
                        aria-label="Select eligible separations on this page"
                        checked={selection.allSelected}
                        indeterminate={selection.someSelected}
                        disabled={!selection.hasEligibleRows}
                        onCheckedChange={(checked) => selection.selectPage(checked === true)}
                      />
                    </TableHead>
                  )}
                  <TableHead className="font-semibold">Employee Name</TableHead>
                  <TableHead className="font-semibold">Separation Type</TableHead>
                  <TableHead className="font-semibold">Notice Date</TableHead>
                  <TableHead className="font-semibold">Last Working Day</TableHead>
                  <TableHead className="font-semibold">Settlement Status</TableHead>
                  <TableHead className="font-semibold">Reason</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {separations.length === 0 ? (
                  <TableRow>
                    <TableCell
                      colSpan={manage ? 7 : 6}
                      className="py-8 text-center text-muted-foreground"
                    >
                      <div className="flex flex-col items-center gap-2">
                        <UserMinus className="h-6 w-6" />
                        <span className="font-semibold text-foreground">
                          No Separated Employees
                        </span>
                      </div>
                    </TableCell>
                  </TableRow>
                ) : null}
                {separations.map((sep) => {
                  const noticeDate = sep.noticeDate
                    ? new Date(sep.noticeDate).toLocaleDateString()
                    : '-';
                  const lastDay = sep.lastWorkingDay
                    ? new Date(sep.lastWorkingDay).toLocaleDateString()
                    : '-';

                  return (
                    <TableRow
                      key={sep.id}
                      className="text-xs transition-colors hover:bg-muted/50"
                      onActivate={
                        sep.id ? () => state.setParam('separation', sep.id!, false) : undefined
                      }
                    >
                      {manage && (
                        <TableCell>
                          <Checkbox
                            aria-label={`Select ${sep.employeeName}`}
                            checked={Boolean(sep.id && selected.has(sep.id))}
                            disabled={!sep.id || Boolean(sep.deletedAt) || !sep.concurrencyToken}
                            onCheckedChange={(checked) =>
                              sep.id && selection.toggleRow(sep.id, checked === true)
                            }
                          />
                        </TableCell>
                      )}
                      <TableCell className="py-3 font-semibold text-foreground">
                        <div className="flex items-center gap-2">
                          <span>
                            <EntityLink
                              type="employee"
                              id={sep.employeeId}
                              label={sep.employeeName || 'Employee'}
                            />
                          </span>
                          {sep.employeeCode && (
                            <Badge
                              variant="outline"
                              className="border-border bg-muted/60 px-1 py-0 font-mono text-[10px]"
                            >
                              <EntityLink
                                type="employee"
                                id={sep.employeeId}
                                label={sep.employeeCode}
                              />
                            </Badge>
                          )}
                        </div>
                      </TableCell>
                      <TableCell className="py-3">
                        <Badge
                          variant="secondary"
                          className="border-warning/20 bg-warning-soft text-[10px] font-semibold text-warning"
                        >
                          {sep.separationType
                            ? getEnumLabel(
                                'EmployeeSeparations',
                                'separationType',
                                sep.separationType,
                              )
                            : '-'}
                        </Badge>
                      </TableCell>
                      <TableCell className="py-3 text-muted-foreground">{noticeDate}</TableCell>
                      <TableCell className="py-3 font-medium text-foreground">{lastDay}</TableCell>
                      <TableCell className="py-3">
                        {sep.settlementDone ? (
                          <Badge
                            variant="secondary"
                            className="gap-1 border-success/20 bg-success-soft text-[10px] font-semibold text-success"
                          >
                            <CheckCircle2 className="h-3 w-3" />
                            <span>Settled</span>
                          </Badge>
                        ) : (
                          <Badge
                            variant="secondary"
                            className="gap-1 border-border bg-muted text-[10px] font-semibold text-muted-foreground"
                          >
                            <Clock className="h-3 w-3" />
                            <span>Pending Settlement</span>
                          </Badge>
                        )}
                      </TableCell>
                      <TableCell className="max-w-xs truncate py-3 text-muted-foreground">
                        {sep.reason || '-'}
                      </TableCell>
                    </TableRow>
                  );
                })}
              </TableBody>
            </Table>
          </div>
          <GridifyPagination
            page={state.page}
            pageSize={state.pageSize}
            totalCount={Number(separationsResponse?.count ?? separations.length)}
            onPageChange={state.setPage}
            onPageSizeChange={state.setPageSize}
          />
        </div>
      )}
      {manage && (
        <BatchOperationsBar
          selectedCount={selected.size}
          entityNamePlural="separations"
          onClearSelection={selection.clearSelection}
          customActions={
            <PermissionButton
              permission="employees.manage"
              variant="secondary"
              size="xs"
              onClick={() => setEditing(true)}
            >
              Edit selected
            </PermissionButton>
          }
        />
      )}
    </div>
  );
};
