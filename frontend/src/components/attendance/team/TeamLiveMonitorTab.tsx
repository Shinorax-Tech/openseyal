import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { ProfileAvatar } from '@/components/ui/avatar';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import React, { useMemo, useState, useEffect } from 'react';
import { Loader2 } from '@/components/ui/icons';
import { DatePicker } from '@/components/common/DatePicker';
import { FilterBar, FilterSearch, FilterSelect } from '@/components/common/filters';
import { Badge } from '@/components/ui/badge';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { useSeyalFeaturesAttendanceTeamGetTeamLivePresenceEndpoint } from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { getFieldOptions, getEnumLabel } from '@/schema';
import { SearchSelect } from '@/components/common/SearchSelect';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { GridifyQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { useDebounce } from '@/hooks/useDebounce';
import { RoutePlaybackModal } from '../telemetry/RoutePlaybackModal';
import { format, parseISO } from 'date-fns';
import { PageHeader } from '@/components/common/PageHeader';

export const TeamLiveMonitorTab: React.FC = () => {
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
    defaultOrderBy: 'employeeName asc',
    managedFilterKeys: ['date', 'status', 'presence', 'branch', 'dept'],
  });

  // URL-synchronized query parameters
  const searchQuery = getParam('search') || '';
  const selectedDate = getParam('date') || new Date().toISOString().slice(0, 10);
  const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
    LookupContext.TeamMonitorFilter,
    { date: selectedDate },
  );
  const selectedStatus = getParam('status') || 'all';
  const selectedPresence = getParam('presence') || 'all';
  const selectedBranchId = getParam('branch') || 'all';
  const selectedDeptId = getParam('dept') || 'all';

  // Debounced search input
  const [searchInput, setSearchInput] = useState(searchQuery);
  const debouncedSearch = useDebounce(searchInput, 300);

  useEffect(() => {
    setSearchInput(searchQuery);
  }, [searchQuery]);

  useEffect(() => {
    if (debouncedSearch !== searchQuery) {
      setParam('search', debouncedSearch || null);
    }
  }, [debouncedSearch, searchQuery, setParam]);

  // Schema options
  const statusOptions = useMemo(() => getFieldOptions('TimeSheets', 'status'), []);

  // Modal states
  const [selectedRouteSessionId, setSelectedRouteSessionId] = useState<string | null>(null);
  const [selectedEmployeeName, setSelectedEmployeeName] = useState<string>('');
  const [isRouteModalOpen, setIsRouteModalOpen] = useState(false);

  // Server-side Gridify filter
  const gridifyFilter = useMemo(() => {
    const builder = new GridifyQueryBuilder();
    let hasCondition = false;
    const and = () => {
      if (hasCondition) builder.and();
      hasCondition = true;
    };
    if (searchQuery.trim()) {
      and();
      builder
        .startGroup()
        .addCondition('employeeName', ConditionalOperator.Contains, searchQuery.trim(), false)
        .or()
        .addCondition('employeeCode', ConditionalOperator.Contains, searchQuery.trim(), false)
        .or()
        .addCondition('departmentName', ConditionalOperator.Contains, searchQuery.trim(), false)
        .endGroup();
    }

    if (selectedStatus && selectedStatus !== 'all') {
      and();
      builder.addCondition('status', ConditionalOperator.Equal, selectedStatus);
    }

    if (selectedPresence === 'clocked-in') {
      and();
      builder.addCondition('isClockedIn', ConditionalOperator.Equal, true);
    } else if (selectedPresence === 'clocked-out') {
      and();
      builder.addCondition('isClockedIn', ConditionalOperator.Equal, false);
    }

    if (selectedBranchId && selectedBranchId !== 'all') {
      and();
      builder.addCondition('branchId', ConditionalOperator.Equal, selectedBranchId);
    }

    if (selectedDeptId && selectedDeptId !== 'all') {
      and();
      builder.addCondition('departmentId', ConditionalOperator.Equal, selectedDeptId);
    }

    return hasCondition ? builder.build().filter : undefined;
  }, [searchQuery, selectedStatus, selectedPresence, selectedBranchId, selectedDeptId]);

  // Dedicated live presence endpoint (paginated and filtered)
  const { data: presenceData, isLoading } =
    useSeyalFeaturesAttendanceTeamGetTeamLivePresenceEndpoint({
      page,
      pageSize,
      date: selectedDate,
      filter: gridifyFilter,
      orderBy: orderBy || 'employeeName asc',
    });

  const rows = presenceData?.data || [];
  const totalCount = presenceData?.count || 0;

  const handleOpenRoute = (sessionId: string, name: string) => {
    setSelectedRouteSessionId(sessionId);
    setSelectedEmployeeName(name);
    setIsRouteModalOpen(true);
  };

  const getStatusBadge = (status?: string, isClockedIn?: boolean) => {
    const label = status ? getEnumLabel('TimeSheets', 'status', status) || status : 'Pending';
    return (
      <div className="flex items-center gap-1.5">
        {isClockedIn && (
          <Badge className="flex items-center gap-1 border border-success/30 bg-success-soft px-1.5 py-0 text-[11px] text-success">
            <span className="h-1.5 w-1.5 animate-pulse rounded-full bg-success" />
            Live
          </Badge>
        )}
        {status === 'Present' && (
          <Badge className="border border-success/30 bg-success-soft text-success">{label}</Badge>
        )}
        {status === 'Late' && (
          <Badge className="border border-warning/30 bg-warning-soft text-warning">{label}</Badge>
        )}
        {status === 'WorkFromHome' && (
          <Badge className="border border-info/30 bg-info-soft text-info">{label}</Badge>
        )}
        {status === 'Absent' && (
          <Badge className="border border-destructive/30 bg-destructive-soft text-destructive">
            {label}
          </Badge>
        )}
        {status === 'Holiday' && (
          <Badge className="border border-primary/30 bg-primary-soft text-primary">{label}</Badge>
        )}
        {status === 'RestDay' && (
          <Badge className="border border-border bg-secondary text-muted-foreground">{label}</Badge>
        )}
        {!status && (
          <Badge variant="outline" className="border-border text-muted-foreground">
            {label}
          </Badge>
        )}
      </div>
    );
  };

  return (
    <div className="flex animate-in flex-col gap-6 duration-200 fade-in">
      <PageHeader title="Team Live Presence" />

      {/* Filter Controls Bar */}
      <FilterBar>
        <FilterSearch
          placeholder="Search by name, employee code, department..."
          value={searchInput}
          onValueChange={setSearchInput}
        />

        <div className="w-45">
          <SearchSelect
            value={selectedBranchId}
            onValueChange={(val) => {
              setParams({ branch: val || 'all', dept: 'all' });
            }}
            defaultOption={{ value: 'all', label: 'All Branches' }}
            loadOptions={loadBranchOptions}
            initialOption={
              selectedBranchId !== 'all'
                ? {
                    value: selectedBranchId,
                    label:
                      rows.find((row) => row.branchId === selectedBranchId)?.branchName ||
                      'Selected branch',
                  }
                : null
            }
            placeholder="Branch..."
            triggerClassName="w-44 text-xs"
          />
        </div>

        <div className="w-[180px]">
          <SearchSelect
            value={selectedDeptId}
            onValueChange={(val) => setParam('dept', val || 'all')}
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
                      rows.find((row) => row.departmentId === selectedDeptId)?.departmentName ||
                      'Selected department',
                  }
                : null
            }
            placeholder="Department..."
            triggerClassName="w-44 text-xs"
          />
        </div>
        <FilterSelect
          value={selectedPresence}
          onValueChange={(value) => setParam('presence', value)}
          placeholder="All presence"
          width="w-36"
          options={[
            { value: 'all', label: 'All presence' },
            { value: 'clocked-in', label: 'Clocked in' },
            { value: 'clocked-out', label: 'Clocked out' },
          ]}
        />
        <FilterSelect
          value={selectedStatus}
          onValueChange={(value) => setParam('status', value)}
          placeholder="All statuses"
          width="w-36"
          options={[{ value: 'all', label: 'All statuses' }, ...statusOptions]}
        />
        <DatePicker
          value={selectedDate}
          onChange={(value) => setParam('date', value)}
          className="w-36"
        />
      </FilterBar>

      {/* Main Live Presence Panel */}
      <div className="overflow-hidden rounded-xl border border-border bg-card shadow-xs">
        {/* Data Table */}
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
                    field="shiftName"
                    label="Shift"
                    sortField={getSortDirection('shiftName') ? 'shiftName' : null}
                    sortDirection={getSortDirection('shiftName')}
                    onSort={toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="text-xs font-semibold text-muted-foreground">
                  <SortableTableHead
                    field="firstCheckInToday"
                    label="Check In"
                    sortField={getSortDirection('firstCheckInToday') ? 'firstCheckInToday' : null}
                    sortDirection={getSortDirection('firstCheckInToday')}
                    onSort={toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="text-xs font-semibold text-muted-foreground">
                  <SortableTableHead
                    field="lastCheckOutToday"
                    label="Check Out"
                    sortField={getSortDirection('lastCheckOutToday') ? 'lastCheckOutToday' : null}
                    sortDirection={getSortDirection('lastCheckOutToday')}
                    onSort={toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="text-xs font-semibold text-muted-foreground">
                  <SortableTableHead
                    field="totalHoursWorkedToday"
                    label="Worked"
                    sortField={
                      getSortDirection('totalHoursWorkedToday') ? 'totalHoursWorkedToday' : null
                    }
                    sortDirection={getSortDirection('totalHoursWorkedToday')}
                    onSort={toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="text-xs font-semibold text-muted-foreground">
                  <SortableTableHead
                    field="status"
                    label="Status"
                    sortField={getSortDirection('status') ? 'status' : null}
                    sortDirection={getSortDirection('status')}
                    onSort={toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="text-xs font-semibold text-muted-foreground">
                  <SortableTableHead
                    field="trackingMode"
                    label="Tracking Mode"
                    sortField={getSortDirection('trackingMode') ? 'trackingMode' : null}
                    sortDirection={getSortDirection('trackingMode')}
                    onSort={toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {isLoading ? (
                <TableRow>
                  <TableCell colSpan={8} className="h-32 text-center text-muted-foreground">
                    <div className="flex items-center justify-center gap-2">
                      <Loader2 className="h-5 w-5 animate-spin text-primary" />
                      <span>Loading team attendance records...</span>
                    </div>
                  </TableCell>
                </TableRow>
              ) : rows.length === 0 ? (
                <TableRow>
                  <TableCell colSpan={8} className="h-32 text-center text-muted-foreground">
                    No live presence records found for the selected filters.
                  </TableCell>
                </TableRow>
              ) : (
                rows.map((row) => {
                  const inTime = row.firstCheckInToday
                    ? format(parseISO(row.firstCheckInToday), 'hh:mm a')
                    : '--';
                  const outTime = row.lastCheckOutToday
                    ? format(parseISO(row.lastCheckOutToday), 'hh:mm a')
                    : row.isClockedIn
                      ? 'Active'
                      : '--';

                  const canPlayRoute = Boolean(row.hasGpsRoute && row.activeSessionId);

                  return (
                    <TableRow
                      key={row.employeeId}
                      className="border-border transition-colors hover:bg-secondary/40"
                      onActivate={
                        canPlayRoute
                          ? () =>
                              handleOpenRoute(row.activeSessionId!, row.employeeName || 'Employee')
                          : undefined
                      }
                    >
                      <TableCell className="py-3">
                        <div className="flex items-center gap-3">
                          <ProfileAvatar
                            fallback="user"
                            src={row.profileImageUrl}
                            className="size-8"
                          />
                          <div>
                            <p className="text-xs font-medium text-foreground">
                              <EntityLink
                                type="employee"
                                id={row.employeeId}
                                label={row.employeeName || 'Unknown'}
                              />
                            </p>
                            <p className="font-mono text-[11px] text-muted-foreground">
                              <EntityLink
                                type="employee"
                                id={row.employeeId}
                                label={row.employeeCode || 'EMP-??'}
                              />
                            </p>
                          </div>
                        </div>
                      </TableCell>

                      <TableCell className="text-xs text-muted-foreground">
                        <div>
                          <p className="text-foreground">
                            <EntityLink
                              type="department"
                              id={row.departmentId}
                              label={row.departmentName || 'General'}
                            />
                          </p>
                          {row.branchName && (
                            <p className="text-[10px] text-muted-foreground">
                              <EntityLink type="branch" id={row.branchId} label={row.branchName} />
                            </p>
                          )}
                        </div>
                      </TableCell>

                      <TableCell className="text-xs font-medium text-foreground">
                        {row.shiftName || 'General Shift'}
                      </TableCell>

                      <TableCell className="font-mono text-xs text-foreground">{inTime}</TableCell>

                      <TableCell className="font-mono text-xs">
                        <span
                          className={
                            outTime === 'Active'
                              ? 'font-semibold text-primary'
                              : 'text-muted-foreground'
                          }
                        >
                          {outTime}
                        </span>
                      </TableCell>

                      <TableCell className="font-mono text-xs font-medium text-foreground">
                        {row.totalHoursWorkedToday ?? 0}h
                      </TableCell>

                      <TableCell>{getStatusBadge(row.status, row.isClockedIn)}</TableCell>

                      <TableCell>
                        {canPlayRoute ? (
                          <span className="text-xs text-muted-foreground">Route available</span>
                        ) : (
                          <span className="text-[11px] text-muted-foreground">
                            {row.trackingMode === 'Continuous'
                              ? 'Continuous (No Route)'
                              : 'In Office'}
                          </span>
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
          pageSizeOptions={[10, 15, 20, 35, 50, 100]}
        />
      </div>

      {/* GPS Route Playback Modal */}
      <RoutePlaybackModal
        sessionId={selectedRouteSessionId}
        employeeName={selectedEmployeeName}
        isOpen={isRouteModalOpen}
        onClose={() => setIsRouteModalOpen(false)}
      />
    </div>
  );
};
