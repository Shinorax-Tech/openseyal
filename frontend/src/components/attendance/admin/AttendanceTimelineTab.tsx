import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { useCallback, type ReactNode } from 'react';
import { useNavigate } from 'react-router-dom';
import { differenceInCalendarDays, parseISO } from 'date-fns';
import { ChevronLeft, ChevronRight, Loader2, CalendarCheck2 } from '@/components/ui/icons';
import { useSeyalFeaturesAttendanceTimelineGetAttendanceTimelineEndpoint } from '@/api/endpoints/attendance-shifts/attendance-shifts';

import { DatePicker } from '@/components/common/DatePicker';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { SearchSelect } from '@/components/common/SearchSelect';
import { FilterBar, FilterSearch, FilterSelect } from '@/components/common/filters';
import { Button } from '@/components/ui/button';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { usePermissions } from '@/hooks/usePermissions';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';
import { getAllSupportedTimezones } from '@/lib/timezone';
import { getErrorMessage } from '@/lib/errorUtils';
import { AttendanceTimelineGrid } from './AttendanceTimelineGrid';
import {
  movePeriod,
  periodRange,
  periods,
  validDate,
  zonedDate,
  type TimelinePeriod,
} from './timelineUtils';

const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
  LookupContext.TimesheetFilter,
);

const timezones = getAllSupportedTimezones();
const pageSizes = [10, 20, 50, 100];

