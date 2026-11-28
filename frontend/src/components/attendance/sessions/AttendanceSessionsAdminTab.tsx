import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { TableActionButton } from '@/components/common/TableActionButton';
import { allAccess, capability } from '@/lib/access/permissions';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { usePageSelection } from '@/hooks/usePageSelection';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { ProfileAvatar } from '@/components/ui/avatar';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { invalidateAttendanceQueries } from '@/lib/attendanceQueries';
import React, { useEffect, useMemo, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  useSeyalFeaturesAttendanceSessionsGetSessionsEndpoint,
  useSeyalFeaturesAttendanceSessionsBatchCreateSessionEndpoint,
  useSeyalFeaturesAttendanceSessionsBatchDeleteSessionEndpoint,
  useSeyalFeaturesAttendanceSessionsDeleteSessionEndpoint,
  useSeyalFeaturesAttendanceSessionsRestoreSessionEndpoint,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import type { SeyalFeaturesAttendanceSessionsSessionResponse } from '@/api/models';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { useDebounce } from '@/hooks/useDebounce';
import { GridifyQueryBuilder, ConditionalOperator } from '@/lib/gridify';

import { SearchSelect } from '@/components/common/SearchSelect';
import {
  FilterBar,
  FilterDateRange,
  FilterSearch,
  FilterSelect,
} from '@/components/common/filters';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Badge } from '@/components/ui/badge';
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
import { BatchOperationsBar } from '@/components/organization/batch/BatchOperationsBar';
import { BatchDeleteModal } from '@/components/organization/batch/BatchDeleteModal';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { SessionModal } from './SessionModal';
import { ForceClockOutModal } from './ForceClockOutModal';
import { PageHeader } from '@/components/common/PageHeader';
import { RoutePlaybackModal } from '../telemetry/RoutePlaybackModal';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { setConcurrencyToken } from '@/api/axios-client';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { getBatchConstraints } from '@/schema';
import { format } from 'date-fns';
import { usePermissions } from '@/hooks/usePermissions';
import { Plus, Trash2, RotateCcw, Fingerprint, Upload, Loader2 } from '@/components/ui/icons';

const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
  LookupContext.SessionFilter,
);

const datePart = (value?: string) => (value ? value.slice(0, 10) : '-');
const timestamp = (value?: string) => {
  if (!value) return '-';
  const d = new Date(value);
  return Number.isNaN(d.getTime()) ? value : format(d, 'hh:mm:ss a');
};
const duration = (minutes?: number | null) => {
  if (minutes == null) return '-';
  return `${Math.floor(minutes / 60)}h ${minutes % 60}m`;
};

