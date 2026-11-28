import { useEffect, useRef } from 'react';
import { isTauri, invoke } from '@tauri-apps/api/core';
import { listen } from '@tauri-apps/api/event';
import { v7 as uuidv7 } from 'uuid';
import { useSeyalFeaturesAttendanceSessionsGetTodayAttendanceEndpoint } from '@/api/endpoints/attendance-shifts/attendance-shifts';
import {
  seyalFeaturesAttendanceProductivitySubmitAppUsageEndpoint,
  seyalFeaturesAttendanceProductivitySubmitIdleTimeEndpoint,
} from '@/api/endpoints/productivity-tracking/productivity-tracking';
import { toast } from '@/components/ui/toast';
import {
  initialProductivityState,
  productivityReducer,
  type ActivitySample,
  type TelemetryTask,
} from './productivityTelemetryMachine';

const SAMPLE_EVENT = 'productivity-activity-sample';
const FLUSH_INTERVAL_MS = 30_000;
// Serialize monitor commands so a previous effect's stop cannot shut down a new session.
let monitorCommands: Promise<unknown> = Promise.resolve();

export const useProductivityTelemetry = () => {
  const { data: today } = useSeyalFeaturesAttendanceSessionsGetTodayAttendanceEndpoint({
    query: {
      enabled: isTauri(),
      refetchInterval: (query) => (isTauri() && query.state.data?.isClockedIn ? 30_000 : false),
      refetchIntervalInBackground: true,
    },
  });
  // Samples do not render UI; the reducer owns accounting and delivery in one runner.
  const runtime = useRef(initialProductivityState());

  useEffect(() => {
    if (!isTauri() || !today?.isClockedIn) return;
    const monitor: { status: 'starting' | 'running' | 'stopped'; unlisten?: () => void } = {
      status: 'starting',
    };
    const active = () => monitor.status !== 'stopped';
    const send = (event: Parameters<typeof productivityReducer>[1]) => {
      const previous = runtime.current;
      runtime.current = productivityReducer(previous, event);
      return previous !== runtime.current;
    };
    const flush = async () => {
      const tasks: TelemetryTask[] = [];
      for (const [date, buffer] of Object.entries(runtime.current.days)) {
        if (Object.keys(buffer.appUsage).length)
          tasks.push({
            kind: 'appUsage',
            key: uuidv7(),
            data: { targetDate: date, appUsage: { ...buffer.appUsage } },
          });
        if (buffer.idlePeriods.length)
          tasks.push({
            kind: 'idleTime',
            key: uuidv7(),
            data: { targetDate: date, idlePeriods: [...buffer.idlePeriods] },
          });
      }
      send({ type: 'enqueue', tasks });
      if (!send({ type: 'send' })) return;
      while (runtime.current.delivery.queue.length) {
        const task = runtime.current.delivery.queue[0];
        try {
          const options = { headers: { 'Idempotency-Key': task.key } };
          if (task.kind === 'appUsage')
            await seyalFeaturesAttendanceProductivitySubmitAppUsageEndpoint(task.data, options);
          else await seyalFeaturesAttendanceProductivitySubmitIdleTimeEndpoint(task.data, options);
          send({ type: 'delivered', key: task.key });
        } catch {
          const delivery = runtime.current.delivery;
          if (delivery.status === 'sending' && delivery.notice === 'quiet')
            toast.add({ title: 'Activity update delayed', type: 'error' });
          send({ type: 'delayed' });
          return;
        }
      }
      send({ type: 'finished' });
    };
    const flushTimer = window.setInterval(() => void flush(), FLUSH_INTERVAL_MS);
    const start = monitorCommands.then(async () => {
      if (!active()) return;
      const unlisten = await listen<ActivitySample>(SAMPLE_EVENT, ({ payload }) => {
        if (active()) send({ type: 'sample', sample: payload });
      });
      if (!active()) {
        unlisten();
        return;
      }
      monitor.unlisten = unlisten;
      await invoke('start_productivity_monitor');
      if (active()) monitor.status = 'running';
    });
    monitorCommands = start.catch(() => undefined);
    void start.catch(() => {
      if (active()) toast.add({ title: 'Activity tracking unavailable', type: 'error' });
    });
    return () => {
      monitor.status = 'stopped';
      monitor.unlisten?.();
      window.clearInterval(flushTimer);
      // Close intervals before a later session can receive samples or reset the cursor.
      send({ type: 'stop', at: Date.now() });
      void flush();
      monitorCommands = monitorCommands
        .then(() => invoke('stop_productivity_monitor'))
        .catch(() => undefined);
    };
  }, [today?.isClockedIn]);
};
