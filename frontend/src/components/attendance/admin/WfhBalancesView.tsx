import { useMemo, useState } from 'react';
import { useSeyalFeaturesAttendanceWfhListWfhBalancesEndpoint } from '@/api/endpoints/attendance-wfh/attendance-wfh';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { usePermissions } from '@/hooks/usePermissions';
import { capability } from '@/lib/access/permissions';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';
import { getErrorMessage } from '@/lib/errorUtils';
import { getEnumLabel, getFieldOptions } from '@/schema';
import { PageHeader } from '@/components/common/PageHeader';
import { FilterBar, FilterSearch, FilterSelect } from '@/components/common/filters';
import { SearchSelect } from '@/components/common/SearchSelect';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { TableActionButton } from '@/components/common/TableActionButton';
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
import { Pencil } from '@/components/ui/icons';
import { WfhBalanceAdjustmentDialog } from './WfhBalanceAdjustmentDialog';
import { formatWfhDate, formatWfhDays } from './wfhBalanceUtils';

const columns = [
  ['employeeName', 'Employee'],
  ['branchName', 'Branch'],
  ['departmentName', 'Department'],
  ['period', 'Period'],
  ['allottedDays', 'Allotted'],
  ['adjustmentDays', 'Adjustments'],
  ['usedDays', 'Used'],
  ['pendingDays', 'Pending'],
  ['availableDays', 'Available'],
  ['eligibility', 'Eligibility'],
] as const;
const managedFilterKeys = ['branchId', 'departmentId', 'eligibility', 'period'];
const lookups = createLookupLoaders(LookupContext.WfhBalanceFilter);