export const AttendanceSessionsAdminTab: React.FC = () => {
  const { check } = usePermissions();
  const client = useQueryClient();
  const batchConstraints = getBatchConstraints('AttendanceSessions');
  const {
    page,
    pageSize,
    orderBy,
    toggleSort,
    getSortDirection,
    setPage,
    setPageSize,
    setParam,
    setParams,
    getParam,
  } = useGridifyUrlParams({
    defaultPageSize: 20,
    defaultOrderBy: 'checkIn desc',
    managedFilterKeys: ['branch', 'dept', 'dateFrom', 'dateTo', 'status', 'includeDeleted'],
  });
  const searchQuery = getParam('search') || '';
  const [searchInput, setSearchInput] = useState(searchQuery);
  const debounced = useDebounce(searchInput, 300);
  useEffect(() => setSearchInput(searchQuery), [searchQuery]);
  useEffect(() => {
    if (debounced !== searchQuery) setParam('search', debounced || null);
  }, [debounced, searchQuery, setParam]);
  const branch = getParam('branch') || '';
  const dept = getParam('dept') || '';
  const dateFrom = getParam('dateFrom') || '';
  const dateTo = getParam('dateTo') || '';
  const state = getParam('status') || 'all';
  const includeDeleted = getParam('includeDeleted') === 'true';
  const filter = useMemo(() => {
    const b = new GridifyQueryBuilder();
    let any = false;
    const and = () => {
      if (any) b.and();
      any = true;
    };
    if (searchQuery.trim()) {
      and();
      b.startGroup()
        .addCondition('employeeName', ConditionalOperator.Contains, searchQuery.trim(), false)
        .or()
        .addCondition('employeeCode', ConditionalOperator.Contains, searchQuery.trim(), false)
        .or()
        .addCondition('departmentName', ConditionalOperator.Contains, searchQuery.trim(), false)
        .endGroup();
    }
    if (branch) {
      and();
      b.addCondition('branchId', ConditionalOperator.Equal, branch);
    }
    if (dept) {
      and();
      b.addCondition('departmentId', ConditionalOperator.Equal, dept);
    }
    if (dateFrom) {
      and();
      b.addCondition('date', ConditionalOperator.GreaterThanOrEqual, dateFrom);
    }
    if (dateTo) {
      and();
      b.addCondition('date', ConditionalOperator.LessThanOrEqual, dateTo);
    }
    if (state === 'active') {
      and();
      b.addCondition('checkOut', ConditionalOperator.Equal, 'null');
    } else if (state === 'completed') {
      and();
      b.addCondition('checkOut', ConditionalOperator.NotEqual, 'null');
    }
    return any ? b.build().filter : undefined;
  }, [searchQuery, branch, dept, dateFrom, dateTo, state]);
  const { data, isLoading } = useSeyalFeaturesAttendanceSessionsGetSessionsEndpoint({
    page,
    pageSize,
    filter,
    orderBy: orderBy || 'checkIn desc',
    includeDeleted,
  });
  const createBatch = useSeyalFeaturesAttendanceSessionsBatchCreateSessionEndpoint();
  const deleteBatch = useSeyalFeaturesAttendanceSessionsBatchDeleteSessionEndpoint();
  const deleteOne = useSeyalFeaturesAttendanceSessionsDeleteSessionEndpoint();
  const restore = useSeyalFeaturesAttendanceSessionsRestoreSessionEndpoint();
  const rows = data?.data || [];
  const total = data?.count || 0;
  const selection = usePageSelection(
    rows,
    (row) => !row.deletedAt && Boolean(row.concurrencyToken) && Boolean(row.canDelete),
    JSON.stringify([page, pageSize, orderBy, filter, includeDeleted]),
  );
  const { selectedIds: selected, setSelectedIds: setSelected } = selection;
  const deleteAccess = allAccess(
    selection.selectedRows.map((row) => capability(row.canDelete, row.deleteDenialReason)),
  );
  const [sessionModalOpen, setSessionModalOpen] = useState(false);
  const [forceSession, setForceSession] =
    useState<SeyalFeaturesAttendanceSessionsSessionResponse | null>(null);
  const [batchDeleteOpen, setBatchDeleteOpen] = useState(false);
  const [routeSession, setRouteSession] =
    useState<SeyalFeaturesAttendanceSessionsSessionResponse | null>(null);
  const [targetDeleteSession, setTargetDeleteSession] =
    useState<SeyalFeaturesAttendanceSessionsSessionResponse | null>(null);
  const [csvOpen, setCsvOpen] = useState(false);
  const [csv, setCsv] = useState('');
  const [csvError, setCsvError] = useState('');
  const closeCsv = () => {
    setCsvOpen(false);
    setCsv('');
    setCsvError('');
  };
  const invalidate = async () => {
    setSelected(new Set());
    await invalidateAttendanceQueries(client);
  };
  const onDelete = async (items: Array<{ id: string; ifMatch?: string }>) => {
    if (items.some((item) => rows.find((row) => row.id === item.id)?.canDelete !== true))
      throw new Error('Some selected sessions cannot be deleted.');
    return deleteBatch.mutateAsync({
      data: { items: items.map((item) => ({ id: item.id, ifMatch: item.ifMatch })) },
    });
  };
  const handleCsv = async () => {
    if (!check('attendance.manage').allowed) return;
    setCsvError('');
    const parsed = csv
      .split(/\r?\n/)
      .map((line) => line.trim())
      .filter(Boolean)
      .map((line) => line.split(',').map((v) => v.trim()));
    const lines = parsed[0]?.[0]?.toLowerCase() === 'employeeid' ? parsed.slice(1) : parsed;
    const invalid = lines.find((x) => x.length < 3 || !x[0] || !/^\d{4}-\d{2}-\d{2}$/.test(x[1]));
    if (!lines.length || invalid) {
      setCsvError(
        'Use one row per session: employeeId,date(YYYY-MM-DD),checkIn ISO,checkOut ISO optional.',
      );
      return;
    }
    if (batchConstraints?.MaxCreate && lines.length > batchConstraints.MaxCreate) {
      setCsvError(`This import is limited to ${batchConstraints.MaxCreate} sessions per batch.`);
      return;
    }
    try {
      await createBatch.mutateAsync({
        data: {
          sessions: lines.map((x) => ({
            employeeId: x[0],
            date: x[1],
            checkIn: x[2],
            checkOut: x[3] || null,
          })),
        },
      });
      closeCsv();
      await invalidate();
      toast.add({
        title: 'Sessions imported',
        description: `Submitted ${lines.length} session(s).`,
        type: 'success',
      });
    } catch (e) {
      setCsvError(getErrorMessage(e, 'Import failed.'));
    }
  };
  const restoreRow = async (row: SeyalFeaturesAttendanceSessionsSessionResponse) => {
    if (!row.canRestore) return;
    if (!row.id) return;
    if (row.concurrencyToken) setConcurrencyToken(row.id, row.concurrencyToken);
    try {
      await restore.mutateAsync({ id: row.id });
      await invalidate();
    } catch (e) {
      toast.add({
        title: 'Restore failed',
        description: getErrorMessage(e, 'Could not restore session.'),
        type: 'error',
      });
    }
  };
  const removeRow = async (row: SeyalFeaturesAttendanceSessionsSessionResponse) => {
    if (!row.canDelete) return;
    if (!row.id) return;
    if (row.concurrencyToken) setConcurrencyToken(row.id, row.concurrencyToken);
    try {
      await deleteOne.mutateAsync({ id: row.id });
      await invalidate();
    } catch (e) {
      toast.add({
        title: 'Delete failed',
        description: getErrorMessage(e, 'Could not delete session.'),
        type: 'error',
      });
    }
  };
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: Boolean(csv.trim()),
    disabled: createBatch.isPending,
    onClose: closeCsv,
    active: csvOpen,
  });
  return (
    <div className="space-y-5">
      <PageHeader
        title="Punch Sessions"
        actions={
          <>
            <PageHeaderButton
              permission="attendance.manage"
              variant="outline"
              onClick={() => {
                setCsvError('');
                setCsvOpen(true);
              }}
            >
              <Upload />
              Bulk Import
            </PageHeaderButton>
            {
              <PageHeaderButton
                permission="attendance.manage"
                onClick={() => {
                  setSessionModalOpen(true);
                }}
              >
                <Plus />
                Add Session
              </PageHeaderButton>
            }
          </>
        }
      />
      <FilterBar>
        <FilterSearch
          value={searchInput}
          onValueChange={setSearchInput}
          placeholder="Employee, code, department"
        />
        <SearchSelect
          value={branch || null}
          onValueChange={(v) => {
            setParams({ branch: v, dept: null });
          }}
          loadOptions={loadBranchOptions}
          placeholder="All branches"
          defaultOption={{ value: null, label: 'All branches' }}
          triggerClassName="w-44"
        />
        <SearchSelect
          value={dept || null}
          onValueChange={(v) => {
            setParam('dept', v);
          }}
          loadOptions={(q, s) => loadDepartmentOptions(q, s, branch || null)}
          placeholder="All departments"
          defaultOption={{ value: null, label: 'All departments' }}
          triggerClassName="w-44"
        />
        <FilterDateRange
          dateFrom={dateFrom}
          dateTo={dateTo}
          onChange={(from, to) => setParams({ dateFrom: from, dateTo: to })}
          placeholder="Date range"
        />
        <FilterSelect
          value={state}
          onValueChange={(value) => setParam('status', value === 'all' ? null : value)}
          placeholder="All session states"
          width="w-40"
          options={[
            { value: 'all', label: 'All session states' },
            { value: 'active', label: 'Active / Open' },
            { value: 'completed', label: 'Completed' },
          ]}
        />
        <IncludeDeletedToggle
          id="show-deleted-sessions"
          checked={includeDeleted}
          onCheckedChange={(checked) => setParam('includeDeleted', checked ? 'true' : null)}
        />
      </FilterBar>
      <div className="overflow-hidden rounded-xl border border-border bg-card">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>
                <Checkbox
                  checked={selection.allSelected}
                  indeterminate={selection.someSelected}
                  disabled={!selection.hasEligibleRows}
                  onCheckedChange={(checked) => selection.selectPage(checked === true)}
                  aria-label="Select page"
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="employeeName"
                  label="Employee"
                  sortField={getSortDirection('employeeName') ? 'employeeName' : null}
                  sortDirection={getSortDirection('employeeName')}
                  onSort={toggleSort}
                  className="h-7 px-0 text-xs font-semibold"
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="departmentName"
                  label="Department"
                  sortField={getSortDirection('departmentName') ? 'departmentName' : null}
                  sortDirection={getSortDirection('departmentName')}
                  onSort={toggleSort}
                  className="h-7 px-0 text-xs font-semibold"
                />{' '}
                /{' '}
                <SortableTableHead
                  field="branchName"
                  label="Branch"
                  sortField={getSortDirection('branchName') ? 'branchName' : null}
                  sortDirection={getSortDirection('branchName')}
                  onSort={toggleSort}
                  className="h-7 px-0 text-xs font-semibold"
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="date"
                  label="Date"
                  sortField={getSortDirection('date') ? 'date' : null}
                  sortDirection={getSortDirection('date')}
                  onSort={toggleSort}
                  className="h-7 px-0 text-xs font-semibold"
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="checkIn"
                  label="Check-In"
                  sortField={getSortDirection('checkIn') ? 'checkIn' : null}
                  sortDirection={getSortDirection('checkIn')}
                  onSort={toggleSort}
                  className="h-7 px-0 text-xs font-semibold"
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="checkOut"
                  label="Check-Out"
                  sortField={getSortDirection('checkOut') ? 'checkOut' : null}
                  sortDirection={getSortDirection('checkOut')}
                  onSort={toggleSort}
                  className="h-7 px-0 text-xs font-semibold"
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="totalMinutes"
                  label="Duration"
                  sortField={getSortDirection('totalMinutes') ? 'totalMinutes' : null}
                  sortDirection={getSortDirection('totalMinutes')}
                  onSort={toggleSort}
                  className="h-7 px-0 text-xs font-semibold"
                />
              </TableHead>
              <TableHead>Telemetry</TableHead>
              <TableHead>Actions</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {isLoading ? (
              <TableRow>
                <TableCell colSpan={9} className="py-10 text-center">
                  <Loader2 className="mx-auto size-5 animate-spin" />
                </TableCell>
              </TableRow>
            ) : rows.length === 0 ? (
              <TableRow>
                <TableCell colSpan={9} className="py-10 text-center text-muted-foreground">
                  No attendance sessions found.
                </TableCell>
              </TableRow>
            ) : (
              rows.map((row) => {
                const archived = Boolean(row.deletedAt);
                const active = !row.checkOut && !archived;
                const mins = row.totalMinutes;
                return (
                  <TableRow
                    key={row.id}
                    data-state={row.id && selected.has(row.id) ? 'selected' : undefined}
                    onActivate={row.id ? () => setRouteSession(row) : undefined}
                  >
                    <TableCell>
                      <Checkbox
                        checked={Boolean(row.id && selected.has(row.id))}
                        disabled={
                          Boolean(row.deletedAt) || !row.id || !(row.canEdit || row.canDelete)
                        }
                        onCheckedChange={(checked) =>
                          row.id && selection.toggleRow(row.id, checked === true)
                        }
                        aria-label={`Select ${row.employeeName || 'session'}`}
                      />
                    </TableCell>
                    <TableCell>
                      <div className="flex items-center gap-2">
                        <ProfileAvatar fallback="user" className="size-8" />
                        <div className="min-w-0">
                          <div className="truncate font-medium">
                            <EntityLink
                              type="employee"
                              id={row.employeeId}
                              label={row.employeeName || 'Employee'}
                            />
                          </div>
                          <code className="text-[11px] text-muted-foreground">
                            <EntityLink
                              type="employee"
                              id={row.employeeId}
                              label={row.employeeCode || '-'}
                            />
                          </code>
                        </div>
                      </div>
                    </TableCell>
                    <TableCell>
                      <Badge variant="secondary" className="mr-1">
                        <EntityLink
                          type="department"
                          id={row.departmentId}
                          label={row.departmentName || '-'}
                        />
                      </Badge>
                      <Badge variant="outline">
                        <EntityLink type="branch" id={row.branchId} label={row.branchName || '-'} />
                      </Badge>
                    </TableCell>
                    <TableCell>
                      <code>{datePart(row.date)}</code>
                    </TableCell>
                    <TableCell title={row.checkIn || undefined}>
                      <span>{timestamp(row.checkIn)}</span>
                    </TableCell>
                    <TableCell>
                      {active ? (
                        <Badge className="animate-pulse bg-success-soft text-success">
                          Active / Open
                        </Badge>
                      ) : (
                        timestamp(row.checkOut || undefined)
                      )}
                    </TableCell>
                    <TableCell>
                      <span
                        className={
                          mins != null && (mins < 240 || mins > 720)
                            ? 'font-mono font-semibold text-warning'
                            : 'font-mono'
                        }
                      >
                        {duration(mins)}
                      </span>
                    </TableCell>
                    <TableCell></TableCell>
                    <TableCell>
                      <div className="flex items-center gap-1">
                        {archived ? (
                          <TableActionButton
                            access={capability(row.canRestore, row.restoreDenialReason)}
                            onClick={() => restoreRow(row)}
                            title="Restore"
                            label="Restore"
                            tone="success"
                          >
                            <RotateCcw aria-hidden="true" />
                          </TableActionButton>
                        ) : active ? (
                          <>
                            <TableActionButton
                              access={capability(row.canEdit, row.editDenialReason)}
                              onClick={() => setForceSession(row)}
                              title="Force clock-out"
                              label="Force clock-out"
                            >
                              <Fingerprint aria-hidden="true" />
                            </TableActionButton>
                            <TableActionButton
                              access={capability(row.canDelete, row.deleteDenialReason)}
                              onClick={() => setTargetDeleteSession(row)}
                              title="Delete session"
                              label="Delete session"
                              tone="destructive"
                            >
                              <Trash2 aria-hidden="true" />
                            </TableActionButton>
                          </>
                        ) : (
                          <TableActionButton
                            access={capability(row.canDelete, row.deleteDenialReason)}
                            onClick={() => setTargetDeleteSession(row)}
                            title="Delete session"
                            label="Delete session"
                            tone="destructive"
                          >
                            <Trash2 aria-hidden="true" />
                          </TableActionButton>
                        )}
                      </div>
                    </TableCell>
                  </TableRow>
                );
              })
            )}
          </TableBody>
        </Table>
        <GridifyPagination
          page={page}
          pageSize={pageSize}
          totalCount={total}
          onPageChange={setPage}
          onPageSizeChange={setPageSize}
        />
      </div>
      {
        <BatchOperationsBar
          selectedCount={selection.selectedIds.size}
          onClearSelection={selection.clearSelection}
          deleteAccess={deleteAccess}
          onOpenBatchDelete={() => setBatchDeleteOpen(true)}
          entityNamePlural="sessions"
        />
      }
      <BatchDeleteModal
        open={batchDeleteOpen}
        onOpenChange={setBatchDeleteOpen}
        entityTypeLabel="sessions"
        items={rows
          .filter((r) => r.id && selected.has(r.id))
          .map((r) => ({
            id: r.id!,
            name: `${r.employeeName || 'Employee'} • ${datePart(r.date)}`,
            concurrencyToken: r.concurrencyToken,
          }))}
        onExecuteBatchDelete={onDelete}
        onSuccess={() => void invalidate()}
      />
      <ConfirmDialog
        open={Boolean(targetDeleteSession)}
        onOpenChange={(open) => !open && setTargetDeleteSession(null)}
        title="Delete Punch Session"
        description={`Are you sure you want to delete the session for ${targetDeleteSession?.employeeName || 'this employee'}?`}
        confirmLabel="Delete Session"
        onConfirm={async () => {
          if (targetDeleteSession) await removeRow(targetDeleteSession);
          setTargetDeleteSession(null);
        }}
      />
      <SessionModal
        open={sessionModalOpen}
        onOpenChange={setSessionModalOpen}
        onSaved={() => void invalidate()}
      />
      <ForceClockOutModal
        open={Boolean(forceSession)}
        onOpenChange={(v) => !v && setForceSession(null)}
        session={forceSession}
        onSaved={() => void invalidate()}
      />
      <RoutePlaybackModal
        sessionId={routeSession?.id || null}
        employeeName={routeSession?.employeeName}
        isOpen={Boolean(routeSession)}
        onClose={() => setRouteSession(null)}
        isStaleClosed={false}
      />
      <Dialog open={csvOpen} onOpenChange={handleOpenChange}>
        <DialogContent layout="one-column">
          <DialogHeader>
            <DialogTitle>Bulk Session Import</DialogTitle>
            <DialogDescription>
              Paste CSV rows in the format employeeId,date,checkIn,checkOut. Timestamps should
              include an ISO timezone offset.
            </DialogDescription>
          </DialogHeader>
          <DialogBody>
            <textarea
              className="min-h-40 w-full rounded-md border border-input bg-background p-3 font-mono text-xs"
              value={csv}
              disabled={createBatch.isPending}
              onChange={(e) => setCsv(e.target.value)}
              placeholder="employeeId,date,checkIn,checkOut"
            />
            {csvError && <p className="text-sm text-destructive">{csvError}</p>}
          </DialogBody>
          <DialogFooter>
            <Button variant="outline" onClick={requestClose}>
              Cancel
            </Button>
            <Button onClick={handleCsv} disabled={createBatch.isPending}>
              {createBatch.isPending ? 'Importing…' : 'Import Sessions'}
            </Button>
          </DialogFooter>
          {discardDialog}
        </DialogContent>
      </Dialog>
    </div>
  );
};
