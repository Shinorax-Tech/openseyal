import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { BatchResults, type BatchSummary } from '@/components/common/BatchResults';
import { parseBatchOperationResult } from '@/lib/batchOperations';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { RotateCcw, Pencil, Trash2 } from '@/components/ui/icons';
import { TableActionButton } from '@/components/common/TableActionButton';
import { NumberInput } from '@/components/common/NumberInput';
import { allAccess, capability } from '@/lib/access/permissions';
import { usePermissions } from '@/hooks/usePermissions';
import { PermissionButton } from '@/components/auth/PermissionButton';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { usePageSelection } from '@/hooks/usePageSelection';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import React, { useMemo, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  getSeyalFeaturesLeaveManagementBalancesGetBalancesEndpointQueryKey,
  getSeyalFeaturesLeaveManagementBalancesGetMyBalancesEndpointQueryKey,
  getSeyalFeaturesLeaveManagementTransactionsGetTransactionsEndpointQueryKey,
  getSeyalFeaturesLeaveManagementTransactionsGetMyTransactionsEndpointQueryKey,
  seyalFeaturesLeaveManagementBalancesBatchDeleteBalanceEndpoint,
  seyalFeaturesLeaveManagementBalancesBatchSetBalanceEndpoint,
  seyalFeaturesLeaveManagementBalancesGetBalancesEndpoint,
  seyalFeaturesLeaveManagementBalancesDeleteBalanceEndpoint,
  seyalFeaturesLeaveManagementBalancesRestoreBalanceEndpoint,
  useSeyalFeaturesLeaveManagementBalancesGetBalancesEndpoint,
} from '@/api/endpoints/leave-management/leave-management';
import type { SeyalFeaturesLeaveManagementBalancesEmployeeBalanceResponse } from '@/api/models';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { leaveFilter, errorStatus } from './leaveUtils';
import { LeaveBalanceAdjustmentDialog } from './LeaveBalanceAdjustmentDialog';
import { getEnumLabel, getFieldOptions } from '@/schema';

import { SearchSelect } from '@/components/common/SearchSelect';
import { FilterBar, FilterSearch, FilterSelect } from '@/components/common/filters';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Checkbox } from '@/components/ui/checkbox';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { IncludeDeletedToggle } from '@/components/common/filters';
import { PageHeader } from '@/components/common/PageHeader';
import { BatchOperationsBar } from '@/components/organization/batch/BatchOperationsBar';
import {
  DialogGrid,
  DialogBody,
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';

const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
  LookupContext.LeaveBalanceFilter,
);

const batchDirections = [
  { value: 'add', label: 'Add days' },
  { value: 'deduct', label: 'Deduct days' },
];

interface BatchFormRow {
  employeeId: string;
  leaveType: string;
  direction: string;
  days: string;
  note: string;
  ifMatch?: string;
}