export function WfhBalancesView() {
  const url = useGridifyUrlParams({ defaultOrderBy: 'employeeName asc', managedFilterKeys });
  const [search, setSearch] = useDebouncedUrlSearch();
  const [editingEmployeeId, setEditingEmployeeId] = useState<string | null>(null);
  const { check } = usePermissions();
  const branchId = url.getParam('branchId');
  const departmentId = url.getParam('departmentId');
  const eligibility = url.getParam('eligibility');
  const period = url.getParam('period');
  const departmentLoader = useMemo(
    () => createLookupLoaders(LookupContext.WfhBalanceFilter, { branchId }).loadDepartmentOptions,
    [branchId],
  );
  const builder = createResourceQueryBuilder('WfhBalances');
  if (url.search) {
    builder
      .startGroup()
      .addResourceCondition('employeeName', ConditionalOperator.Contains, url.search, false)
      .or()
      .addResourceCondition('employeeCode', ConditionalOperator.Contains, url.search, false)
      .endGroup();
  }
  for (const [field, value] of [
    ['branchId', branchId],
    ['departmentId', departmentId],
    ['eligibility', eligibility],
    ['period', period],
  ] as const) {
    if (value) builder.and(true).addResourceCondition(field, ConditionalOperator.Equal, value);
  }
  const query = useSeyalFeaturesAttendanceWfhListWfhBalancesEndpoint({
    ...builder.setPage(url.page).setPageSize(url.pageSize).build(),
    orderBy: url.orderBy,
  });
  const permission = check('attendance.manage');

  return (
    <div className="space-y-4">
      <PageHeader title="WFH Balances" />
      <FilterBar>
        <FilterSearch
          value={search}
          onValueChange={setSearch}
          placeholder="Search employee name or code…"
        />
        <SearchSelect
          value={branchId}
          onValueChange={(value) => url.setParams({ branchId: value, departmentId: null })}
          loadOptions={lookups.loadBranchOptions}
          placeholder="All branches"
          aria-label="Branch"
        />
        <SearchSelect
          key={branchId ?? 'all'}
          value={departmentId}
          onValueChange={(value) => url.setParam('departmentId', value)}
          loadOptions={departmentLoader}
          placeholder="All departments"
          aria-label="Department"
        />
        <FilterSelect
          value={eligibility ?? 'all'}
          onValueChange={(value) => url.setParam('eligibility', value)}
          options={[
            { value: 'all', label: 'All eligibility' },
            ...getFieldOptions('WfhBalances', 'eligibility'),
          ]}
          aria-label="Eligibility"
        />
        <FilterSelect
          value={period ?? 'all'}
          onValueChange={(value) => url.setParam('period', value)}
          options={[
            { value: 'all', label: 'All periods' },
            ...getFieldOptions('WfhBalances', 'period'),
          ]}
          aria-label="Allocation period"
        />
      </FilterBar>
      <div className="overflow-hidden rounded-xl border bg-card">
        <Table>
          <TableHeader>
            <TableRow>
              {columns.map(([field, label]) => (
                <TableHead
                  key={field}
                  className={field.endsWith('Days') ? 'text-right' : undefined}
                >
                  <SortableTableHead
                    field={field}
                    label={label}
                    sortField={url.getSortDirection(field) ? field : null}
                    sortDirection={url.getSortDirection(field)}
                    onSort={url.toggleSort}
                  />
                </TableHead>
              ))}
              <TableHead className="text-right">
                <span className="sr-only">Actions</span>
              </TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {query.isPending ? (
              <TableRow>
                <TableCell colSpan={11} className="py-10 text-center" role="status">
                  Loading WFH balances…
                </TableCell>
              </TableRow>
            ) : query.isError ? (
              <TableRow>
                <TableCell colSpan={11} className="py-10 text-center">
                  <div role="alert" className="space-y-3">
                    <p>{getErrorMessage(query.error, 'Could not load WFH balances.')}</p>
                    <Button variant="outline" onClick={() => void query.refetch()}>
                      Try again
                    </Button>
                  </div>
                </TableCell>
              </TableRow>
            ) : !query.data?.data?.length ? (
              <TableRow>
                <TableCell colSpan={11} className="py-10 text-center text-muted-foreground">
                  No employees found.
                </TableCell>
              </TableRow>
            ) : (
              query.data.data.map((row) => {
                const access = permission.allowed
                  ? capability(row.canAdjust, row.adjustDenialReason ?? undefined)
                  : permission;
                return (
                  <TableRow key={row.employeeId}>
                    <TableCell>
                      <EntityLink type="employee" id={row.employeeId} label={row.employeeName} />
                      <p className="text-xs text-muted-foreground">{row.employeeCode}</p>
                    </TableCell>
                    <TableCell>{row.branchName ?? '-'}</TableCell>
                    <TableCell>{row.departmentName ?? '-'}</TableCell>
                    <TableCell className="whitespace-nowrap">
                      {row.period ? getEnumLabel('WfhBalances', 'period', row.period) : '-'}
                      {row.periodStart && (
                        <p className="text-xs text-muted-foreground">
                          {formatWfhDate(row.periodStart)} – {formatWfhDate(row.periodEnd)}
                        </p>
                      )}
                    </TableCell>
                    {[
                      row.allottedDays,
                      row.adjustmentDays,
                      row.usedDays,
                      row.pendingDays,
                      row.availableDays,
                    ].map((value, index) => (
                      <TableCell key={columns[index + 4][0]} className="text-right tabular-nums">
                        {formatWfhDays(value)}
                      </TableCell>
                    ))}
                    <TableCell>
                      <Badge
                        variant="secondary"
                        className={
                          row.eligibility === 'Eligible'
                            ? 'bg-success-soft text-success'
                            : undefined
                        }
                      >
                        {row.eligibility
                          ? getEnumLabel('WfhBalances', 'eligibility', row.eligibility)
                          : '-'}
                      </Badge>
                    </TableCell>
                    <TableCell>
                      <div className="flex justify-end gap-1">
                        <TableActionButton
                          label="Adjust WFH balance"
                          access={access}
                          disabled={!row.employeeId}
                          onClick={() => setEditingEmployeeId(row.employeeId ?? null)}
                        >
                          <Pencil aria-hidden="true" />
                        </TableActionButton>
                      </div>
                    </TableCell>
                  </TableRow>
                );
              })
            )}
          </TableBody>
        </Table>
        <GridifyPagination
          page={url.page}
          pageSize={url.pageSize}
          totalCount={query.data?.count ?? 0}
          onPageChange={url.setPage}
          onPageSizeChange={url.setPageSize}
        />
      </div>
      {editingEmployeeId && (
        <WfhBalanceAdjustmentDialog
          key={editingEmployeeId}
          employeeId={editingEmployeeId}
          onClose={() => setEditingEmployeeId(null)}
        />
      )}
    </div>
  );
}
