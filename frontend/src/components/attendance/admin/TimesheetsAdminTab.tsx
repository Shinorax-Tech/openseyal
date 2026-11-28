import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { TableActionButton } from '@/components/common/TableActionButton';
import { NumberInput } from '@/components/common/NumberInput';
import { SeyalDomainEnumsAttendanceStatus } from '@/api/models';
import { capability } from '@/lib/access/permissions';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { useTabState } from '@/hooks/useTabState';
import { usePageSelection } from '@/hooks/usePageSelection';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import React, { useState, useMemo } from 'react';
import { useNavigate } from 'react-router-dom';
import { Loader2, CalendarPlus, CalendarCheck2, Pencil, Save, X } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Checkbox } from '@/components/ui/checkbox';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { useQueryClient } from '@tanstack/react-query';
import {
  useSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpoint,
  seyalFeaturesAttendanceTimesheetsUpdateTimeSheetEndpoint,
  seyalFeaturesAttendanceTimesheetsGetTimesheetsEndpoint,
  useSeyalFeaturesAttendanceTimesheetsBatchUpdateTimeSheetEndpoint,
  useSeyalFeaturesAttendanceTimesheetsGenerateTimesheetsEndpoint,
  getSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpointQueryKey,
  getSeyalFeaturesAttendanceTimelineGetAttendanceTimelineEndpointQueryKey,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { SearchSelect } from '@/components/common/SearchSelect';
import {
  FilterBar,
  FilterDateRange,
  FilterSearch,
  FilterSelect,
} from '@/components/common/filters';

import { getEnumLabel, getFieldOptions } from '@/schema';
import { useOptimisticRecord } from '@/hooks/useOptimisticRecord';
import { ifMatch } from '@/lib/batchEditor';
import {
  SeyalFeaturesAttendanceTimesheetsUpdateTimeSheetRequest,
  SeyalFeaturesAttendanceTimesheetsTimeSheetResponse,
} from '@/api/models';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { IncludeDeletedToggle } from '@/components/common/filters';
import { TimesheetDetailSheet } from './TimesheetDetailSheet';
import { TimesheetDialogs } from './TimesheetDialogs';
import { usePermissions } from '@/hooks/usePermissions';
import { PageHeader } from '@/components/common/PageHeader';
import { BatchOperationsBar } from '@/components/organization/batch/BatchOperationsBar';
import { AttendanceTimelineTab } from './AttendanceTimelineTab';
import { PageTabs } from '@/components/common/PageTabs';
import { SortableTableHead } from '@/components/common/SortableTableHead';

const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
  LookupContext.TimesheetFilter,
);

export const TimesheetsAdminTab: React.FC = () => {
  const { getParam, setParams } = useGridifyUrlParams();
  const view = useTabState({
    storageKey: 'attendance.timesheets',
    requestedTab: getParam('view'),
    tabs: ['records', 'timeline'],
    defaultTab: 'records',
  });
  const records = view === 'records';
  const tabs = (
    <PageTabs
      value={records ? 'records' : 'timeline'}
      tabs={[
        { value: 'records', label: 'Records' },
        { value: 'timeline', label: 'Timeline' },
      ]}
      onValueChange={(view) => setParams({ tab: view, page: 1, orderBy: null })}
    />
  );
  return records ? <TimesheetRecordsTab tabs={tabs} /> : <AttendanceTimelineTab tabs={tabs} />;
};

