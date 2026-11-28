import { useLayoutEffect, useReducer, useRef, type SetStateAction } from 'react';
import { isAxiosError } from 'axios';
import { getErrorMessage } from '@/lib/errorUtils';

export interface RecordSnapshot<T> {
  draft: T;
  token?: string | null;
}

type EditablePhase = 'pristine' | 'dirty';
type RestingPhase = EditablePhase | 'stale_conflict';
type RecordData<T> = RecordSnapshot<T> & { baseline: T; error?: unknown };
export type OptimisticRecordState<T> = RecordData<T> &
  (
    | { status: RestingPhase }
    | { status: 'saving'; previous: EditablePhase }
    | { status: 'reloading'; previous: RestingPhase }
  );

type RecordEvent<T> =
  | { type: 'initialize'; snapshot: RecordSnapshot<T> }
  | { type: 'edit'; draft: T }
  | { type: 'save' }
  | { type: 'reload' }
  | { type: 'success'; snapshot: RecordSnapshot<T> }
  | { type: 'failure'; error: unknown };

const sameDraft = <T>(left: T, right: T) => JSON.stringify(left) === JSON.stringify(right);

export function optimisticRecordReducer<T>(
  state: OptimisticRecordState<T>,
  event: RecordEvent<T>,
): OptimisticRecordState<T> {
  switch (event.type) {
    case 'initialize':
      return { ...event.snapshot, baseline: event.snapshot.draft, status: 'pristine' };
    case 'edit':
      if (state.status !== 'pristine' && state.status !== 'dirty') return state;
      return {
        ...state,
        draft: event.draft,
        status: sameDraft(event.draft, state.baseline) ? 'pristine' : 'dirty',
        error: undefined,
      };
    case 'save':
      if (state.status !== 'dirty') return state;
      return { ...state, status: 'saving', previous: state.status, error: undefined };
    case 'reload':
      if (state.status === 'saving' || state.status === 'reloading') return state;
      return { ...state, status: 'reloading', previous: state.status, error: undefined };
    case 'success':
      if (state.status !== 'saving' && state.status !== 'reloading') return state;
      return { ...event.snapshot, baseline: event.snapshot.draft, status: 'pristine' };
    case 'failure':
      if (state.status !== 'saving' && state.status !== 'reloading') return state;
      return {
        draft: state.draft,
        baseline: state.baseline,
        token: state.token,
        status:
          state.status === 'saving' &&
          isAxiosError(event.error) &&
          event.error.response?.status === 412
            ? 'stale_conflict'
            : state.previous,
        error: event.error,
      };
  }
}

type OperationResult = { ok: true } | { ok: false; error?: unknown };

/** Local form state only; query caches remain the source of server records. */
export function useOptimisticRecord<T>(identity: string, initial: RecordSnapshot<T>) {
  const [state, dispatch] = useReducer(optimisticRecordReducer<T>, {
    ...initial,
    baseline: initial.draft,
    status: 'pristine',
  });
  const current = useRef(state);
  const latestInitial = useRef(initial);
  latestInitial.current = initial;
  const lifecycle = useRef({ mounted: false, generation: 0 });

  function send(event: RecordEvent<T>) {
    current.current = optimisticRecordReducer(current.current, event);
    dispatch(event);
  }

  useLayoutEffect(() => {
    const lifetime = lifecycle.current;
    lifetime.mounted = true;
    send({ type: 'initialize', snapshot: latestInitial.current });
    return () => {
      lifetime.mounted = false;
      lifetime.generation++;
    };
  }, [identity]);

  function initialize(snapshot: RecordSnapshot<T>) {
    if (current.current.status === 'saving' || current.current.status === 'reloading') return false;
    lifecycle.current.generation++;
    send({ type: 'initialize', snapshot });
    return true;
  }

  function setDraft(update: SetStateAction<T>) {
    const draft = current.current.draft;
    send({
      type: 'edit',
      draft: typeof update === 'function' ? (update as (previous: T) => T)(draft) : update,
    });
  }

  async function operate(
    type: 'save' | 'reload',
    operation: (snapshot: RecordSnapshot<T>) => Promise<RecordSnapshot<T>>,
  ): Promise<OperationResult> {
    if (!lifecycle.current.mounted) return { ok: false };
    const before = current.current;
    send({ type });
    if (current.current === before) return { ok: false };
    const generation = lifecycle.current.generation;
    const active = () => lifecycle.current.mounted && generation === lifecycle.current.generation;
    try {
      const snapshot = await operation({ draft: before.draft, token: before.token });
      if (!active()) return { ok: false };
      send({ type: 'success', snapshot });
      return { ok: true };
    } catch (error) {
      if (!active()) return { ok: false };
      send({ type: 'failure', error });
      return { ok: false, error };
    }
  }

  const busy = state.status === 'saving' || state.status === 'reloading';
  const stale =
    state.status === 'stale_conflict' ||
    (state.status === 'reloading' && state.previous === 'stale_conflict');
  return {
    state,
    draft: state.draft,
    token: state.token,
    dirty: !sameDraft(state.draft, state.baseline),
    busy,
    stale,
    locked: busy || stale,
    error: state.error ? getErrorMessage(state.error) : '',
    setDraft,
    initialize,
    save: (operation: (snapshot: RecordSnapshot<T>) => Promise<RecordSnapshot<T>>) =>
      operate('save', operation),
    reload: (operation: (snapshot: RecordSnapshot<T>) => Promise<RecordSnapshot<T>>) =>
      operate('reload', operation),
  };
}
