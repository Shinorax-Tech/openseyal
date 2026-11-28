import { usePermissions } from '@/hooks/usePermissions';
import { useLayoutEffect, useReducer, useRef } from 'react';
import { isAxiosError } from 'axios';
import { useQueryClient } from '@tanstack/react-query';
import {
  seyalFeaturesAttendanceSessionsClockInEndpoint,
  seyalFeaturesAttendanceSessionsClockOutEndpoint,
  useSeyalFeaturesAttendanceSessionsGetTodayAttendanceEndpoint,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { invalidateAttendanceQueries } from '@/lib/attendanceQueries';
import { browserLocationProvider, type LocationCoordinates } from '@/lib/location/locationProvider';
import { ifMatch } from '@/lib/batchEditor';
import { attendancePunchReducer, punchBusy } from './attendancePunchMachine';

export interface PunchResult {
  success: boolean;
  action: 'in' | 'out';
  message: string;
}

const getErrorMessage = (error: unknown) => {
  if (isAxiosError<{ detail?: string; title?: string }>(error)) {
    if (
      error.response?.status === 400 &&
      error.response.data?.detail?.includes('already clocked in')
    )
      return 'You are already clocked in. Your attendance status has been refreshed.';
    return error.response?.data?.detail ?? error.response?.data?.title ?? error.message;
  }
  return error instanceof Error
    ? error.message
    : 'Could not update your attendance. Please try again.';
};

export const useAttendancePunch = () => {
  const queryClient = useQueryClient();
  const { profile } = usePermissions();
  const todayQuery = useSeyalFeaturesAttendanceSessionsGetTodayAttendanceEndpoint({
    query: { enabled: Boolean(profile?.employeeId) },
  });
  const [state, dispatch] = useReducer(attendancePunchReducer, { status: 'idle', accuracy: null });
  const runtime = useRef({ state, mounted: false, generation: 0 });
  const send = (event: Parameters<typeof attendancePunchReducer>[1]) => {
    const before = runtime.current.state;
    runtime.current.state = attendancePunchReducer(before, event);
    dispatch(event);
    return before !== runtime.current.state;
  };
  useLayoutEffect(() => {
    const lifetime = runtime.current;
    lifetime.mounted = true;
    return () => {
      lifetime.mounted = false;
      lifetime.generation++;
    };
  }, []);

  const punch = async (action: 'in' | 'out'): Promise<PunchResult> => {
    if (!profile?.employeeId)
      return { success: false, action, message: 'An employee profile is required.' };
    const trackingMode = todayQuery.data?.trackingMode;
    const requiresLocation = Boolean(
      trackingMode && trackingMode !== 'None' && !todayQuery.data?.isApprovedWfh,
    );
    if (!runtime.current.mounted || !send({ type: 'start', action, requiresLocation }))
      return { success: false, action, message: 'An attendance update is already in progress.' };
    const generation = runtime.current.generation;
    const active = () => runtime.current.mounted && generation === runtime.current.generation;
    const cancelled = (): PunchResult => ({
      success: false,
      action,
      message: 'Attendance update stopped.',
    });
    let location: LocationCoordinates | null = null;
    try {
      if (requiresLocation) {
        location = await browserLocationProvider.getCurrentPosition();
        if (!active()) return cancelled();
        send({ type: 'located', location });
      }
      let token: string | undefined;
      if (action === 'out') {
        const refreshed = await todayQuery.refetch();
        if (!active()) return cancelled();
        const session = refreshed.data?.sessions?.find((item) => !item.checkOut);
        if (refreshed.isError || !session?.concurrencyToken) {
          const message =
            "Couldn't verify your active attendance session. Refresh and try clocking out again.";
          send({ type: 'stale', message, refresh: false });
          return { success: false, action, message };
        }
        token = session.concurrencyToken;
        send({ type: 'session_verified' });
      }
      const data = location
        ? { lat: location.latitude, lng: location.longitude, accuracyMeters: location.accuracy }
        : {};
      const response =
        action === 'in'
          ? await seyalFeaturesAttendanceSessionsClockInEndpoint(data)
          : await seyalFeaturesAttendanceSessionsClockOutEndpoint(data, {
              headers: { 'If-Match': ifMatch(token) },
            });
      if (!active()) return cancelled();
      send({ type: 'submitted' });
      await invalidateAttendanceQueries(queryClient);
      if (!active()) return cancelled();
      const message =
        response.message ??
        (action === 'in' ? 'Successfully clocked in.' : 'Successfully clocked out.');
      send({ type: 'success', message });
      return { success: true, action, message };
    } catch (error) {
      if (!active()) return cancelled();
      const message = getErrorMessage(error);
      if (
        isAxiosError(error) &&
        (error.response?.status === 412 || message.includes('already clocked in')) &&
        send({ type: 'stale', message, refresh: true })
      ) {
        try {
          await todayQuery.refetch();
        } catch {
          /* Preserve the original conflict message if recovery cannot reach the server. */
        } finally {
          if (active()) send({ type: 'recovered' });
        }
      } else send({ type: 'failure', message });
      return { success: false, action, message };
    }
  };
  const isLocating = state.status === 'locating';
  const feedback = state.status === 'idle' ? state.feedback : undefined;
  return {
    state,
    todayData: todayQuery.data,
    todayDataUpdatedAt: todayQuery.dataUpdatedAt,
    refetchToday: todayQuery.refetch,
    isPending: punchBusy(state) && !isLocating,
    isLocating,
    locationAccuracy:
      'location' in state
        ? (state.location?.accuracy ?? null)
        : 'accuracy' in state
          ? state.accuracy
          : null,
    actionError:
      state.status === 'stale_session'
        ? state.message
        : feedback?.kind === 'error'
          ? feedback.message
          : null,
    actionSuccess: feedback?.kind === 'success' ? feedback.message : null,
    punchIn: () => punch('in'),
    punchOut: () => punch('out'),
    toggle: () => punch(todayQuery.data?.isClockedIn ? 'out' : 'in'),
  };
};
