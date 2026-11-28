import { format, parseISO } from 'date-fns';
import type { QueryClient } from '@tanstack/react-query';
import {
  getSeyalFeaturesAttendanceWfhGetMyWfhBalanceEndpointQueryKey,
  getSeyalFeaturesAttendanceWfhListWfhBalancesEndpointQueryKey,
} from '@/api/endpoints/attendance-wfh/attendance-wfh';

export const formatWfhDays = (days: number | null | undefined) =>
  days == null ? '-' : days.toLocaleString(undefined, { maximumFractionDigits: 2 });

export const formatWfhDate = (date: string | null | undefined) =>
  date ? format(parseISO(date), 'dd MMM yyyy') : '-';

export function invalidateWfhBalances(client: QueryClient) {
  const [path] = getSeyalFeaturesAttendanceWfhListWfhBalancesEndpointQueryKey();
  return Promise.all([
    client.invalidateQueries({
      predicate: ({ queryKey: [key] }) =>
        typeof key === 'string' && (key === path || key.startsWith(`${path}/`)),
    }),
    client.invalidateQueries({
      queryKey: getSeyalFeaturesAttendanceWfhGetMyWfhBalanceEndpointQueryKey(),
    }),
  ]);
}
