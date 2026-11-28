import { TableActionButton } from '@/components/common/TableActionButton';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { ProfileAvatar } from '@/components/ui/avatar';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import React, { useMemo, useState, useEffect } from 'react';
import { isAxiosError } from 'axios';
import { Loader2, ChevronLeft, ChevronRight, Calendar, Clock } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import { DatePicker } from '@/components/common/DatePicker';
import { FilterBar, FilterSearch } from '@/components/common/filters';
import { Badge } from '@/components/ui/badge';
import { Progress } from '@/components/ui/progress';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { Sheet, SheetContent, SheetBody, SheetHeader, SheetTitle } from '@/components/ui/sheet';
import {
  useSeyalFeaturesAttendanceProductivityGetDailyProductivitiesEndpoint,
  useSeyalFeaturesAttendanceProductivityGetDailyProductivityEndpoint,
} from '@/api/endpoints/productivity-tracking/productivity-tracking';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import { SearchSelect } from '@/components/common/SearchSelect';

import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { useDebounce } from '@/hooks/useDebounce';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { format, parseISO, isValid, addDays, subDays, isToday, isFuture } from 'date-fns';
import { PageHeader } from '@/components/common/PageHeader';

const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
  LookupContext.ProductivityFilter,
);

export const ProductivityAnalyticsTab: React.FC = () => {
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
    defaultOrderBy: 'totalTrackedSeconds desc',
    allowedPageSizes: [10, 20, 50, 100],
    managedFilterKeys: ['date', 'branch', 'dept'],
  });

  // URL-synchronized query parameters
  const selectedDateStr = getParam('date') || new Date().toISOString().slice(0, 10);
  const searchEmployee = getParam('search') || '';
  const selectedBranchId = getParam('branch') || 'all';
  const selectedDeptId = getParam('dept') || 'all';

  // Debounced search input
  const [searchInput, setSearchInput] = useState(searchEmployee);
  const debouncedSearch = useDebounce(searchInput, 300);

  useEffect(() => {
    setSearchInput(searchEmployee);
  }, [searchEmployee]);

  useEffect(() => {
    if (debouncedSearch !== searchEmployee) {
      setParam('search', debouncedSearch || null);
    }
  }, [debouncedSearch, searchEmployee, setParam]);

  const selectedLogId = getParam('logId');
  const detailQuery = useSeyalFeaturesAttendanceProductivityGetDailyProductivityEndpoint(
    selectedLogId ?? '',
    { query: { enabled: Boolean(selectedLogId), retry: false } },
  );
  const selectedLog = detailQuery.data;
  const detailStatus = isAxiosError(detailQuery.error)
    ? detailQuery.error.response?.status
    : undefined;

  const selectedDate = useMemo(() => {
    if (selectedDateStr && /^\d{4}-\d{2}-\d{2}$/.test(selectedDateStr)) {
      const parsed = parseISO(selectedDateStr);
      if (isValid(parsed)) return parsed;
    }
    return new Date();
  }, [selectedDateStr]);

  const handlePrevDay = () => {
    const prev = subDays(selectedDate, 1);
    setParam('date', format(prev, 'yyyy-MM-dd'));
  };

  const handleNextDay = () => {
    const next = addDays(selectedDate, 1);
    if (!isFuture(next)) {
      setParam('date', format(next, 'yyyy-MM-dd'));
    }
  };

  const handleToday = () => {
    setParam('date', format(new Date(), 'yyyy-MM-dd'));
  };

  const isNextDisabled = isToday(selectedDate) || isFuture(addDays(selectedDate, 1));

  // Server-side Gridify filter combining date, employee search, branch, and department
  const gridifyFilter = useMemo(() => {
    const builder = createResourceQueryBuilder('DailyProductivityLogs');
    builder.addResourceCondition(
      'date',
      ConditionalOperator.Equal,
      format(selectedDate, 'yyyy-MM-dd'),
    );

    if (searchEmployee.trim()) {
      builder
        .and()
        .startGroup()
        .addResourceCondition(
          'employeeName',
          ConditionalOperator.Contains,
          searchEmployee.trim(),
          false,
        )
        .or()
        .addResourceCondition(
          'employeeCode',
          ConditionalOperator.Contains,
          searchEmployee.trim(),
          false,
        )
        .or()
        .addResourceCondition(
          'departmentName',
          ConditionalOperator.Contains,
          searchEmployee.trim(),
          false,
        )
        .endGroup();
    }

    if (selectedBranchId && selectedBranchId !== 'all') {
      builder.and().addResourceCondition('branchId', ConditionalOperator.Equal, selectedBranchId);
    }

    if (selectedDeptId && selectedDeptId !== 'all') {
      builder.and().addResourceCondition('departmentId', ConditionalOperator.Equal, selectedDeptId);
    }

    return builder.build().filter;
  }, [selectedDate, searchEmployee, selectedBranchId, selectedDeptId]);

  // Paginated and sorted query for the table
  const { data: logsData, isLoading } =
    useSeyalFeaturesAttendanceProductivityGetDailyProductivitiesEndpoint({
      page,
      pageSize,
      filter: gridifyFilter,
      orderBy: orderBy || 'totalTrackedSeconds desc',
    });

  const rawLogs = logsData?.data || [];
  const totalCount = logsData?.count || 0;
  // Theme chart tokens from index.css
  const appColors = [
    'bg-chart-1',
    'bg-chart-2',
    'bg-chart-3',
    'bg-chart-4',
    'bg-chart-5',
    'bg-primary',
  ];

  return (
    <div className="flex animate-in flex-col gap-6 duration-200 fade-in">
      <PageHeader title="Productivity Analytics" />

      <FilterBar>
        <FilterSearch
          value={searchInput}
          onValueChange={setSearchInput}
          placeholder="Search employees..."
        />
        <div className="w-[160px]">
          <SearchSelect
            value={selectedBranchId}
            onValueChange={(value) => setParams({ branch: value || 'all', dept: 'all' })}
            defaultOption={{ value: 'all', label: 'All Branches' }}
            loadOptions={loadBranchOptions}
            initialOption={
              selectedBranchId !== 'all'
                ? {
                    value: selectedBranchId,
                    label:
                      rawLogs.find((row) => row.branchId === selectedBranchId)?.branchName ||
                      'Selected branch',
                  }
                : null
            }
            placeholder="Branch..."
            className="h-8 text-xs"
          />
        </div>
        <div className="w-[160px]">
          <SearchSelect
            value={selectedDeptId}
            onValueChange={(value) => setParam('dept', value || 'all')}
            defaultOption={{ value: 'all', label: 'All Departments' }}
            loadOptions={(query, signal) =>
              loadDepartmentOptions(
                query,
                signal,
                selectedBranchId === 'all' ? null : selectedBranchId,
              )
            }
            initialOption={
              selectedDeptId !== 'all'
                ? {
                    value: selectedDeptId,
                    label:
                      rawLogs.find((row) => row.departmentId === selectedDeptId)?.departmentName ||
                      'Selected department',
                  }
                : null
            }
            placeholder="Department..."
            className="h-8 text-xs"
          />
        </div>
        <Button
          variant="ghost"
          size="icon"
          onClick={handlePrevDay}
          title="Previous day"
          aria-label="Previous day"
        >
          <ChevronLeft className="size-4" />
        </Button>
        <Button
          variant="ghost"
          size="sm"
          onClick={handleToday}
          className={
            isToday(selectedDate)
              ? 'bg-card font-semibold text-foreground shadow-xs'
              : 'text-muted-foreground hover:text-foreground'
          }
        >
          Today
        </Button>
        <Button
          variant="ghost"
          size="icon"
          onClick={handleNextDay}
          disabled={isNextDisabled}
          title="Next day"
          aria-label="Next day"
        >
          <ChevronRight className="size-4" />
        </Button>
        <DatePicker
          value={format(selectedDate, 'yyyy-MM-dd')}
          onChange={(value) => value && setParam('date', value)}
          clearable={false}
          className="w-36"
        />
      </FilterBar>

      {/* Employee Logs Table */}
      <div className="overflow-hidden rounded-2xl border border-border bg-card shadow-xs">
        <div className="overflow-x-auto">
          <Table>
            <TableHeader className="border-b border-border">
              <TableRow className="border-border hover:bg-transparent">
                <TableHead className="text-xs font-semibold text-muted-foreground">
                  <SortableTableHead
                    field="employeeName"
                    label="Employee"
                    sortField={getSortDirection('employeeName') ? 'employeeName' : null}
                    sortDirection={getSortDirection('employeeName')}
                    onSort={toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="text-xs font-semibold text-muted-foreground">
                  <SortableTableHead
                    field="departmentName"
                    label="Department"
                    sortField={getSortDirection('departmentName') ? 'departmentName' : null}
                    sortDirection={getSortDirection('departmentName')}
                    onSort={toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="text-xs font-semibold text-muted-foreground">
                  <SortableTableHead
                    field="branchName"
                    label="Branch"
                    sortField={getSortDirection('branchName') ? 'branchName' : null}
                    sortDirection={getSortDirection('branchName')}
                    onSort={toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="text-xs font-semibold text-muted-foreground">
                  <SortableTableHead
                    field="activeSeconds"
                    label="Active Hours"
                    sortField={getSortDirection('activeSeconds') ? 'activeSeconds' : null}
                    sortDirection={getSortDirection('activeSeconds')}
                    onSort={toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="text-xs font-semibold text-muted-foreground">
                  <SortableTableHead
                    field="totalTrackedSeconds"
                    label="Tracked Time"
                    sortField={
                      getSortDirection('totalTrackedSeconds') ? 'totalTrackedSeconds' : null
                    }
                    sortDirection={getSortDirection('totalTrackedSeconds')}
                    onSort={toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="text-xs font-semibold text-muted-foreground">
                  <SortableTableHead
                    field="totalIdleSeconds"
                    label="Idle Time"
                    sortField={getSortDirection('totalIdleSeconds') ? 'totalIdleSeconds' : null}
                    sortDirection={getSortDirection('totalIdleSeconds')}
                    onSort={toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="text-xs font-semibold text-muted-foreground">
                  <SortableTableHead
                    field="focusPercentage"
                    label="Active %"
                    sortField={getSortDirection('focusPercentage') ? 'focusPercentage' : null}
                    sortDirection={getSortDirection('focusPercentage')}
                    onSort={toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="text-xs font-semibold text-muted-foreground">
                  Top Applications
                </TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {isLoading ? (
                <TableRow>
                  <TableCell colSpan={8} className="h-36 text-center text-muted-foreground">
                    <div className="flex items-center justify-center gap-2">
                      <Loader2 className="h-5 w-5 animate-spin text-primary" />
                      <span>Loading activity...</span>
                    </div>
                  </TableCell>
                </TableRow>
              ) : rawLogs.length === 0 ? (
                <TableRow>
                  <TableCell colSpan={8} className="h-40 text-center">
                    <div className="flex flex-col items-center justify-center gap-2 text-muted-foreground">
                      <Calendar className="mb-1 h-8 w-8 text-muted-foreground/50" />
                      <p className="text-sm font-medium text-foreground">
                        No activity for {format(selectedDate, 'MMMM d, yyyy')}
                      </p>
                      <div className="mt-2 flex items-center gap-1">
                        <TableActionButton onClick={handleToday} label="Jump to Today">
                          <Calendar aria-hidden="true" />
                        </TableActionButton>
                        <TableActionButton onClick={handlePrevDay} label="Previous Day">
                          <ChevronLeft aria-hidden="true" />
                        </TableActionButton>
                      </div>
                    </div>
                  </TableCell>
                </TableRow>
              ) : (
                rawLogs.map((log) => {
                  const trackedH = Math.round(((log.totalTrackedSeconds ?? 0) / 3600) * 10) / 10;
                  const idleH = Math.round(((log.totalIdleSeconds ?? 0) / 3600) * 10) / 10;
                  const activeH =
                    Math.round(
                      ((log.activeSeconds ??
                        Math.max((log.totalTrackedSeconds ?? 0) - (log.totalIdleSeconds ?? 0), 0)) /
                        3600) *
                        10,
                    ) / 10;
                  const ratio =
                    log.focusPercentage !== undefined && log.focusPercentage !== null
                      ? Math.round(log.focusPercentage)
                      : log.totalTrackedSeconds && log.totalTrackedSeconds > 0
                        ? Math.round(
                            ((log.totalTrackedSeconds - (log.totalIdleSeconds ?? 0)) /
                              log.totalTrackedSeconds) *
                              100,
                          )
                        : 100;

                  const appList = log.appUsage ? Object.keys(log.appUsage).slice(0, 3) : [];

                  return (
                    <TableRow
                      key={log.id}
                      className="cursor-pointer border-border hover:bg-secondary/30"

                      onActivate={log.id ? () => setParam('logId', log.id!, false) : undefined}
                    >
                      <TableCell className="py-3">
                        <div className="flex items-center gap-2.5">
                          <ProfileAvatar fallback="user" className="size-7" />
                          <div>
                            <p className="text-xs font-medium text-foreground">
                              <EntityLink
                                type="employee"
                                id={log.employeeId}
                                label={log.employeeName}
                              />
                            </p>
                            <p className="font-mono text-[11px] text-muted-foreground">
                              <EntityLink
                                type="employee"
                                id={log.employeeId}
                                label={log.employeeCode}
                              />
                            </p>
                          </div>
                        </div>
                      </TableCell>

                      <TableCell className="text-xs text-muted-foreground">
                        <EntityLink
                          type="department"
                          id={log.departmentId}
                          label={log.departmentName || 'General'}
                        />
                      </TableCell>

                      <TableCell className="text-xs text-muted-foreground">
                        <EntityLink type="branch" id={log.branchId} label={log.branchName || '-'} />
                      </TableCell>

                      <TableCell className="font-mono text-xs font-semibold text-foreground">
                        {activeH} hrs
                      </TableCell>

                      <TableCell className="font-mono text-xs text-muted-foreground">
                        {trackedH} hrs
                      </TableCell>

                      <TableCell className="font-mono text-xs text-warning">{idleH} hrs</TableCell>

                      <TableCell>
                        <div className="flex items-center gap-2">
                          <Progress
                            value={ratio}
                            className={`h-2 w-16 bg-secondary ${
                              ratio < 60 ? '[&>div]:bg-warning' : '[&>div]:bg-success'
                            }`}
                          />
                          <span
                            className={`font-mono text-xs font-medium ${
                              ratio < 60 ? 'text-warning' : 'text-foreground'
                            }`}
                          >
                            {ratio}%
                          </span>
                        </div>
                      </TableCell>

                      <TableCell className="text-xs text-foreground">
                        <div className="flex flex-wrap items-center gap-1.5">
                          {appList.map((app) => (
                            <Badge
                              key={app}
                              variant="outline"
                              className="border-border bg-secondary py-0 text-[10px] text-foreground"
                            >
                              {app}
                            </Badge>
                          ))}
                        </div>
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
          pageSizeOptions={[10, 20, 50, 100]}
        />
      </div>

      {/* Individual Employee Activity Detail Sheet / Drawer */}
      <Sheet
        open={Boolean(selectedLogId)}
        onOpenChange={(open) => !open && setParam('logId', null, false)}
      >
        <SheetContent side="right" className="bg-card text-foreground">
          <SheetHeader>
            <SheetTitle>Daily productivity</SheetTitle>
          </SheetHeader>
          <SheetBody>
            {detailQuery.isLoading ? (
              <div
                role="status"
                className="flex items-center justify-center gap-2 p-8 text-sm text-muted-foreground"
              >
                <Loader2 className="h-5 w-5 animate-spin text-primary" />
                Loading productivity…
              </div>
            ) : detailQuery.isError ? (
              detailStatus === 404 || detailStatus === 403 ? (
                <p role="alert" className="py-8 text-center text-sm text-muted-foreground">
                  {detailStatus === 404
                    ? 'This productivity record is no longer available.'
                    : 'You do not have access to this productivity record.'}
                </p>
              ) : (
                <NetworkUnavailable
                  title="Couldn't load productivity"
                  onRetry={() => void detailQuery.refetch()}
                />
              )
            ) : selectedLog ? (
              <div className="flex flex-col gap-6">
                <div className="space-y-1 text-left">
                  <div className="flex items-center gap-3">
                    <ProfileAvatar fallback="user" className="size-10" />
                    <div>
                      <h3 className="font-serif text-base font-semibold text-foreground">
                        {selectedLog.employeeName}
                      </h3>
                      <div className="font-mono text-xs text-muted-foreground">
                        {selectedLog.employeeCode} &bull; {selectedLog.departmentName || 'General'}
                        {selectedLog.date && (
                          <span className="block">
                            {format(parseISO(selectedLog.date), 'MMMM d, yyyy')}
                          </span>
                        )}
                      </div>
                    </div>
                  </div>
                </div>

                {/* Day Metrics Overview */}
                <div className="grid grid-cols-2 gap-3">
                  <div className="border-b border-border pb-2">
                    <p className="text-[11px] text-muted-foreground">Tracked time</p>
                    <p className="font-mono text-lg font-bold text-foreground">
                      {Math.round(((selectedLog.totalTrackedSeconds ?? 0) / 3600) * 10) / 10} hrs
                    </p>
                  </div>
                  <div className="border-b border-border pb-2">
                    <p className="text-[11px] text-muted-foreground">Active share</p>
                    <p className="font-mono text-lg font-bold text-primary">
                      {selectedLog.focusPercentage ??
                        (selectedLog.totalTrackedSeconds && selectedLog.totalTrackedSeconds > 0
                          ? Math.round(
                              ((selectedLog.totalTrackedSeconds -
                                (selectedLog.totalIdleSeconds ?? 0)) /
                                selectedLog.totalTrackedSeconds) *
                                100,
                            )
                          : 100)}
                      %
                    </p>
                  </div>
                  <div className="border-b border-border pb-2">
                    <p className="text-[11px] text-muted-foreground">Active time</p>
                    <p className="font-mono text-lg font-bold text-success">
                      {Math.round(
                        ((selectedLog.activeSeconds ??
                          Math.max(
                            (selectedLog.totalTrackedSeconds ?? 0) -
                              (selectedLog.totalIdleSeconds ?? 0),
                            0,
                          )) /
                          3600) *
                          10,
                      ) / 10}{' '}
                      hrs
                    </p>
                  </div>
                  <div className="pb-2">
                    <p className="text-[11px] text-muted-foreground">Idle time</p>
                    <p className="font-mono text-lg font-bold text-warning">
                      {Math.round(((selectedLog.totalIdleSeconds ?? 0) / 3600) * 10) / 10} hrs
                    </p>
                  </div>
                </div>

                {/* Application Breakdown */}
                <div className="space-y-3">
                  <h4 className="text-xs font-semibold tracking-wider text-foreground uppercase">
                    Applications Used
                  </h4>
                  {selectedLog.appUsage && Object.keys(selectedLog.appUsage).length > 0 ? (
                    <div className="space-y-2.5">
                      {Object.entries(selectedLog.appUsage)
                        .sort(([, a], [, b]) => Number(b) - Number(a))
                        .map(([app, seconds], idx) => {
                          const sec = Number(seconds);
                          const hrs = Math.round((sec / 3600) * 10) / 10;
                          const pct =
                            selectedLog.totalTrackedSeconds && selectedLog.totalTrackedSeconds > 0
                              ? Math.round((sec / selectedLog.totalTrackedSeconds) * 100)
                              : 0;

                          return (
                            <div
                              key={app}
                              className="space-y-1.5 border-b border-border py-2 last:border-0"
                            >
                              <div className="flex items-center justify-between text-xs">
                                <span className="max-w-50 truncate font-medium text-foreground">
                                  {app}
                                </span>
                                <span className="font-mono text-muted-foreground">
                                  {hrs}h ({pct}%)
                                </span>
                              </div>
                              <Progress
                                value={pct}
                                className={`h-1.5 bg-secondary ${appColors[
                                  idx % appColors.length
                                ].replace('bg-', '[&>div]:bg-')}`}
                              />
                            </div>
                          );
                        })}
                    </div>
                  ) : (
                    <p className="text-xs text-muted-foreground">
                      No application breakdown available.
                    </p>
                  )}
                </div>

                {/* Idle Periods Log */}
                <div className="space-y-3">
                  <h4 className="flex items-center justify-between text-xs font-semibold tracking-wider text-foreground uppercase">
                    <span>Idle periods</span>
                    <Badge variant="outline" className="border-border text-[10px]">
                      {selectedLog.idlePeriods?.length ?? 0}
                    </Badge>
                  </h4>
                  {selectedLog.idlePeriods && selectedLog.idlePeriods.length > 0 ? (
                    <div className="space-y-2">
                      {selectedLog.idlePeriods.map((period, idx) => {
                        const startTime = period.start
                          ? format(parseISO(period.start), 'hh:mm a')
                          : 'Unknown';
                        const endTime = period.end
                          ? format(parseISO(period.end), 'hh:mm a')
                          : 'Ongoing';

                        return (
                          <div
                            key={idx}
                            className="flex items-center justify-between border-b border-border py-2 text-xs last:border-0"
                          >
                            <div className="flex items-center gap-2">
                              <Clock className="h-3.5 w-3.5 shrink-0 text-warning" />
                              <span className="font-mono text-foreground">
                                {startTime} - {endTime}
                              </span>
                            </div>
                            <Badge
                              variant="outline"
                              className="border-warning/30 bg-warning-soft text-[10px] text-warning"
                            >
                              Idle
                            </Badge>
                          </div>
                        );
                      })}
                    </div>
                  ) : (
                    <p className="text-xs text-muted-foreground">No idle periods recorded.</p>
                  )}
                </div>
              </div>
            ) : (
              <p role="status" className="py-8 text-center text-sm text-muted-foreground">
                No productivity details available.
              </p>
            )}
          </SheetBody>
        </SheetContent>
      </Sheet>
    </div>
  );
};
