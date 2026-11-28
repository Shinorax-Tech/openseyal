import { useEffect } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { isTauri } from '@tauri-apps/api/core';
import {
  seyalFeaturesAttendanceSessionsBatchCreateLocationPingEndpoint,
  getSeyalFeaturesAttendanceSessionsGetTodayAttendanceEndpointQueryOptions,
  useSeyalFeaturesAttendanceSessionsGetTodayAttendanceEndpoint,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { toast } from '@/components/ui/toast';
import { browserLocationProvider } from '@/lib/location/locationProvider';

type RunnerState =
  | { status: 'ready' | 'locating' | 'submitting'; health: 'healthy' | 'failed' }
  | { status: 'stopped' };
type RunnerEvent = { type: 'start' | 'located' | 'success' | 'failure' | 'stop' };

function trackingReducer(state: RunnerState, event: RunnerEvent): RunnerState {
  if (event.type === 'stop') return { status: 'stopped' };
  if (state.status === 'stopped') return state;
  switch (event.type) {
    case 'start':
      return state.status === 'ready' ? { ...state, status: 'locating' } : state;
    case 'located':
      return state.status === 'locating' ? { ...state, status: 'submitting' } : state;
    case 'success':
      return state.status === 'submitting' ? { status: 'ready', health: 'healthy' } : state;
    case 'failure':
      return state.status === 'locating' || state.status === 'submitting'
        ? { status: 'ready', health: 'failed' }
        : state;
  }
}

export const useContinuousAttendanceLocationTracking = () => {
  const queryClient = useQueryClient();
  const { data: today } = useSeyalFeaturesAttendanceSessionsGetTodayAttendanceEndpoint({
    query: { refetchOnWindowFocus: true, refetchOnReconnect: true },
  });

  useEffect(() => {
    const refresh = () => {
      void queryClient
        .fetchQuery(
          getSeyalFeaturesAttendanceSessionsGetTodayAttendanceEndpointQueryOptions({
            query: { staleTime: 30_000 },
          }),
        )
        .catch(() => undefined);
    };
    window.addEventListener('focus', refresh);
    let disposed = false;
    let unlisten: (() => void) | undefined;
    if (isTauri()) {
      void import('@tauri-apps/api/window')
        .then(async ({ getCurrentWindow }) => {
          const stop = await getCurrentWindow().onFocusChanged(({ payload }) => {
            if (payload && !disposed) refresh();
          });
          if (disposed) stop();
          else unlisten = stop;
        })
        .catch(() => {
          // Browser focus and reconnect refreshes remain available.
        });
    }
    return () => {
      disposed = true;
      window.removeEventListener('focus', refresh);
      unlisten?.();
    };
  }, [queryClient]);

  useEffect(() => {
    const intervalMinutes = today?.pingIntervalMinutes;
    if (
      !today?.isClockedIn ||
      today.isApprovedWfh ||
      today.trackingMode !== 'Continuous' ||
      !intervalMinutes ||
      intervalMinutes <= 0
    ) {
      return;
    }

    let state: RunnerState = { status: 'ready', health: 'healthy' };
    const controller = new AbortController();
    const send = (event: RunnerEvent) => {
      const previous = state;
      state = trackingReducer(state, event);
      return state !== previous;
    };
    const shouldReport = () => state.status !== 'stopped' && state.health === 'healthy';
    const sendLocationPing = async () => {
      if (!send({ type: 'start' })) return;
      try {
        const location = await browserLocationProvider.getCurrentPosition();
        if (!send({ type: 'located' })) return;
        await seyalFeaturesAttendanceSessionsBatchCreateLocationPingEndpoint(
          {
            pings: [
              {
                lat: location.latitude,
                lng: location.longitude,
                accuracyMeters: location.accuracy,
                recordedAtUtc: new Date().toISOString(),
              },
            ],
          },
          undefined,
          controller.signal,
        );
        send({ type: 'success' });
      } catch (error) {
        const report = shouldReport();
        send({ type: 'failure' });
        if (report)
          toast.add({
            title: 'Location update failed',
            description:
              error instanceof Error
                ? error.message
                : 'Check location access and network connectivity.',
            type: 'error',
          });
      }
    };

    const intervalId = window.setInterval(
      () => void sendLocationPing(),
      intervalMinutes * 60 * 1000,
    );
    queueMicrotask(() => void sendLocationPing());
    const onVisibilityChange = () => {
      if (document.visibilityState === 'visible') void sendLocationPing();
    };
    document.addEventListener('visibilitychange', onVisibilityChange);
    const onFocus = () => void sendLocationPing();
    window.addEventListener('focus', onFocus);

    return () => {
      send({ type: 'stop' });
      controller.abort();
      window.clearInterval(intervalId);
      document.removeEventListener('visibilitychange', onVisibilityChange);
      window.removeEventListener('focus', onFocus);
    };
  }, [today?.isClockedIn, today?.isApprovedWfh, today?.pingIntervalMinutes, today?.trackingMode]);
};