export function AttendanceTimelineTab({ tabs }: { tabs: ReactNode }) {
  const {
    page,
    pageSize,
    search,
    getParam,
    setParam,
    setParams,
    setPage,
    setPageSize,
    orderBy,
    sortColumn,
    sortDirection,
    toggleSort,
  } = useGridifyUrlParams({
    defaultPageSize: 20,
    defaultOrderBy: 'firstName,lastName,employeeId',
    allowedPageSizes: pageSizes,
    managedFilterKeys: ['period', 'date', 'dateTo', 'branch', 'dept', 'timezone'],
  });
  const navigate = useNavigate();
  const { check } = usePermissions();
  const [searchInput, setSearchInput] = useDebouncedUrlSearch();
  const requestedZone = getParam('timezone');
  const timezone =
    timezones.some((zone) => zone.value === requestedZone) || requestedZone === 'UTC'
      ? requestedZone!
      : Intl.DateTimeFormat().resolvedOptions().timeZone;
  const today = zonedDate(new Date(), timezone);
  const periodParam = getParam('period');
  const period: TimelinePeriod = periods.find((item) => item === periodParam) ?? 'Day';
  const anchor = validDate(getParam('date'), today);
  const customTo = validDate(getParam('dateTo'), anchor);
  const [from, to] = periodRange(period, anchor, customTo);
  const dayCount = differenceInCalendarDays(parseISO(to), parseISO(from)) + 1;
  const rangeError =
    dayCount < 1
      ? 'Choose an end date on or after the start date.'
      : dayCount > 366
        ? 'Choose a range of up to 366 days.'
        : null;
  const showSessions =
    period === 'Day' || period === 'Week' || (period === 'Custom' && dayCount <= 7);
  const branch = getParam('branch');
  const department = getParam('dept');
  const builder = createResourceQueryBuilder('AttendanceTimeline');
  let hasFilter = false;
  if (search.trim()) {
    for (const token of search.trim().split(/\s+/)) {
      if (hasFilter) builder.and();
      builder.startGroup();
      for (const [i, field] of (['firstName', 'lastName', 'employeeCode'] as const).entries()) {
        if (i) builder.or();
        builder.addResourceCondition(field, ConditionalOperator.Contains, token, false);
      }
      builder.endGroup();
      hasFilter = true;
    }
  }
  if (branch) {
    if (hasFilter) builder.and();
    builder.addResourceCondition('branchId', ConditionalOperator.Equal, branch);
    hasFilter = true;
  }
  if (department) {
    if (hasFilter) builder.and();
    builder.addResourceCondition('departmentId', ConditionalOperator.Equal, department);
  }
  const { data, isLoading, isError, error, refetch } =
    useSeyalFeaturesAttendanceTimelineGetAttendanceTimelineEndpoint(
      {
        from,
        to,
        detail: showSessions ? 'Sessions' : 'Summary',
        displayTimezone: timezone,
        page,
        pageSize,
        orderBy,
        filter: builder.build().filter || undefined,
      },
      { query: { enabled: !rangeError, refetchInterval: 60000 } },
    );
  const loadDepartments = useCallback(
    (query: string, signal?: AbortSignal) => loadDepartmentOptions(query, signal, branch),
    [branch],
  );
  const openDay = (date: string) => setParams({ period: 'Day', date, dateTo: null });
  const changePeriod = (next: string) =>
    setParams({ period: next, date: anchor, dateTo: next === 'Custom' ? to : null });
  return (
    <div className="flex flex-col gap-4">
      <PageHeader
        title="Timesheets"
        actions={
          <PageHeaderButton
            variant="outline"
            access={check('attendance.manage')}
            onClick={() => navigate('/attendance/backfill')}
          >
            <CalendarCheck2 />
            Backfill Attendance
          </PageHeaderButton>
        }
      />
      {tabs}
      <FilterBar>
        <FilterSearch
          value={searchInput}
          onValueChange={setSearchInput}
          placeholder="Search name or employee code"
        />
        <SearchSelect
          value={branch}
          onValueChange={(value) => setParams({ branch: value, dept: null })}
          loadOptions={loadBranchOptions}
          placeholder="All branches"
          aria-label="Branch"
          className="w-44"
        />
        <SearchSelect
          key={branch || 'all'}
          value={department}
          onValueChange={(value) => setParam('dept', value)}
          loadOptions={loadDepartments}
          placeholder="All departments"
          aria-label="Department"
          className="w-44"
        />
        <SearchSelect
          value={timezone}
          initialOption={{ value: timezone, label: timezone }}
          options={timezones}
          onValueChange={(value) => value && setParam('timezone', value)}
          clearable={false}
          aria-label="Display timezone"
          className="w-56"
        />

        <FilterSelect
          aria-label="Time period"
          value={period}
          onValueChange={changePeriod}
          options={periods.map((value) => ({ value, label: value }))}
          clearable={false}
        />
        <Button
          variant="outline"
          size="icon"
          aria-label="Previous period"
          disabled={period === 'Custom'}
          onClick={() => setParam('date', movePeriod(period, anchor, -1))}
        >
          <ChevronLeft className="size-4" />
        </Button>
        <Button
          variant="outline"
          size="sm"
          onClick={() => setParams({ date: today, dateTo: period === 'Custom' ? today : null })}
        >
          Today
        </Button>
        <Button
          variant="outline"
          size="icon"
          aria-label="Next period"
          disabled={period === 'Custom'}
          onClick={() => setParam('date', movePeriod(period, anchor, 1))}
        >
          <ChevronRight className="size-4" />
        </Button>
        <DatePicker
          value={anchor}
          onChange={(date) => date && setParam('date', date)}
          clearable={false}
        />
        {period === 'Custom' && (
          <>
            <span className="text-xs text-muted-foreground">to</span>
            <DatePicker
              value={customTo}
              onChange={(date) => date && setParam('dateTo', date)}
              clearable={false}
              minDate={anchor}
            />
          </>
        )}
      </FilterBar>
      <div className="flex flex-wrap gap-x-5 gap-y-2 text-[11px] text-muted-foreground">
        {(showSessions
          ? [
              ['bg-background border border-border', 'Working hours'],
              ['bg-muted border border-border', 'Outside working hours'],
              ['bg-neutral-400', 'Completed'],
              ['bg-success/65', 'Active'],
              ['bg-destructive', 'Error'],
            ]
          : [
              ['bg-success/70', 'Completed hours'],
              ['bg-success/20', 'In progress'],
              ['bg-destructive', 'Needs attention'],
            ]
        ).map(([color, label]) => (
          <span key={label} className="flex items-center gap-1.5">
            <span className={`h-2.5 w-4 rounded-sm ${color}`} />
            {label}
          </span>
        ))}
        <span>
          {showSessions ? 'Times shown in' : 'Work dates ·'} {timezone}
        </span>
      </div>
      <AttendanceTimelineGrid
        data={data ?? { displayTimezone: timezone }}
        from={from}
        to={rangeError ? from : to}
        sessions={showSessions}
        onOpenDay={openDay}
        sortField={sortColumn}
        sortDirection={sortDirection}
        onSort={toggleSort}
        status={
          rangeError ? (
            <p role="alert" className="p-4 text-sm text-destructive">
              {rangeError}
            </p>
          ) : isLoading ? (
            <div
              role="status"
              className="flex items-center justify-center gap-2 py-16 text-sm text-muted-foreground"
            >
              <Loader2 className="size-5 animate-spin" />
              Loading timesheets…
            </div>
          ) : isError ? (
            <NetworkUnavailable
              title="Couldn't load timesheets"
              description={getErrorMessage(error)}
              onRetry={() => refetch()}
            />
          ) : !data?.data?.length ? (
            <p className="p-12 text-center text-sm text-muted-foreground">
              No employees found for this period and filters.
            </p>
          ) : undefined
        }
        pagination={
          <GridifyPagination
            page={page}
            pageSize={pageSize}
            totalCount={data?.count ?? 0}
            onPageChange={setPage}
            onPageSizeChange={setPageSize}
            pageSizeOptions={pageSizes}
          />
        }
      />
      <p className="text-[11px] text-muted-foreground">
        Completed totals exclude open sessions.{' '}
        {showSessions
          ? 'Hover over a bar for details.'
          : 'Select a day to view attendance sessions.'}
      </p>
    </div>
  );
}
