import { useCallback, useLayoutEffect, useReducer, useRef } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { acknowledge, markRead, type Announcement } from './api';
import { applyReceipt, receiptToken } from './model';
import { requestHeaders, statusOf, uncertain } from './shared';

type Task = { kind: 'read' | 'acknowledge'; request: ReturnType<typeof requestHeaders> };
type SettledStatus = 'idle' | 'read_recorded' | 'acknowledged';
export type ReceiptRunnerState =
  | { status: SettledStatus | 'dwell_timing'; error?: unknown }
  | { status: 'marking_read'; task: Task & { kind: 'read' } }
  | { status: 'acknowledging'; task: Task & { kind: 'acknowledge' } }
  | { status: 'uncertain_retry_required'; task: Task; error: unknown };
type ReceiptState = Pick<Announcement, 'isRead' | 'isAcknowledged'>;
type Event =
  | { type: 'sync' | 'success'; receipt: ReceiptState }
  | { type: 'dwell'; active: boolean }
  | { type: 'start'; task: Task }
  | { type: 'failure'; receipt: ReceiptState; error: unknown; uncertain: boolean };
const settled = (receipt: ReceiptState): SettledStatus =>
  receipt.isAcknowledged ? 'acknowledged' : receipt.isRead ? 'read_recorded' : 'idle';
function busy(state: ReceiptRunnerState) {
  return state.status === 'marking_read' || state.status === 'acknowledging';
}
export function receiptRunnerReducer(state: ReceiptRunnerState, event: Event): ReceiptRunnerState {
  switch (event.type) {
    case 'sync':
      if (busy(state) || state.status === 'uncertain_retry_required') return state;
      if (state.status === 'dwell_timing' && settled(event.receipt) === 'idle') return state;
      return {
        status: settled(event.receipt),
        ...('error' in state ? { error: state.error } : {}),
      };
    case 'dwell':
      return state.status === 'idle' || state.status === 'dwell_timing'
        ? { ...state, status: event.active ? 'dwell_timing' : 'idle' }
        : state;
    case 'start':
      if (busy(state)) return state;
      if (
        state.status === 'uncertain_retry_required' &&
        state.task.request.headers['Idempotency-Key'] !==
          event.task.request.headers['Idempotency-Key']
      )
        return state;
      if (event.task.kind === 'read') {
        if (
          state.status !== 'idle' &&
          state.status !== 'dwell_timing' &&
          state.status !== 'uncertain_retry_required'
        )
          return state;
        return { status: 'marking_read', task: { ...event.task, kind: 'read' } };
      }
      return state.status === 'read_recorded' || state.status === 'uncertain_retry_required'
        ? { status: 'acknowledging', task: { ...event.task, kind: 'acknowledge' } }
        : state;
    case 'success':
      return busy(state) ? { status: settled(event.receipt) } : state;
    case 'failure':
      if (!busy(state)) return state;
      return event.uncertain
        ? { status: 'uncertain_retry_required', task: state.task, error: event.error }
        : { status: settled(event.receipt), error: event.error };
  }
}

export function useAnnouncementReceiptRunner({
  id,
  queryKey,
  scope,
  refetch,
}: {
  id: string;
  queryKey: readonly unknown[];
  scope: readonly unknown[];
  refetch: () => Promise<{ data?: Announcement; isError: boolean }>;
}) {
  const client = useQueryClient();
  const [state, dispatch] = useReducer(receiptRunnerReducer, { status: 'idle' });
  const runtime = useRef({ state, mounted: false });
  const send = useCallback((event: Event) => {
    if (!runtime.current.mounted) return false;
    const previous = runtime.current.state;
    runtime.current.state = receiptRunnerReducer(previous, event);
    dispatch(event);
    return previous !== runtime.current.state;
  }, []);
  useLayoutEffect(() => {
    const lifetime = runtime.current;
    lifetime.mounted = true;
    return () => {
      lifetime.mounted = false;
    };
  }, []);
  const current = useCallback(
    () => client.getQueryData<Announcement>(queryKey),
    [client, queryKey],
  );
  const invalidate = useCallback(
    () => client.invalidateQueries({ queryKey: [...scope, 'employee', 'list'] }),
    [client, scope],
  );
  const execute = useCallback(
    async (task: Task) => {
      if (!runtime.current.mounted || !send({ type: 'start', task })) return;
      try {
        try {
          const receipt = await (task.kind === 'read' ? markRead : acknowledge)(id, task.request);
          client.setQueryData<Announcement>(
            queryKey,
            (previous) => previous && applyReceipt(previous, receipt),
          );
        } catch (error) {
          if (![403, 404, 409, 412].includes(statusOf(error) ?? 0)) throw error;
          const fresh = await refetch();
          if (
            fresh.isError ||
            !(task.kind === 'read' ? fresh.data?.isRead : fresh.data?.isAcknowledged)
          )
            throw error;
        }
        await invalidate().catch(() => undefined);
        if (runtime.current.mounted) send({ type: 'success', receipt: current() ?? {} });
      } catch (error) {
        if (runtime.current.mounted)
          send({ type: 'failure', receipt: current() ?? {}, error, uncertain: uncertain(error) });
      }
    },
    [id, client, queryKey, refetch, invalidate, current, send],
  );
  const record = useCallback(
    (kind: Task['kind']) => {
      const state = runtime.current.state;
      if (busy(state) || state.status === 'uncertain_retry_required') return;
      const item = current();
      if (!item) return;
      send({ type: 'sync', receipt: item });
      if (kind === 'read' ? item.isRead : item.isAcknowledged) return;
      if (kind === 'acknowledge' && !item.isRead) return;
      if (!(kind === 'read' ? item.capabilities?.canMarkRead : item.capabilities?.canAcknowledge))
        return;
      const token = receiptToken(item);
      if (!token) return;
      void execute({ kind, request: requestHeaders(token) });
    },
    [current, execute, send],
  );
  return {
    state,
    busy: busy(state),
    locked: busy(state) || state.status === 'uncertain_retry_required',
    needsRetry: state.status === 'uncertain_retry_required',
    error: 'error' in state ? state.error : undefined,
    record,
    retry: () => {
      const state = runtime.current.state;
      if (state.status === 'uncertain_retry_required') void execute(state.task);
    },
    sync: useCallback((receipt: ReceiptState) => send({ type: 'sync', receipt }), [send]),
    onDwellChange: useCallback(
      (active: boolean) => {
        send({ type: 'dwell', active });
      },
      [send],
    ),
  };
}