const TimesheetRecordsTab: React.FC<{ tabs: React.ReactNode }> = ({ tabs }) => {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const { check } = usePermissions();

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
    defaultPageSize: 15,
    defaultOrderBy: 'date desc',
    allowedPageSizes: [10, 15, 20, 50, 100],
    managedFilterKeys: ['status', 'branch', 'dept', 'dateFrom', 'dateTo', 'includeDeleted'],
  });

  // URL search params
  const searchQuery = getParam('search') || '';
  const statusFilter = getParam('status') || 'all';
  const branchFilter = getParam('branch') || 'all';
  const deptFilter = getParam('dept') || 'all';
  const dateFrom = getParam('dateFrom') || '';
  const dateTo = getParam('dateTo') || '';
  const includeDeleted = getParam('includeDeleted') === 'true';

  // Debounced search input
  const [searchInput, setSearchInput] = useDebouncedUrlSearch();

  // Bulk Selection States
  const [selectedTimesheetId, setSelectedTimesheetId] = useState<string | null>(null);

  const emptyEdit = {
    id: '',
    employeeName: '',
    status: undefined as SeyalFeaturesAttendanceTimesheetsUpdateTimeSheetRequest['status'],
    hoursObserved: '',
  };
  const editor = useOptimisticRecord('timesheet-inline', { draft: emptyEdit });
  const editingRowId = editor.draft.id;
  const editStatus = editor.draft.status ?? '';
  const editHoursObserved = editor.draft.hoursObserved;
  const rowUpdatingId = editor.busy ? editingRowId : null;
  const [rowSuccessFlashId, setRowSuccessFlashId] = useState<string | null>(null);

  // 207 Multi-Status Drawer State
  const [multiStatusResult, setMultiStatusResult] = useState<{
    total: number;
    successful: number;
    failedItems: Array<{ id?: string; error?: string; reason?: string }>;
  } | null>(null);
  const [isMultiStatusOpen, setIsMultiStatusOpen] = useState(false);

  // Bulk Generate Dialog
  const [isGenerateOpen, setIsGenerateOpen] = useState(false);
  const [generateDate, setGenerateDate] = useState(new Date().toISOString().slice(0, 10));
  const [generateSuccess, setGenerateSuccess] = useState<string | null>(null);

  // Schema options
  const statusOptions = useMemo(() => {
    return getFieldOptions('TimeSheets', 'status');
  }, []);

  // Construct Gridify filter string
  const gridifyFilter = useMemo(() => {
    const builder = createResourceQueryBuilder('TimeSheets');
    let hasCondition = false;
    const and = () => {
      if (hasCondition) builder.and();
      hasCondition = true;
    };
    if (searchQuery.trim()) {
      and();
      builder
        .startGroup()
        .addResourceCondition(
          'employeeName',
          ConditionalOperator.Contains,
          searchQuery.trim(),
          false,
        )
        .or()
        .addResourceCondition(
          'employeeCode',
          ConditionalOperator.Contains,
          searchQuery.trim(),
          false,
        )
        .endGroup();
    }
    if (statusFilter !== 'all') {
      and();
      builder.addResourceCondition('status', ConditionalOperator.Equal, statusFilter);
    }
    if (branchFilter && branchFilter !== 'all') {
      and();
      builder.addResourceCondition('branchId', ConditionalOperator.Equal, branchFilter);
    }
    if (deptFilter && deptFilter !== 'all') {
      and();
      builder.addResourceCondition('departmentId', ConditionalOperator.Equal, deptFilter);
    }
    if (dateFrom && dateTo) {
      and();
      builder
        .startGroup()
        .addResourceCondition('date', ConditionalOperator.GreaterThanOrEqual, dateFrom)
        .and()
        .addResourceCondition('date', ConditionalOperator.LessThanOrEqual, dateTo)
        .endGroup();
    } else if (dateFrom) {
      and();
      builder.addResourceCondition('date', ConditionalOperator.GreaterThanOrEqual, dateFrom);
    } else if (dateTo) {
      and();
      builder.addResourceCondition('date', ConditionalOperator.LessThanOrEqual, dateTo);
    }
    return hasCondition ? builder.build().filter : undefined;
  }, [searchQuery, statusFilter, branchFilter, deptFilter, dateFrom, dateTo]);

  // Query Timesheets with sort, filter, and includeDeleted
  const { data: timesheetsData, isLoading } =
    useSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpoint({
      page,
      pageSize,
      filter: gridifyFilter,
      orderBy: orderBy || 'date desc',
      includeDeleted,
    });

  // Mutations
  const batchUpdateMutation = useSeyalFeaturesAttendanceTimesheetsBatchUpdateTimeSheetEndpoint();
  const generateTimesheetsMutation =
    useSeyalFeaturesAttendanceTimesheetsGenerateTimesheetsEndpoint();

  const rows = timesheetsData?.data || [];
  const totalCount = timesheetsData?.count || 0;

  const selection = usePageSelection(
    rows,
    (row) => row.canEdit === true && !row.deletedAt && Boolean(row.concurrencyToken),
    JSON.stringify([page, pageSize, orderBy, gridifyFilter, includeDeleted]),
  );
  const { selectedIds, selectedRows, setSelectedIds } = selection;

  const readEdit = async (id: string) => {
    const query = createResourceQueryBuilder('TimeSheets')
      .addResourceCondition('id', ConditionalOperator.Equal, id)
      .setPage(1)
      .setPageSize(1)
      .build();
    const response = await seyalFeaturesAttendanceTimesheetsGetTimesheetsEndpoint({
      ...query,
      includeDeleted,
    });
    const latest = response.data?.[0];
    if (!latest?.id || latest.deletedAt) throw new Error('This timesheet is no longer available.');
    if (!latest.canEdit)
      throw new Error(latest.editDenialReason || 'You cannot edit this timesheet.');
    if (!latest.concurrencyToken) throw new Error('Reload the timesheet before editing.');
    return {
      draft: {
        id: latest.id,
        employeeName: latest.employeeName || 'Selected Employee',
        status: latest.status,
        hoursObserved: latest.hoursObserved == null ? '' : String(latest.hoursObserved),
      },
      token: latest.concurrencyToken,
    };
  };

  const startInlineEdit = async (row: SeyalFeaturesAttendanceTimesheetsTimeSheetResponse) => {
    if (!row.canEdit || !row.id || editor.locked) return;
    const result = await editor.reload(() => readEdit(row.id!));
    if (!result.ok && result.error)
      toast.add({
        title: 'Could not load timesheet',
        description: getErrorMessage(result.error),
        type: 'error',
      });
  };

  const cancelInlineEdit = () => {
    editor.initialize({ draft: emptyEdit });
  };

  const reloadInlineEdit = async () => {
    const result = await editor.reload(({ draft }) => readEdit(draft.id));
    if (result.ok)
      void queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpointQueryKey(),
      });
    else if (result.error)
      toast.add({
        title: 'Could not reload timesheet',
        description: getErrorMessage(result.error),
        type: 'error',
      });
  };

  const saveInlineEdit = async (row: SeyalFeaturesAttendanceTimesheetsTimeSheetResponse) => {
    if (!row.canEdit || !row.id || row.id !== editor.draft.id || !editor.token) return;
    const result = await editor.save(async ({ draft, token }) => {
      const saved = await seyalFeaturesAttendanceTimesheetsUpdateTimeSheetEndpoint(
        draft.id,
        {
          status: draft.status,
          hoursObserved: draft.hoursObserved ? Number(draft.hoursObserved) : null,
        },
        { headers: { 'If-Match': ifMatch(token ?? undefined) } },
      );
      return { draft, token: saved.concurrencyToken };
    });
    if (result.ok) {
      setRowSuccessFlashId(row.id);
      setTimeout(() => setRowSuccessFlashId(null), 1500);
      cancelInlineEdit();
      void queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpointQueryKey(),
      });
      void queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceTimelineGetAttendanceTimelineEndpointQueryKey(),
      });
    } else if (result.error) {
      toast.add({
        title: 'Update failed',
        description: getErrorMessage(result.error, 'Failed to update timesheet.'),
        type: 'error',
      });
    }
  };

  // Bulk Operations
  const handleBatchStatus = async (targetStatus: string) => {
    if (selectedIds.size === 0 || selectedRows.some((row) => row.canEdit !== true)) return;

    const status = Object.values(SeyalDomainEnumsAttendanceStatus).find(
      (value) => value === targetStatus,
    );
    if (!status) return;

    const updates = selectedRows.map((r) => ({
      id: r.id,
      ifMatch: r.concurrencyToken,
      status,
      hoursObserved: r.hoursObserved,
    }));

    try {
      const resp = await batchUpdateMutation.mutateAsync({
        data: { updates },
      });

      const successfulCount = resp?.successful?.length ?? 0;
      const failed = resp?.failed || [];

      if (failed.length > 0) {
        setMultiStatusResult({
          total: updates.length,
          successful: successfulCount,
          failedItems: failed.map((failure) => ({
            id: selectedRows[failure.index ?? -1]?.id,
            error:
              Object.values(failure.errors ?? {})
                .flat()
                .join(', ') || 'Concurrency or validation conflict',
          })),
        });
        setIsMultiStatusOpen(true);
      }

      setSelectedIds(
        new Set(
          failed.flatMap((failure) => {
            const id = selectedRows[failure.index ?? -1]?.id;
            return id ? [id] : [];
          }),
        ),
      );
      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpointQueryKey(),
      });
      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceTimelineGetAttendanceTimelineEndpointQueryKey(),
      });
    } catch (err: unknown) {
      toast.add({
        title: 'Batch update failed',
        description: getErrorMessage(err, 'Batch update encountered an error.'),
        type: 'error',
      });
    }
  };

  // Bulk Generate Timesheets
  const handleGenerateTimesheets = async () => {
    if (!check('attendance.manage').allowed) return;
    if (!generateDate) return;

    try {
      await generateTimesheetsMutation.mutateAsync({
        data: { date: generateDate },
      });

      setGenerateSuccess(`Timesheets for ${generateDate} generated successfully.`);
      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpointQueryKey(),
      });
      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceTimelineGetAttendanceTimelineEndpointQueryKey(),
      });
      setTimeout(() => {
        setIsGenerateOpen(false);
        setGenerateSuccess(null);
      }, 1200);
    } catch (err: unknown) {
      toast.add({
        title: 'Generation failed',
        description: getErrorMessage(err, 'Failed to generate timesheets.'),
        type: 'error',
      });
    }
  };

  const getStatusBadge = (status?: string) => {
    const label = getEnumLabel('TimeSheets', 'status', status ?? 'Pending');
    switch (status) {
      case 'Present':
        return (
          <Badge className="border border-success/30 bg-success-soft text-success">{label}</Badge>
        );
      case 'Late':
        return (
          <Badge className="border border-warning/30 bg-warning-soft text-warning">{label}</Badge>
        );
      case 'WorkFromHome':
        return <Badge className="border border-info/30 bg-info-soft text-info">{label}</Badge>;
      case 'Absent':
        return (
          <Badge className="border border-destructive/30 bg-destructive-soft text-destructive">
            {label}
          </Badge>
        );
      case 'Holiday':
        return (
          <Badge className="border border-primary/30 bg-primary-soft text-primary">{label}</Badge>
        );
      case 'RestDay':
        return (
          <Badge className="border border-border bg-secondary text-muted-foreground">{label}</Badge>
        );
      default:
        return (
          <Badge variant="outline" className="border-border text-muted-foreground">
            {label}
          </Badge>
        );
    }
  };

  return (
    <div className="flex animate-in flex-col gap-5 duration-200 fade-in">
      <PageHeader
        title="Timesheets"
        actions={
          <>
            <PageHeaderButton
              variant="outline"
              access={check('attendance.manage')}
              onClick={() => navigate('/attendance/backfill')}
            >
              <CalendarCheck2 />
              Backfill Attendance
            </PageHeaderButton>
            <PageHeaderButton
              access={check('attendance.manage')}
              onClick={() => setIsGenerateOpen(true)}
            >
              <CalendarPlus />
              Generate Timesheets
            </PageHeaderButton>
          </>
        }
      />
      {tabs}

      {/* Gridify Search & Filters Bar synced with URL search params */}
      <FilterBar
        actions={
          <IncludeDeletedToggle
            id="show-deleted-timesheets"
            checked={includeDeleted}
            onCheckedChange={(checked) => setParam('includeDeleted', checked ? 'true' : null)}
          />
        }
      >
        <FilterSearch
          placeholder="Search employee name or code..."
          value={searchInput}
          onValueChange={setSearchInput}
        />

        <div className="w-[170px]">
          <SearchSelect
            value={branchFilter}
            onValueChange={(val) => {
              setParams({ branch: val || 'all', dept: 'all' });
            }}
            defaultOption={{ value: 'all', label: 'All Branches' }}
            loadOptions={loadBranchOptions}
            initialOption={
              branchFilter !== 'all'
                ? {
                    value: branchFilter,
                    label:
                      rows.find((row) => row.branchId === branchFilter)?.branchName ||
                      'Selected branch',
                  }
                : null
            }
            placeholder="Branch..."
            triggerClassName="w-44 text-xs"
          />
        </div>

        <div className="w-[170px]">
          <SearchSelect
            value={deptFilter}
            onValueChange={(val) => setParam('dept', val || 'all')}
            defaultOption={{ value: 'all', label: 'All Departments' }}
            loadOptions={(query, signal) =>
              loadDepartmentOptions(query, signal, branchFilter === 'all' ? null : branchFilter)
            }
            initialOption={
              deptFilter !== 'all'
                ? {
                    value: deptFilter,
                    label:
                      rows.find((row) => row.departmentId === deptFilter)?.departmentName ||
                      'Selected department',
                  }
                : null
            }
            placeholder="Department..."
            triggerClassName="w-44 text-xs"
          />
        </div>

        <div className="flex items-center gap-2">
          <label className="text-xs font-medium text-muted-foreground">Status:</label>
          <FilterSelect
            value={statusFilter}
            onValueChange={(value) => setParam('status', value)}
            placeholder="All statuses"
            width="w-40"
            options={[{ value: 'all', label: 'All statuses' }, ...statusOptions]}
          />
        </div>

        <FilterDateRange
          dateFrom={dateFrom}
          dateTo={dateTo}
          onChange={(from, to) => setParams({ dateFrom: from, dateTo: to })}
        />
      </FilterBar>

      {/* High Density Table */}
      <div className="overflow-hidden rounded-2xl border border-border bg-card shadow-xs">
        <div className="overflow-x-auto">
          <Table>
            <TableHeader className="border-b border-border bg-secondary/50">
              <TableRow className="border-border hover:bg-transparent">
                <TableHead className="w-10 text-center">
                  <Checkbox
                    aria-label="Select eligible timesheets on this page"
                    checked={selection.allSelected}
                    indeterminate={selection.someSelected}
                    disabled={!selection.hasEligibleRows}
                    onCheckedChange={(checked) => selection.selectPage(checked === true)}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="employeeCode"
                    label="Employee Code"
                    sortField={getSortDirection('employeeCode') ? 'employeeCode' : null}
                    sortDirection={getSortDirection('employeeCode')}
                    onSort={toggleSort}
                    className="h-8 px-0 text-xs"
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="employeeName"
                    label="Employee Name"
                    sortField={getSortDirection('employeeName') ? 'employeeName' : null}
                    sortDirection={getSortDirection('employeeName')}
                    onSort={toggleSort}
                    className="h-8 px-0 text-xs"
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="departmentName"
                    label="Department"
                    sortField={getSortDirection('departmentName') ? 'departmentName' : null}
                    sortDirection={getSortDirection('departmentName')}
                    onSort={toggleSort}
                    className="h-8 px-0 text-xs"
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="branchName"
                    label="Branch"
                    sortField={getSortDirection('branchName') ? 'branchName' : null}
                    sortDirection={getSortDirection('branchName')}
                    onSort={toggleSort}
                    className="h-8 px-0 text-xs"
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="date"
                    label="Date"
                    sortField={getSortDirection('date') ? 'date' : null}
                    sortDirection={getSortDirection('date')}
                    onSort={toggleSort}
                    className="h-8 px-0 text-xs"
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="hoursWorked"
                    label="Hours Worked"
                    sortField={getSortDirection('hoursWorked') ? 'hoursWorked' : null}
                    sortDirection={getSortDirection('hoursWorked')}
                    onSort={toggleSort}
                    className="h-8 px-0 text-xs"
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="hoursObserved"
                    label="Hours Observed"
                    sortField={getSortDirection('hoursObserved') ? 'hoursObserved' : null}
                    sortDirection={getSortDirection('hoursObserved')}
                    onSort={toggleSort}
                    className="h-8 px-0 text-xs"
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="status"
                    label="Status"
                    sortField={getSortDirection('status') ? 'status' : null}
                    sortDirection={getSortDirection('status')}
                    onSort={toggleSort}
                    className="h-8 px-0 text-xs"
                  />
                </TableHead>
                <TableHead className="text-right text-xs font-semibold text-muted-foreground">
                  Actions
                </TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {isLoading ? (
                <TableRow>
                  <TableCell colSpan={10} className="h-32 text-center text-muted-foreground">
                    <div className="flex items-center justify-center gap-2">
                      <Loader2 className="h-5 w-5 animate-spin text-primary" />
                      <span>Loading timesheet records...</span>
                    </div>
                  </TableCell>
                </TableRow>
              ) : rows.length === 0 ? (
                <TableRow>
                  <TableCell colSpan={10} className="h-32 text-center text-muted-foreground">
                    No timesheets found matching your query.
                  </TableCell>
                </TableRow>
              ) : (
                rows.map((row) => {
                  const isEditing = editingRowId === row.id;
                  const isUpdating = rowUpdatingId === row.id;
                  const isFlashed = rowSuccessFlashId === row.id;
                  const isSelected = row.id ? selectedIds.has(row.id) : false;

                  return (
                    <TableRow
                      key={row.id}
                      className={`border-border transition-colors ${
                        isFlashed
                          ? 'bg-success-soft/60'
                          : isSelected
                            ? 'bg-primary-soft/30'
                            : 'hover:bg-secondary/40'
                      }`}
                      onActivate={
                        row.id && !isEditing ? () => setSelectedTimesheetId(row.id!) : undefined
                      }
                    >
                      <TableCell className="py-3 text-center">
                        <Checkbox
                          checked={isSelected}
                          disabled={
                            !row.id ||
                            !row.canEdit ||
                            Boolean(row.deletedAt) ||
                            !row.concurrencyToken
                          }
                          onCheckedChange={(checked) =>
                            row.id && selection.toggleRow(row.id, checked === true)
                          }
                        />
                      </TableCell>

                      <TableCell className="font-mono text-xs text-muted-foreground">
                        <EntityLink
                          type="employee"
                          id={row.employeeId}
                          label={row.employeeCode || 'N/A'}
                        />
                      </TableCell>

                      <TableCell className="text-xs font-medium text-foreground">
                        <EntityLink
                          type="employee"
                          id={row.employeeId}
                          label={row.employeeName || 'Unknown'}
                        />
                      </TableCell>

                      <TableCell className="text-xs text-muted-foreground">
                        <EntityLink
                          type="department"
                          id={row.departmentId}
                          label={row.departmentName || 'General'}
                        />
                      </TableCell>

                      <TableCell className="text-xs text-muted-foreground">
                        <EntityLink type="branch" id={row.branchId} label={row.branchName || '-'} />
                      </TableCell>

                      <TableCell className="font-mono text-xs text-foreground">
                        {row.date || 'N/A'}
                      </TableCell>

                      <TableCell className="font-mono text-xs font-semibold text-success">
                        {row.hoursWorked ?? 0}h
                      </TableCell>

                      {/* Hours Observed (Inline Editable) */}
                      <TableCell className="text-xs">
                        {isEditing ? (
                          <NumberInput
                            min="0"
                            max="24"
                            step="0.5"
                            value={editHoursObserved}
                            disabled={editor.locked}
                            onChange={(e) =>
                              editor.setDraft((draft) => ({
                                ...draft,
                                hoursObserved: e.target.value,
                              }))
                            }
                            className="h-7 w-20 border-primary bg-card px-2 text-xs text-foreground"
                            placeholder="0"
                          />
                        ) : (
                          <span
                            onDoubleClick={row.canEdit ? () => startInlineEdit(row) : undefined}
                            className={
                              row.canEdit
                                ? 'cursor-pointer font-mono text-foreground hover:underline'
                                : 'font-mono text-foreground'
                            }
                            title="Double-click to edit hours observed"
                          >
                            {row.hoursObserved !== null && row.hoursObserved !== undefined
                              ? `${row.hoursObserved}h`
                              : '--'}
                          </span>
                        )}
                      </TableCell>

                      {/* Status (Inline Editable) */}
                      <TableCell>
                        {isEditing ? (
                          <Select
                            value={editStatus}
                            disabled={editor.locked}
                            onValueChange={(val) =>
                              val &&
                              editor.setDraft((draft) => ({
                                ...draft,
                                status:
                                  val as SeyalFeaturesAttendanceTimesheetsUpdateTimeSheetRequest['status'],
                              }))
                            }
                          >
                            <SelectTrigger className="h-7 w-28 border-primary bg-card text-xs">
                              <SelectValue>
                                {statusOptions.find((opt) => opt.value === editStatus)?.label ||
                                  editStatus}
                              </SelectValue>
                            </SelectTrigger>
                            <SelectContent>
                              {statusOptions.map((opt) => (
                                <SelectItem key={opt.value} value={opt.value} className="text-xs">
                                  {opt.label}
                                </SelectItem>
                              ))}
                            </SelectContent>
                          </Select>
                        ) : (
                          <div
                            onDoubleClick={row.canEdit ? () => startInlineEdit(row) : undefined}
                            className={row.canEdit ? 'inline-block cursor-pointer' : 'inline-block'}
                            title="Double-click to edit status"
                          >
                            {getStatusBadge(row.status)}
                          </div>
                        )}
                      </TableCell>

                      {/* Action buttons */}
                      <TableCell className="text-right">
                        {isEditing ? (
                          <div className="flex items-center justify-end gap-1">
                            <TableActionButton
                              disabled={editor.locked || !editor.dirty}
                              onClick={() => saveInlineEdit(row)}
                              label="Save changes"
                            >
                              {isUpdating ? (
                                <Loader2 className="size-3.5 animate-spin" />
                              ) : (
                                <Save className="size-3.5" />
                              )}
                            </TableActionButton>
                            <TableActionButton
                              disabled={editor.busy}
                              onClick={cancelInlineEdit}
                              label="Cancel editing"
                            >
                              <X aria-hidden="true" />
                            </TableActionButton>
                          </div>
                        ) : (
                          <div className="flex items-center justify-end gap-1">
                            {
                              <TableActionButton
                                disabled={editor.locked}
                                access={capability(row.canEdit, row.editDenialReason)}
                                onClick={() => void startInlineEdit(row)}
                                title="Edit row"
                                label="Edit row"
                              >
                                <Pencil aria-hidden="true" />
                              </TableActionButton>
                            }
                          </div>
                        )}
                      </TableCell>
                    </TableRow>
                  );
                })
              )}
            </TableBody>
          </Table>
        </div>

        <GridifyPagination
          page={page}
          pageSize={pageSize}
          totalCount={totalCount}
          onPageChange={setPage}
          onPageSizeChange={setPageSize}
          pageSizeOptions={[10, 15, 20, 50, 100]}
        />
      </div>

      <BatchOperationsBar
        selectedCount={selectedIds.size}
        entityNamePlural="records"
        onClearSelection={() => setSelectedIds(new Set())}
        customActions={
          <>
            {statusOptions.map((option) => (
              <Button
                key={option.value}
                size="sm"
                variant="outline"
                onClick={() => handleBatchStatus(option.value)}
                className="h-8 cursor-pointer rounded-lg border-border bg-secondary text-xs text-foreground hover:bg-secondary/80"
              >
                Mark {option.label}
              </Button>
            ))}
            <Button
              size="sm"
              variant="ghost"
              onClick={() => setSelectedIds(new Set())}
              className="h-8 cursor-pointer text-xs text-muted-foreground hover:text-foreground"
            >
              Cancel
            </Button>
          </>
        }
      />
      <TimesheetDetailSheet
        timesheetId={selectedTimesheetId}
        onOpenChange={(open) => !open && setSelectedTimesheetId(null)}
        onBackfill={(empId, empName, date) => {
          setSelectedTimesheetId(null);
          navigate(
            `/attendance/backfill?employee=${empId}&employeeName=${encodeURIComponent(empName)}&month=${date?.slice(0, 7) || ''}`,
          );
        }}
      />

      <TimesheetDialogs
        editor={editor}
        onCancelEdit={cancelInlineEdit}
        onReloadEdit={() => void reloadInlineEdit()}
        multiStatusOpen={isMultiStatusOpen}
        onMultiStatusOpenChange={setIsMultiStatusOpen}
        multiStatusResult={multiStatusResult}
        onAcknowledgeResults={() => {
          setIsMultiStatusOpen(false);
          queryClient.invalidateQueries({
            queryKey: getSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpointQueryKey(),
          });
        }}
        generateOpen={isGenerateOpen}
        onGenerateOpenChange={setIsGenerateOpen}
        generateSuccess={generateSuccess}
        generateDate={generateDate}
        onGenerateDateChange={setGenerateDate}
        generatePending={generateTimesheetsMutation.isPending}
        onGenerate={() => void handleGenerateTimesheets()}
      />
    </div>
  );
};
