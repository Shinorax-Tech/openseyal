import { invalidateApprovalQueries } from '@/lib/approvalQueries';
import type { QueryClient } from '@tanstack/react-query';
import {
  getSeyalFeaturesAttendanceSessionsGetTodayAttendanceEndpointQueryKey,
  getSeyalFeaturesAttendanceSessionsGetMySessionsEndpointQueryKey,
  getSeyalFeaturesAttendanceSessionsGetSessionsEndpointQueryKey,
  getSeyalFeaturesAttendanceTeamGetTeamLivePresenceEndpointQueryKey,
  getSeyalFeaturesAttendanceTimesheetsGetMyTimesheetsEndpointQueryKey,
  getSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpointQueryKey,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import {
  getSeyalFeaturesAttendanceWfhListWfhRequestsEndpointQueryKey,
  getSeyalFeaturesAttendanceWfhGetMyWfhBalanceEndpointQueryKey,
  getSeyalFeaturesAttendanceWfhListWfhBalancesEndpointQueryKey,
} from '@/api/endpoints/attendance-wfh/attendance-wfh';

export function invalidateAttendanceQueries(client: QueryClient) {
  return Promise.all(
    [
      getSeyalFeaturesAttendanceSessionsGetTodayAttendanceEndpointQueryKey(),
      getSeyalFeaturesAttendanceSessionsGetMySessionsEndpointQueryKey(),
      getSeyalFeaturesAttendanceSessionsGetSessionsEndpointQueryKey(),
      getSeyalFeaturesAttendanceTeamGetTeamLivePresenceEndpointQueryKey(),
      getSeyalFeaturesAttendanceTimesheetsGetMyTimesheetsEndpointQueryKey(),
      getSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpointQueryKey(),
    ].map((queryKey) => client.invalidateQueries({ queryKey })),
  );
}

export function invalidateWfhQueries(client: QueryClient) {
  const [requestsPath] = getSeyalFeaturesAttendanceWfhListWfhRequestsEndpointQueryKey();
  return Promise.all([
    invalidateApprovalQueries(client),
    // Generated detail keys contain the ID in the path rather than a separate key segment.
    client.invalidateQueries({
      predicate: ({ queryKey: [path] }) =>
        typeof path === 'string' && (path === requestsPath || path.startsWith(`${requestsPath}/`)),
    }),
    ...[
      getSeyalFeaturesAttendanceWfhGetMyWfhBalanceEndpointQueryKey(),
      getSeyalFeaturesAttendanceWfhListWfhBalancesEndpointQueryKey(),
      getSeyalFeaturesAttendanceSessionsGetTodayAttendanceEndpointQueryKey(),
      getSeyalFeaturesAttendanceTeamGetTeamLivePresenceEndpointQueryKey(),
    ].map((queryKey) => client.invalidateQueries({ queryKey })),
  ]);
}
