import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import React, { useMemo } from 'react';
import { useSeyalFeaturesLeaveManagementTransactionsGetTransactionsEndpoint } from '@/api/endpoints/leave-management/leave-management';
import type { SeyalFeaturesLeaveManagementTransactionsLeaveTransactionResponse } from '@/api/models';
import { getEnumLabel, getFieldOptions } from '@/schema';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { leaveDate } from './leaveUtils';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';

import {
  FilterBar,
  FilterDateRange,
  FilterSearch,
  FilterSelect,
} from '@/components/common/filters';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { SearchSelect } from '@/components/common/SearchSelect';

import { Badge } from '@/components/ui/badge';
import { PageHeader } from '@/components/common/PageHeader';

const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
  LookupContext.LeaveTransactionFilter,
);

export const LeaveTransactionsView: React.FC = () => {
  const url = useGridifyUrlParams({
    defaultPageSize: 15,
    allowedPageSizes: [10, 15, 25, 50],
    defaultOrderBy: 'createdAt desc',
  });
  const search = url.getParam('search') || '';
  const leaveType = url.getParam('leaveType') || '';
  const type = url.getParam('type') || '';
  const branchId = url.getParam('branch') || '';
  const departmentId = url.getParam('dept') || '';
  const dateFrom = url.getParam('dateFrom') || '';
  const dateTo = url.getParam('dateTo') || '';
  const filter = useMemo(() => {
    const builder = createResourceQueryBuilder('LeaveTransactions');
    let hasCondition = false;
    const and = () => {
      if (hasCondition) builder.and();
      hasCondition = true;
    };
    if (search.trim()) {
      and();
      builder
        .startGroup()
        .addResourceCondition('employeeName', ConditionalOperator.Contains, search.trim(), false)
        .or()
        .addResourceCondition('employeeCode', ConditionalOperator.Contains, search.trim(), false)
        .endGroup();
    }
    if (leaveType) {
      and();
      builder.addResourceCondition('leaveType', ConditionalOperator.Equal, leaveType);
    }
    if (type) {
      and();
      builder.addResourceCondition('type', ConditionalOperator.Equal, type);
    }
    if (branchId) {
      and();
      builder.addResourceCondition('branchId', ConditionalOperator.Equal, branchId);
    }
    if (departmentId) {
      and();
      builder.addResourceCondition('departmentId', ConditionalOperator.Equal, departmentId);
    }
    if (dateFrom) {
      and();
      builder.addResourceCondition('createdAt', ConditionalOperator.GreaterThanOrEqual, dateFrom);
    }
    if (dateTo) {
      and();
      builder.addResourceCondition(
        'createdAt',
        ConditionalOperator.LessThanOrEqual,
        `${dateTo}T23:59:59`,
      );
    }
    return builder.build().filter;
  }, [search, leaveType, type, branchId, departmentId, dateFrom, dateTo]);
  const query = useSeyalFeaturesLeaveManagementTransactionsGetTransactionsEndpoint({
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy || undefined,
    filter,
    includeDeleted: false,
  });
  const leaveTypeOptions = getFieldOptions('LeaveTransactions', 'leaveType');
  const transactionTypeOptions = getFieldOptions('LeaveTransactions', 'type');
  const rows = query.data?.data ?? [];
  const badgeType = (value?: string) =>
    value === 'Credit' ? 'default' : value === 'Debit' ? 'destructive' : 'secondary';

  return (
    <div className="flex flex-col gap-4">
      <PageHeader title="Leave Transactions" />
      <FilterBar>
        <FilterSearch
          placeholder="Employee name or code"
          value={search}
          onValueChange={(value) => url.setParam('search', value || null)}
        />
        <SearchSelect
          value={branchId || null}
          onValueChange={(value) => url.setParams({ branch: value, dept: null })}
          loadOptions={loadBranchOptions}
          initialOption={
            branchId
              ? {
                  value: branchId,
                  label:
                    rows.find((row) => row.branchId === branchId)?.branchName || 'Selected branch',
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
          onValueChange={(value) => url.setParam('dept', value)}
          loadOptions={(query, signal) => loadDepartmentOptions(query, signal, branchId || null)}
          initialOption={
            departmentId
              ? {
                  value: departmentId,
                  label:
                    rows.find((row) => row.departmentId === departmentId)?.departmentName ||
                    'Selected department',
                }
              : null
          }
          placeholder="All departments"
          defaultOption={{ value: null, label: 'All departments' }}
          searchPlaceholder="Search departments..."
          triggerClassName="w-44"
          disabled={!branchId}
        />
        <FilterSelect
          value={leaveType || 'all'}
          onValueChange={(value) => url.setParam('leaveType', value === 'all' ? null : value)}
          placeholder="All leave types"
          options={[{ value: 'all', label: 'All leave types' }, ...leaveTypeOptions]}
        />
        <FilterSelect
          value={type || 'all'}
          onValueChange={(value) => url.setParam('type', value === 'all' ? null : value)}
          placeholder="All transactions"
          options={[{ value: 'all', label: 'All transactions' }, ...transactionTypeOptions]}
        />
        <FilterDateRange
          dateFrom={dateFrom}
          dateTo={dateTo}
          onChange={(from, to) => url.setParams({ dateFrom: from, dateTo: to })}
        />
      </FilterBar>
      <div className="rounded-xl border border-border bg-card">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>
                <SortableTableHead
                  field="createdAt"
                  label="Timestamp"
                  sortField={url.getSortDirection('createdAt') ? 'createdAt' : null}
                  sortDirection={url.getSortDirection('createdAt')}
                  onSort={url.toggleSort}
                  className="h-7 px-0 text-xs font-semibold"
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="employeeName"
                  label="Employee"
                  sortField={url.getSortDirection('employeeName') ? 'employeeName' : null}
                  sortDirection={url.getSortDirection('employeeName')}
                  onSort={url.toggleSort}
                  className="h-7 px-0 text-xs font-semibold"
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="leaveType"
                  label="Leave type"
                  sortField={url.getSortDirection('leaveType') ? 'leaveType' : null}
                  sortDirection={url.getSortDirection('leaveType')}
                  onSort={url.toggleSort}
                  className="h-7 px-0 text-xs font-semibold"
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="type"
                  label="Transaction"
                  sortField={url.getSortDirection('type') ? 'type' : null}
                  sortDirection={url.getSortDirection('type')}
                  onSort={url.toggleSort}
                  className="h-7 px-0 text-xs font-semibold"
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="change"
                  label="Change"
                  sortField={url.getSortDirection('change') ? 'change' : null}
                  sortDirection={url.getSortDirection('change')}
                  onSort={url.toggleSort}
                  className="h-7 px-0 text-xs font-semibold"
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="note"
                  label="Note"
                  sortField={url.getSortDirection('note') ? 'note' : null}
                  sortDirection={url.getSortDirection('note')}
                  onSort={url.toggleSort}
                  className="h-7 px-0 text-xs font-semibold"
                />
              </TableHead>
              <TableHead>Reference</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {rows.map((row: SeyalFeaturesLeaveManagementTransactionsLeaveTransactionResponse) => (
              <TableRow key={row.id}>
                <TableCell>{leaveDate(row.createdAt)}</TableCell>
                <TableCell>
                  <EntityLink type="employee" id={row.employeeId} label={row.employeeName} />
                  <span className="block text-xs text-muted-foreground">
                    <EntityLink type="employee" id={row.employeeId} label={row.employeeCode} />
                  </span>
                </TableCell>
                <TableCell>
                  {getEnumLabel('LeaveTransactions', 'leaveType', String(row.leaveType))}
                </TableCell>
                <TableCell>
                  <Badge variant={badgeType(row.type)}>
                    {getEnumLabel('LeaveTransactions', 'type', String(row.type))}
                  </Badge>
                </TableCell>
                <TableCell
                  className={Number(row.change) >= 0 ? 'text-success' : 'text-destructive'}
                >
                  {Number(row.change) > 0 ? '+' : ''}
                  {row.change}
                </TableCell>
                <TableCell>{row.note || '-'}</TableCell>
                <TableCell>
                  {row.referenceId ? (
                    <EntityLink type="leaveRequest" id={row.referenceId} label="Leave request" />
                  ) : (
                    '-'
                  )}
                </TableCell>
              </TableRow>
            ))}
            {!rows.length && !query.isLoading ? (
              <TableRow>
                <TableCell colSpan={7} className="py-10 text-center text-muted-foreground">
                  No transactions found.
                </TableCell>
              </TableRow>
            ) : null}
          </TableBody>
        </Table>
        <GridifyPagination
          page={url.page}
          pageSize={url.pageSize}
          totalCount={query.data?.count ?? 0}
          onPageChange={url.setPage}
          onPageSizeChange={url.setPageSize}
          pageSizeOptions={[10, 15, 25, 50]}
        />
      </div>
      {query.isError ? (
        <p className="text-sm text-destructive">
          Could not load leave transactions. Check your access and try again.
        </p>
      ) : null}
    </div>
  );
};
