import { useLayoutEffect, useReducer, useRef } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { isAxiosError } from 'axios';
import type { SeyalFeaturesCoreHRResignationsResignationResponse as Resignation } from '@/api/models';
import {
  getSeyalFeaturesCoreHRResignationsGetResignationsEndpointQueryKey,
  seyalFeaturesCoreHRResignationsCreateMyResignationEndpoint as create,
  seyalFeaturesCoreHRResignationsWithdrawMyResignationEndpoint as withdraw,
} from '@/api/endpoints/resignations/resignations';
import { ifMatch } from '@/lib/batchEditor';
import { invalidateApprovalQueries } from '@/lib/approvalQueries';

export type ResignationTask =
  | {
      kind: 'draft';
      day: string | null;
      reason: string;
      comments: string;
    }
  | { kind: 'withdraw'; row: Resignation; reason: string };
export type ResignationWorkflowState =
  | { status: 'closed' }
  | { status: 'editing' | 'submitting' | 'stale'; task: ResignationTask; error?: unknown };
type Event =
  | { type: 'open'; task: ResignationTask }
  | { type: 'close' | 'submit' | 'success' }
  | { type: 'day'; value: string | null }
  | { type: 'reason' | 'comments'; value: string }
  | { type: 'failure'; error: unknown };

function allowed(task: ResignationTask) {
  if (task.kind === 'draft') return true;
  const { row } = task;
  if (!row.id || row.deletedAt) return false;
  return row.status === 'Pending' || row.status === 'Approved';
}

function valid(task: ResignationTask) {
  if (!allowed(task)) return false;
  switch (task.kind) {
    case 'draft':
      return Boolean(task.day && task.reason.trim());
    case 'withdraw':
      return true;
  }
}
export function resignationWorkflowReducer(
  state: ResignationWorkflowState,
  event: Event,
): ResignationWorkflowState {
  if (event.type === 'open')
    return state.status !== 'submitting' && allowed(event.task)
      ? { status: 'editing', task: event.task }
      : state;
  if (event.type === 'close') return state.status !== 'submitting' ? { status: 'closed' } : state;
  if (event.type === 'success') return state.status === 'submitting' ? { status: 'closed' } : state;
  if (event.type === 'failure')
    return state.status === 'submitting'
      ? {
          status:
            isAxiosError(event.error) && event.error.response?.status === 412 ? 'stale' : 'editing',
          task: state.task,
          error: event.error,
        }
      : state;
  if (state.status !== 'editing') return state;
  if (event.type === 'submit')
    return valid(state.task) ? { status: 'submitting', task: state.task } : state;
  const task = state.task;
  switch (event.type) {
    case 'day':
      if (task.kind === 'draft') return { status: 'editing', task: { ...task, day: event.value } };
      return state;
    case 'reason':
      return 'reason' in task
        ? { status: 'editing', task: { ...task, reason: event.value } }
        : state;
    case 'comments':
      return task.kind === 'draft'
        ? { status: 'editing', task: { ...task, comments: event.value } }
        : state;
  }
}

async function execute(task: ResignationTask) {
  if (task.kind === 'draft')
    return create({
      requestedLastWorkingDay: task.day!,
      reason: task.reason.trim(),
      employeeComments: task.comments.trim() || undefined,
    });
  const row = task.row;
  return withdraw(
    row.id!,
    { reason: task.reason.trim() || undefined },
    {
      headers: { 'If-Match': ifMatch(row.concurrencyToken) },
    },
  );
}

export function useResignationWorkflow() {
  const client = useQueryClient();
  const [state, dispatch] = useReducer(resignationWorkflowReducer, { status: 'closed' });
  const runtime = useRef({ state, mounted: false });
  const send = (event: Event) => {
    const before = runtime.current.state;
    runtime.current.state = resignationWorkflowReducer(before, event);
    dispatch(event);
    return before !== runtime.current.state;
  };
  useLayoutEffect(() => {
    const lifetime = runtime.current;
    lifetime.mounted = true;
    return () => {
      lifetime.mounted = false;
    };
  }, []);
  const refresh = () =>
    Promise.all([
      invalidateApprovalQueries(client),
      client.invalidateQueries({
        predicate: ({ queryKey }) => {
          const root = getSeyalFeaturesCoreHRResignationsGetResignationsEndpointQueryKey()[0];
          return (
            typeof queryKey[0] === 'string' &&
            (queryKey[0] === root || queryKey[0].startsWith(`${root}/`))
          );
        },
      }),
    ]);
  async function submit() {
    if (!runtime.current.mounted || !send({ type: 'submit' })) return { ok: false } as const;
    const current = runtime.current.state;
    if (current.status !== 'submitting') return { ok: false } as const;
    try {
      await execute(current.task);
      await refresh().catch(() => undefined);
      if (!runtime.current.mounted) return { ok: false } as const;
      send({ type: 'success' });
      return { ok: true } as const;
    } catch (error) {
      if (!runtime.current.mounted) return { ok: false } as const;
      send({ type: 'failure', error });
      if (isAxiosError(error) && error.response?.status === 412) void refresh();
      return { ok: false, error } as const;
    }
  }
  return {
    state,
    task: state.status === 'closed' ? null : state.task,
    busy: state.status === 'submitting',
    locked: state.status === 'submitting' || state.status === 'stale',
    error: state.status === 'closed' ? undefined : state.error,
    canSubmit: state.status === 'editing' && valid(state.task),
    send,
    close: () => send({ type: 'close' }),
    openDraft: () =>
      send({
        type: 'open',
        task: {
          kind: 'draft',
          day: null,
          reason: '',
          comments: '',
        },
      }),
    openWithdraw: (row: Resignation) =>
      send({ type: 'open', task: { kind: 'withdraw', row, reason: '' } }),
    submit,
  };
}
