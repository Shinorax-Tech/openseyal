import type {
  SeyalFeaturesAttendanceProductivitySubmitAppUsageRequest,
  SeyalFeaturesAttendanceProductivitySubmitIdleTimeRequest,
} from '@/api/models';

const SAMPLE_GAP_LIMIT_MS = 15_000;
const IDLE_THRESHOLD_MS = 3 * 60 * 1000;
export interface ActivitySample {
  appName?: string | null;
  idleMillis?: number | null;
  sampledAtMillis: number;
}
export type ProductivityActivity =
  | { mode: 'waiting' }
  | { mode: 'active'; appName: string; since: number }
  | { mode: 'idle'; since: number }
  | { mode: 'unobserved'; since: number };
interface DailyBuffer {
  appUsage: Record<string, number>;
  idlePeriods: Array<{ start: string; end: string }>;
  remainders: Record<string, number>;
}
export type TelemetryTask =
  | {
      kind: 'appUsage';
      key: string;
      data: SeyalFeaturesAttendanceProductivitySubmitAppUsageRequest;
    }
  | {
      kind: 'idleTime';
      key: string;
      data: SeyalFeaturesAttendanceProductivitySubmitIdleTimeRequest;
    };
type DeliveryState =
  | { status: 'idle'; queue: TelemetryTask[] }
  | { status: 'sending'; queue: TelemetryTask[]; notice: 'quiet' | 'reported' }
  | { status: 'delayed'; queue: TelemetryTask[] };
export interface ProductivityState {
  activity: ProductivityActivity;
  cursor: { appName: string | null; at: number } | null;
  days: Record<string, DailyBuffer>;
  delivery: DeliveryState;
}
type Event =
  | { type: 'sample'; sample: ActivitySample }
  | { type: 'stop'; at: number }
  | { type: 'enqueue'; tasks: TelemetryTask[] }
  | { type: 'send' | 'delayed' | 'finished' }
  | { type: 'delivered'; key: string };

export function initialProductivityState(): ProductivityState {
  return {
    activity: { mode: 'waiting' },
    cursor: null,
    days: {},
    delivery: { status: 'idle', queue: [] },
  };
}
const toLocalDate = (at: number) => {
  const date = new Date(at);
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
};
const nextLocalMidnight = (at: number) => {
  const date = new Date(at);
  date.setHours(24, 0, 0, 0);
  return date.getTime();
};

export function productivityReducer(state: ProductivityState, event: Event): ProductivityState {
  switch (event.type) {
    case 'enqueue':
      if (!event.tasks.length) return state;
      return {
        ...state,
        days: Object.fromEntries(
          Object.entries(state.days).map(([date, buffer]) => [
            date,
            { ...buffer, appUsage: {}, idlePeriods: [] },
          ]),
        ),
        delivery: { ...state.delivery, queue: [...state.delivery.queue, ...event.tasks] },
      };
    case 'send':
      return state.delivery.status !== 'sending' && state.delivery.queue.length
        ? {
            ...state,
            delivery: {
              status: 'sending',
              queue: state.delivery.queue,
              notice: state.delivery.status === 'delayed' ? 'reported' : 'quiet',
            },
          }
        : state;
    case 'delayed':
      return state.delivery.status === 'sending'
        ? { ...state, delivery: { status: 'delayed', queue: state.delivery.queue } }
        : state;
    case 'delivered':
      return state.delivery.status === 'sending' && state.delivery.queue[0]?.key === event.key
        ? { ...state, delivery: { ...state.delivery, queue: state.delivery.queue.slice(1) } }
        : state;
    case 'finished':
      return state.delivery.status === 'sending' && !state.delivery.queue.length
        ? { ...state, delivery: { status: 'idle', queue: [] } }
        : state;
    case 'sample':
    case 'stop': {
      const at =
        event.type === 'sample'
          ? event.sample.sampledAtMillis
          : Math.max(event.at, state.cursor?.at ?? event.at);
      if (
        !Number.isFinite(at) ||
        (event.type === 'sample' && state.cursor && at <= state.cursor.at)
      ) {
        return event.type === 'stop'
          ? { ...state, activity: { mode: 'waiting' }, cursor: null }
          : state;
      }
      const days = { ...state.days };
      const bufferFor = (date: string) => {
        const existing = days[date];
        const buffer: DailyBuffer = {
          appUsage: { ...existing?.appUsage },
          idlePeriods: [...(existing?.idlePeriods ?? [])],
          remainders: { ...existing?.remainders },
        };
        days[date] = buffer;
        return buffer;
      };
      const addIdle = (start: number, end: number) => {
        for (let cursor = start; cursor < end;) {
          const segmentEnd = Math.min(end, nextLocalMidnight(cursor));
          bufferFor(toLocalDate(cursor)).idlePeriods.push({
            start: new Date(cursor).toISOString(),
            end: new Date(segmentEnd).toISOString(),
          });
          cursor = segmentEnd;
        }
      };
      const previous = state.cursor;
      // Preserve foreground app totals during idle; idle intervals are reported separately.
      if (previous?.appName && at - previous.at <= SAMPLE_GAP_LIMIT_MS) {
        for (let cursor = previous.at; cursor < at;) {
          const end = Math.min(at, nextLocalMidnight(cursor));
          const buffer = bufferFor(toLocalDate(cursor));
          const accumulated = (buffer.remainders[previous.appName] ?? 0) + end - cursor;
          const seconds = Math.floor(accumulated / 1000);
          buffer.remainders[previous.appName] = accumulated - seconds * 1000;
          if (seconds)
            buffer.appUsage[previous.appName] = (buffer.appUsage[previous.appName] ?? 0) + seconds;
          cursor = end;
        }
      }
      if (event.type === 'stop') {
        if (state.activity.mode === 'idle') addIdle(state.activity.since, at);
        return { ...state, days, cursor: null, activity: { mode: 'waiting' } };
      }
      const appName = event.sample.appName?.trim() || null;
      const idle = event.sample.idleMillis;
      let activity = state.activity;
      if (typeof idle === 'number' && Number.isFinite(idle) && idle >= 0) {
        if (idle >= IDLE_THRESHOLD_MS) {
          if (activity.mode !== 'idle')
            activity = { mode: 'idle', since: at - (idle - IDLE_THRESHOLD_MS) };
        } else {
          if (activity.mode === 'idle') addIdle(activity.since, at - idle);
          activity = appName
            ? {
                mode: 'active',
                appName,
                since:
                  activity.mode === 'active' && activity.appName === appName ? activity.since : at,
              }
            : { mode: 'unobserved', since: at };
        }
      } else if (activity.mode !== 'idle') {
        activity = appName
          ? {
              mode: 'active',
              appName,
              since:
                activity.mode === 'active' && activity.appName === appName ? activity.since : at,
            }
          : { mode: 'unobserved', since: at };
      }
      return { ...state, activity, days, cursor: { appName, at } };
    }
  }
}