export const LeaveBalancesView: React.FC = () => {
  const client = useQueryClient();
  const { check } = usePermissions();
  const url = useGridifyUrlParams({
    defaultPageSize: 15,
    allowedPageSizes: [10, 15, 25, 50],
    defaultOrderBy: 'employeeName asc',
    managedFilterKeys: ['branch', 'dept', 'leaveType', 'includeDeleted'],
  });
  const [searchInput, setSearchInput] = useDebouncedUrlSearch();
  const search = url.search;
  const branchId = url.getParam('branch') ?? '';
  const departmentId = url.getParam('dept') ?? '';
  const leaveType = url.getParam('leaveType') ?? '';
  const includeDeleted = url.getParam('includeDeleted') === 'true';
  const filter = useMemo(
    () =>
      leaveFilter('LeaveBalances', {
        search,
        fields: ['employeeName', 'employeeCode'],
        conditions: [
          ['branchId', branchId],
          ['departmentId', departmentId],
          ['leaveType', leaveType],
        ],
      }),
    [search, branchId, departmentId, leaveType],
  );
  const query = useSeyalFeaturesLeaveManagementBalancesGetBalancesEndpoint({
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy || undefined,
    filter,
    includeDeleted,
  });
  const rows = query.data?.data ?? [];
  const selection = usePageSelection(
    rows,
    (row) =>
      !row.deletedAt && Boolean(row.concurrencyToken) && Boolean(row.canEdit || row.canDelete),
    JSON.stringify([url.page, url.pageSize, url.orderBy, filter, includeDeleted]),
  );
  const { selectedIds, selectedRows, setSelectedIds } = selection;
  const deleteAccess = allAccess(
    selectedRows.map((row) => capability(row.canDelete, row.deleteDenialReason)),
  );
  const [adjusting, setAdjusting] = useState<{ open: boolean; balanceId?: string | null }>({
    open: false,
  });
  const [batchOpen, setBatchOpen] = useState(false);
  const [batchRows, setBatchRows] = useState<BatchFormRow[]>([
    { employeeId: '', leaveType: '', direction: 'add', days: '', note: '' },
  ]);
  const [batchResult, setBatchResult] = useState<BatchSummary | null>(null);
  const [batchError, setBatchError] = useState<string | null>(null);
  const [batchPending, setBatchPending] = useState(false);
  const [batchErrors, setBatchErrors] = useState<Record<number, string>>({});
  const closeBatch = () => {
    setBatchOpen(false);
    setBatchRows([{ employeeId: '', leaveType: '', direction: 'add', days: '', note: '' }]);
    setBatchError(null);
    setBatchErrors({});
  };
  const [rowErrors, setRowErrors] = useState<Record<string, string>>({});
  const [deleteTarget, setDeleteTarget] =
    useState<SeyalFeaturesLeaveManagementBalancesEmployeeBalanceResponse | null>(null);
  const leaveOptions = getFieldOptions('LeaveBalances', 'leaveType');
  const branchLoader = React.useCallback(
    (text: string, signal?: AbortSignal) => loadBranchOptions(text, signal),
    [],
  );
  const departmentLoader = React.useCallback(
    (text: string, signal?: AbortSignal) => loadDepartmentOptions(text, signal, branchId || null),
    [branchId],
  );
  const employeeLoader = React.useCallback(
    (text: string, signal?: AbortSignal) =>
      createLookupLoaders(LookupContext.LeaveBalanceTarget).loadEmployeeOptions(text, signal),
    [],
  );
  const refresh = () =>
    Promise.all([
      client.invalidateQueries({
        queryKey: getSeyalFeaturesLeaveManagementBalancesGetBalancesEndpointQueryKey(),
      }),
      client.invalidateQueries({
        queryKey: getSeyalFeaturesLeaveManagementBalancesGetMyBalancesEndpointQueryKey(),
      }),
      client.invalidateQueries({
        queryKey: getSeyalFeaturesLeaveManagementTransactionsGetTransactionsEndpointQueryKey(),
      }),
      client.invalidateQueries({
        queryKey: getSeyalFeaturesLeaveManagementTransactionsGetMyTransactionsEndpointQueryKey(),
      }),
    ]);

  const saveBatch = async () => {
    if (batchPending || !check('leaves.manage').allowed) return;
    setBatchError(null);
    if (
      batchRows.some(
        (row) => !row.employeeId || !row.leaveType || !row.days || Number(row.days) <= 0,
      )
    ) {
      toast.add({
        title: 'Complete each row',
        description:
          'Choose an employee, leave type, and a positive adjustment amount for every row.',
        type: 'error',
      });
      return;
    }
    const drafts = batchRows.map((row) => {
      const amount = Math.abs(Number(row.days));
      return {
        employeeId: row.employeeId,
        leaveType: row.leaveType as never,
        days: row.direction === 'deduct' ? -amount : amount,
        note: row.note || null,
        ifMatch: row.ifMatch,
      };
    });
    if (!drafts.length) return;
    const readBalance = async (item: (typeof drafts)[number]) => {
      const params = createResourceQueryBuilder('LeaveBalances')
        .setPageSize(1)
        .addResourceCondition('employeeId', ConditionalOperator.Equal, item.employeeId)
        .and()
        .addResourceCondition('leaveType', ConditionalOperator.Equal, item.leaveType)
        .build();
      const page = await seyalFeaturesLeaveManagementBalancesGetBalancesEndpoint({
        ...params,
        includeDeleted: true,
      });
      return page.data?.[0];
    };
    setBatchPending(true);
    try {
      const balances = await Promise.all(
        drafts.map(async (item) =>
          item.ifMatch
            ? item
            : {
                ...item,
                ifMatch: (await readBalance(item))?.concurrencyToken,
              },
        ),
      );
      const result = await seyalFeaturesLeaveManagementBalancesBatchSetBalanceEndpoint({
        balances,
      });
      setBatchResult(
        parseBatchOperationResult(
          result,
          balances.map((item, index) => ({
            name: `Row ${index + 1} · ${getEnumLabel('LeaveBalances', 'leaveType', item.leaveType)}`,
          })),
        ),
      );
      const failures = result.failed ?? [];
      await refresh();
      if (!failures.length) {
        closeBatch();
      } else {
        const failedRows = failures
          .map((failure) => ({ failure, item: balances[failure.index ?? -1] }))
          .filter(
            (
              entry,
            ): entry is { failure: (typeof failures)[number]; item: (typeof balances)[number] } =>
              Boolean(entry.item),
          );
        const refreshed = await Promise.allSettled(
          failedRows.map(({ failure, item }) =>
            failure.status === 412 ? readBalance(item) : Promise.resolve(undefined),
          ),
        );
        setBatchRows(
          failedRows.map(({ failure, item }, index) => {
            const read = refreshed[index];
            return {
              employeeId: item.employeeId,
              leaveType: item.leaveType,
              direction: item.days < 0 ? 'deduct' : 'add',
              days: String(Math.abs(item.days)),
              note: item.note ?? '',
              ifMatch:
                failure.status === 412
                  ? read.status === 'fulfilled'
                    ? read.value?.concurrencyToken
                    : undefined
                  : item.ifMatch,
            };
          }),
        );
        setBatchErrors(
          Object.fromEntries(
            failedRows.map(({ failure }, index) => {
              const read = refreshed[index];
              const message =
                Object.values(failure.errors ?? {})
                  .flat()
                  .join(', ') || 'Operation failed';
              return [
                index,
                failure.status === 412 && read.status === 'fulfilled' && read.value
                  ? `The balance changed. Review the latest available balance of ${read.value.availableBalance ?? 0} days before submitting again.`
                  : message,
              ];
            }),
          ),
        );
      }
      toast.add({
        title: 'Batch adjustment complete',
        description: `${result.successful?.length ?? 0} saved, ${result.failed?.length ?? 0} failed.`,
        type: result.failed?.length ? 'error' : 'success',
      });
    } catch (error: unknown) {
      setBatchError(getErrorMessage(error, 'Could not apply adjustments.'));
    } finally {
      setBatchPending(false);
    }
  };
  const removeOne = async () => {
    if (!deleteTarget?.canDelete) return;
    if (!deleteTarget?.id || !deleteTarget.concurrencyToken) return;
    try {
      await seyalFeaturesLeaveManagementBalancesDeleteBalanceEndpoint(deleteTarget.id, {
        headers: { 'If-Match': deleteTarget.concurrencyToken },
      });
      setDeleteTarget(null);
      await refresh();
    } catch (error: unknown) {
      if (errorStatus(error) === 412) {
        toast.add({
          title: 'Record changed',
          description: 'Record has changed by another user. Reloading latest data...',
          type: 'info',
        });
        await refresh();
      } else
        toast.add({
          title: 'Could not delete balance',
          description: getErrorMessage(error, 'Please try again.'),
          type: 'error',
        });
    }
  };
  const restore = async (row: SeyalFeaturesLeaveManagementBalancesEmployeeBalanceResponse) => {
    if (!row.canRestore) return;
    if (!row.id || !row.concurrencyToken) return;
    try {
      await seyalFeaturesLeaveManagementBalancesRestoreBalanceEndpoint(row.id, {
        headers: { 'If-Match': row.concurrencyToken },
      });
      await refresh();
      toast.add({
        title: 'Balance restored',
        description: 'The balance was restored.',
        type: 'success',
      });
    } catch (error: unknown) {
      if (errorStatus(error) === 412) {
        toast.add({
          title: 'Record changed',
          description: 'Record has changed by another user. Reloading latest data...',
          type: 'info',
        });
        await refresh();
      } else
        toast.add({
          title: 'Could not restore balance',
          description: getErrorMessage(error, 'Please try again.'),
          type: 'error',
        });
    }
  };
  const removeBatch = async () => {
    if (!deleteAccess.allowed) return;
    const items = selectedRows.flatMap((row) =>
      row.id && row.concurrencyToken ? [{ id: row.id, ifMatch: row.concurrencyToken }] : [],
    );
    if (!items.length) return;
    try {
      const result = await seyalFeaturesLeaveManagementBalancesBatchDeleteBalanceEndpoint({
        items,
      });
      const succeeded = new Set(
        (result.successful ?? []).map((item) => item.id).filter((id): id is string => Boolean(id)),
      );
      const errors: Record<string, string> = {};
      result.failed?.forEach((failure) => {
        const id = selectedRows[failure.index ?? -1]?.id;
        if (id)
          errors[id] =
            Object.values(failure.errors ?? {})
              .flat()
              .join(', ') || 'Operation failed';
      });
      setRowErrors(errors);
      setSelectedIds((previous) => new Set([...previous].filter((id) => !succeeded.has(id))));
      await refresh();
      toast.add({
        title: 'Batch delete complete',
        description: `${result.successful?.length ?? 0} deleted, ${result.failed?.length ?? 0} failed.`,
        type: result.failed?.length ? 'error' : 'success',
      });
    } catch (error: unknown) {
      toast.add({
        title: 'Could not delete balances',
        description: getErrorMessage(error, 'Please try again.'),
        type: 'error',
      });
    }
  };

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      batchRows.length !== 1 ||
      batchRows.some((row) =>
        Boolean(row.employeeId || row.leaveType || row.days || row.note || row.direction !== 'add'),
      ),
    disabled: batchPending,
    onClose: closeBatch,
    active: batchOpen,
  });
  return (
    <div className="flex flex-col gap-4">
      <PageHeader
        title="Leave Balances"
        actions={
          <>
            <PageHeaderButton
              permission="leaves.manage"
              variant="outline"
              onClick={() => {
                setBatchResult(null);
                setBatchErrors({});
                setBatchError(null);
                setBatchOpen(true);
              }}
            >
              Batch Adjust
            </PageHeaderButton>
            <PageHeaderButton
              permission="leaves.manage"
              onClick={() => setAdjusting({ open: true, balanceId: null })}
            >
              Adjust Balance
            </PageHeaderButton>
          </>
        }
      />
      <FilterBar
        actions={
          <IncludeDeletedToggle
            id="show-deleted-leave-balances"
            checked={includeDeleted}
            onCheckedChange={(checked) => url.setParam('includeDeleted', checked ? 'true' : null)}
          />
        }
      >
        <FilterSearch
          value={searchInput}
          onValueChange={setSearchInput}
          placeholder="Search employee name or code"
        />
        <SearchSelect
          value={branchId || null}
          onValueChange={(value) => url.setParams({ branch: value, dept: null })}
          loadOptions={branchLoader}
          placeholder="All branches"
          defaultOption={{ value: null, label: 'All branches' }}
          triggerClassName="w-44"
        />
        <SearchSelect
          value={departmentId || null}
          onValueChange={(value) => url.setParam('dept', value)}
          loadOptions={departmentLoader}
          placeholder="All departments"
          defaultOption={{ value: null, label: 'All departments' }}
          disabled={!branchId}
          triggerClassName="w-44"
        />
        <FilterSelect
          value={leaveType || 'all'}
          onValueChange={(value) => url.setParam('leaveType', value === 'all' ? null : value)}
          placeholder="All leave types"
          width="w-40"
          options={[{ value: 'all', label: 'All leave types' }, ...leaveOptions]}
        />
      </FilterBar>

      <div className="rounded-xl border border-border bg-card">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>
                <Checkbox
                  aria-label="Select eligible balances on this page"
                  checked={selection.allSelected}
                  indeterminate={selection.someSelected}
                  disabled={!selection.hasEligibleRows}
                  onCheckedChange={(checked) => selection.selectPage(checked === true)}
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="employeeName"
                  label="Employee"
                  sortField={url.getSortDirection('employeeName') ? 'employeeName' : null}
                  sortDirection={url.getSortDirection('employeeName')}
                  onSort={url.toggleSort}
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="branchName"
                  label="Branch"
                  sortField={url.getSortDirection('branchName') ? 'branchName' : null}
                  sortDirection={url.getSortDirection('branchName')}
                  onSort={url.toggleSort}
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="departmentName"
                  label="Department"
                  sortField={url.getSortDirection('departmentName') ? 'departmentName' : null}
                  sortDirection={url.getSortDirection('departmentName')}
                  onSort={url.toggleSort}
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="leaveType"
                  label="Leave type"
                  sortField={url.getSortDirection('leaveType') ? 'leaveType' : null}
                  sortDirection={url.getSortDirection('leaveType')}
                  onSort={url.toggleSort}
                />
              </TableHead>
              {[
                { field: 'accruedBalance', label: 'Accrued days' },
                { field: 'pendingDays', label: 'Pending days' },
                { field: 'availableBalance', label: 'Available days' },
              ].map(({ field, label }) => (
                <TableHead key={field}>
                  <SortableTableHead
                    field={field}
                    label={label}
                    sortField={url.getSortDirection(field) ? field : null}
                    sortDirection={url.getSortDirection(field)}
                    onSort={url.toggleSort}
                  />
                </TableHead>
              ))}
              <TableHead>Actions</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {query.isLoading && (
              <TableRow>
                <TableCell
                  colSpan={9}
                  className="py-10 text-center text-muted-foreground"
                  role="status"
                >
                  Loading balances…
                </TableCell>
              </TableRow>
            )}
            {rows.map((row) => (
              <TableRow key={row.id}>
                <TableCell>
                  <Checkbox
                    aria-label={`Select ${row.employeeName || 'balance'}`}
                    disabled={
                      !row.id ||
                      Boolean(row.deletedAt) ||
                      !row.concurrencyToken ||
                      !(row.canEdit || row.canDelete)
                    }
                    checked={Boolean(row.id && selectedIds.has(row.id))}
                    onCheckedChange={(checked) =>
                      row.id && selection.toggleRow(row.id, checked === true)
                    }
                  />
                </TableCell>
                <TableCell>
                  <EntityLink type="employee" id={row.employeeId} label={row.employeeName} />
                  <span className="block text-xs text-muted-foreground">
                    <EntityLink type="employee" id={row.employeeId} label={row.employeeCode} />
                  </span>
                  {row.id && rowErrors[row.id] ? (
                    <span className="block text-xs text-destructive" title={rowErrors[row.id]}>
                      {rowErrors[row.id]}
                    </span>
                  ) : null}
                </TableCell>
                <TableCell>
                  <EntityLink type="branch" id={row.branchId} label={row.branchName || '-'} />
                </TableCell>
                <TableCell>
                  <EntityLink
                    type="department"
                    id={row.departmentId}
                    label={row.departmentName || '-'}
                  />
                </TableCell>
                <TableCell>
                  {getEnumLabel('LeaveBalances', 'leaveType', String(row.leaveType))}
                </TableCell>
                <TableCell>{row.accruedBalance ?? 0}</TableCell>
                <TableCell>{row.pendingDays ?? 0}</TableCell>
                <TableCell>{row.availableBalance ?? 0}</TableCell>
                <TableCell className="space-x-1 text-right">
                  {row.deletedAt ? (
                    <TableActionButton
                      access={capability(row.canRestore, row.restoreDenialReason)}
                      onClick={() => void restore(row)}
                      label="Restore"
                      tone="success"
                    >
                      <RotateCcw aria-hidden="true" />
                    </TableActionButton>
                  ) : (
                    <div className="flex gap-1">
                      <TableActionButton
                        access={capability(row.canEdit, row.editDenialReason)}
                        onClick={() => setAdjusting({ open: true, balanceId: row.id })}
                        label="Adjust"
                      >
                        <Pencil aria-hidden="true" />
                      </TableActionButton>
                      <TableActionButton
                        access={capability(row.canDelete, row.deleteDenialReason)}
                        onClick={() => setDeleteTarget(row)}
                        label="Delete"
                        tone="destructive"
                      >
                        <Trash2 aria-hidden="true" />
                      </TableActionButton>
                    </div>
                  )}
                </TableCell>
              </TableRow>
            ))}
            {!rows.length && !query.isLoading ? (
              <TableRow>
                <TableCell colSpan={9} className="py-10 text-center text-muted-foreground">
                  No balances found.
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
          Could not load balances. Check your access and try again.
        </p>
      ) : null}
      <BatchOperationsBar
        selectedCount={selectedRows.length}
        entityNamePlural="balances"
        onClearSelection={selection.clearSelection}
        deleteAccess={deleteAccess}
        onOpenBatchDelete={() => void removeBatch()}
      />
      {adjusting.open ? (
        <LeaveBalanceAdjustmentDialog
          balanceId={adjusting.balanceId}
          onClose={() => setAdjusting({ open: false })}
        />
      ) : null}
      <Dialog open={batchOpen} onOpenChange={handleOpenChange}>
        <DialogContent layout="wide">
          <DialogHeader>
            <DialogTitle>Batch adjust balances</DialogTitle>
          </DialogHeader>
          <DialogBody className="space-y-3">
            <BatchResults result={batchResult} />
            <fieldset disabled={batchPending} className="space-y-3">
              {batchRows.map((row, index) => (
                <div className="rounded-lg border p-3" key={index}>
                  <DialogGrid columns={3} className="gap-2">
                    <SearchSelect
                      value={row.employeeId || null}
                      onValueChange={(value) =>
                        setBatchRows((all) =>
                          all.map((item, i) =>
                            i === index
                              ? { ...item, employeeId: value ?? '', ifMatch: undefined }
                              : item,
                          ),
                        )
                      }
                      loadOptions={employeeLoader}
                      placeholder="Employee"
                    />
                    <Select
                      value={row.leaveType}
                      onValueChange={(value) =>
                        setBatchRows((all) =>
                          all.map((item, i) =>
                            i === index
                              ? { ...item, leaveType: value ?? '', ifMatch: undefined }
                              : item,
                          ),
                        )
                      }
                    >
                      <SelectTrigger>
                        <SelectValue placeholder="Leave type">
                          {leaveOptions.find((option) => option.value === row.leaveType)?.label}
                        </SelectValue>
                      </SelectTrigger>
                      <SelectContent>
                        {leaveOptions.map((option) => (
                          <SelectItem key={option.value} value={option.value}>
                            {option.label}
                          </SelectItem>
                        ))}
                      </SelectContent>
                    </Select>
                    <Select
                      value={row.direction}
                      onValueChange={(value) =>
                        setBatchRows((all) =>
                          all.map((item, i) =>
                            i === index ? { ...item, direction: value ?? 'add' } : item,
                          ),
                        )
                      }
                    >
                      <SelectTrigger>
                        <SelectValue>
                          {batchDirections.find((option) => option.value === row.direction)?.label}
                        </SelectValue>
                      </SelectTrigger>
                      <SelectContent>
                        {batchDirections.map((option) => (
                          <SelectItem key={option.value} value={option.value}>
                            {option.label}
                          </SelectItem>
                        ))}
                      </SelectContent>
                    </Select>
                    <NumberInput
                      min="0.01"
                      step="0.01"
                      placeholder="Days"
                      value={row.days}
                      onChange={(event) =>
                        setBatchRows((all) =>
                          all.map((item, i) =>
                            i === index ? { ...item, days: event.target.value } : item,
                          ),
                        )
                      }
                    />
                    <Input
                      placeholder="Note"
                      value={row.note}
                      onChange={(event) =>
                        setBatchRows((all) =>
                          all.map((item, i) =>
                            i === index ? { ...item, note: event.target.value } : item,
                          ),
                        )
                      }
                    />
                  </DialogGrid>
                  {batchErrors[index] ? (
                    <p className="mt-2 text-xs text-destructive">{batchErrors[index]}</p>
                  ) : null}
                </div>
              ))}
              <PermissionButton
                permission="leaves.manage"
                size="sm"
                variant="outline"
                onClick={() =>
                  setBatchRows((all) => [
                    ...all,
                    { employeeId: '', leaveType: '', direction: 'add', days: '', note: '' },
                  ])
                }
              >
                Add row
              </PermissionButton>
            </fieldset>
            {batchError && (
              <p role="alert" className="text-sm text-destructive">
                {batchError}
              </p>
            )}
          </DialogBody>
          <DialogFooter>
            <Button variant="outline" disabled={batchPending} onClick={requestClose}>
              Cancel
            </Button>
            <Button disabled={batchPending} onClick={() => void saveBatch()}>
              {batchPending ? 'Applying…' : 'Apply adjustments'}
            </Button>
          </DialogFooter>
          {discardDialog}
        </DialogContent>
      </Dialog>
      <Dialog open={Boolean(deleteTarget)} onOpenChange={(open) => !open && setDeleteTarget(null)}>
        <DialogContent layout="one-column">
          <DialogHeader>
            <DialogTitle>Delete balance?</DialogTitle>
          </DialogHeader>
          <DialogFooter>
            <Button variant="outline" onClick={() => setDeleteTarget(null)}>
              Cancel
            </Button>
            <PermissionButton
              permission="leaves.manage"
              variant="destructive"
              access={capability(deleteTarget?.canDelete, deleteTarget?.deleteDenialReason)}
              onClick={() => void removeOne()}
            >
              Delete balance
            </PermissionButton>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
};
