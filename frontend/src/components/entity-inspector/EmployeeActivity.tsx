import {
  useSeyalFeaturesAttendanceSessionsGetSessionsEndpoint,
  useSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpoint,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import {
  useSeyalFeaturesLeaveManagementBalancesGetBalancesEndpoint,
  useSeyalFeaturesLeaveManagementRequestsGetRequestsEndpoint,
} from '@/api/endpoints/leave-management/leave-management';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { Badge } from '@/components/ui/badge';
import { getEnumLabel } from '@/schema';
import { InspectorSection, QueryContent, useInspectorPage } from './InspectorShared';

export function EmployeeAttendance({ id }: { id: string }) {
  const sessionsPage = useInspectorPage('inspectSessionsPage');
  const timesheetsPage = useInspectorPage('inspectTimesheetsPage');
  const sessions = useSeyalFeaturesAttendanceSessionsGetSessionsEndpoint({
    ...createResourceQueryBuilder('AttendanceSessions')
      .addResourceCondition('employeeId', ConditionalOperator.Equal, id)
      .addResourceOrderBy('date', true)
      .setPage(sessionsPage.page)
      .setPageSize(10)
      .build(),
    includeDeleted: false,
  });
  const timesheets = useSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpoint({
    ...createResourceQueryBuilder('TimeSheets')
      .addResourceCondition('employeeId', ConditionalOperator.Equal, id)
      .addResourceOrderBy('date', true)
      .setPage(timesheetsPage.page)
      .setPageSize(10)
      .build(),
    includeDeleted: false,
  });
  return (
    <div className="space-y-4">
      <InspectorSection title="Punch sessions" className="overflow-visible">
        <QueryContent query={sessions} empty={sessions.data?.data?.length === 0}>
          <ul className="divide-y">
            {sessions.data?.data?.map((item) => (
              <li key={item.id} className="flex flex-wrap items-center justify-between gap-2 py-3">
                <div>
                  <p className="font-medium">{item.date}</p>
                  <p className="text-xs text-muted-foreground">
                    {item.checkIn ? new Date(item.checkIn).toLocaleString() : '-'} →{' '}
                    {item.checkOut ? new Date(item.checkOut).toLocaleString() : 'In progress'}
                  </p>
                </div>
                <span className="text-sm">
                  {item.totalMinutes != null ? `${item.totalMinutes} min` : '-'}
                </span>
              </li>
            ))}
          </ul>
          <GridifyPagination
            sticky
            className="bg-card"
            page={sessionsPage.page}
            pageSize={10}
            totalCount={sessions.data?.count ?? 0}
            onPageChange={sessionsPage.setPage}
            compact
          />
        </QueryContent>
      </InspectorSection>
      <InspectorSection title="Timesheets" className="overflow-visible">
        <QueryContent query={timesheets} empty={timesheets.data?.data?.length === 0}>
          <ul className="divide-y">
            {timesheets.data?.data?.map((item) => (
              <li key={item.id} className="flex flex-wrap items-center justify-between gap-2 py-3">
                <span>{item.date}</span>
                <span>{item.hoursWorked ?? 0} hours</span>
                <Badge variant="secondary">
                  {getEnumLabel('TimeSheets', 'status', item.status ?? '')}
                </Badge>
              </li>
            ))}
          </ul>
          <GridifyPagination
            sticky
            className="bg-card"
            page={timesheetsPage.page}
            pageSize={10}
            totalCount={timesheets.data?.count ?? 0}
            onPageChange={timesheetsPage.setPage}
            compact
          />
        </QueryContent>
      </InspectorSection>
    </div>
  );
}

export function EmployeeLeaves({ id }: { id: string }) {
  const balancesPage = useInspectorPage('inspectBalancesPage');
  const requestsPage = useInspectorPage('inspectRequestsPage');
  const balances = useSeyalFeaturesLeaveManagementBalancesGetBalancesEndpoint({
    ...createResourceQueryBuilder('LeaveBalances')
      .addResourceCondition('employeeId', ConditionalOperator.Equal, id)
      .setPage(balancesPage.page)
      .setPageSize(10)
      .build(),
    includeDeleted: false,
  });
  const requests = useSeyalFeaturesLeaveManagementRequestsGetRequestsEndpoint({
    ...createResourceQueryBuilder('LeaveRequests')
      .addResourceCondition('employeeId', ConditionalOperator.Equal, id)
      .addResourceOrderBy('createdAt', true)
      .setPage(requestsPage.page)
      .setPageSize(10)
      .build(),
    actionableOnly: false,
  });
  return (
    <div className="space-y-4">
      <InspectorSection title="Leave balances" className="overflow-visible">
        <QueryContent query={balances} empty={balances.data?.data?.length === 0}>
          <dl className="grid grid-cols-2 gap-3">
            {balances.data?.data?.map((item) => (
              <div key={item.id} className="rounded-lg border p-3">
                <dt className="text-xs text-muted-foreground">
                  {getEnumLabel('LeaveBalances', 'leaveType', item.leaveType ?? '')}
                </dt>
                <dd className="mt-1 text-xl font-semibold">
                  {item.availableBalance ?? 0}{' '}
                  <span className="text-xs font-normal text-muted-foreground">days available</span>
                  <span className="mt-1 block text-xs font-normal text-muted-foreground">
                    {item.accruedBalance ?? 0} accrued · {item.pendingDays ?? 0} pending
                  </span>
                </dd>
              </div>
            ))}
          </dl>
          <GridifyPagination
            sticky
            className="bg-card"
            page={balancesPage.page}
            pageSize={10}
            totalCount={balances.data?.count ?? 0}
            onPageChange={balancesPage.setPage}
            compact
          />
        </QueryContent>
      </InspectorSection>
      <InspectorSection title="Leave applications" className="overflow-visible">
        <QueryContent query={requests} empty={requests.data?.data?.length === 0}>
          <ul className="divide-y">
            {requests.data?.data?.map((item) => (
              <li key={item.id} className="space-y-1 py-3">
                <div className="flex items-center justify-between gap-2">
                  <span className="font-medium">
                    {getEnumLabel('LeaveRequests', 'type', item.type ?? '')}
                  </span>
                  <Badge variant="secondary">
                    {getEnumLabel('LeaveRequests', 'status', item.status ?? '')}
                  </Badge>
                </div>
                <p className="text-xs text-muted-foreground">
                  {item.startDate} – {item.endDate} · {item.totalDays} days
                </p>
                <p className="text-sm">{item.reason}</p>
              </li>
            ))}
          </ul>
          <GridifyPagination
            sticky
            className="bg-card"
            page={requestsPage.page}
            pageSize={10}
            totalCount={requests.data?.count ?? 0}
            onPageChange={requestsPage.setPage}
            compact
          />
        </QueryContent>
      </InspectorSection>
    </div>
  );
}
