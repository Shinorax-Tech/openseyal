import type { LocationCoordinates } from '@/lib/location/locationProvider';

type Action = 'in' | 'out';
type Context = { action: Action; location: LocationCoordinates | null };
export type PunchState =
  | {
      status: 'idle';
      accuracy: number | null;
      feedback?: { kind: 'success' | 'error'; message: string };
    }
  | { status: 'locating'; action: Action }
  | { status: 'resolving_session'; action: 'out'; location: LocationCoordinates | null }
  | ({ status: 'submitting' | 'refreshing' } & Context)
  | {
      status: 'stale_session';
      action: Action;
      accuracy: number | null;
      message: string;
      recovery: 'refreshing' | 'ready';
    };

type Event =
  | { type: 'start'; action: Action; requiresLocation: boolean }
  | { type: 'located'; location: LocationCoordinates }
  | { type: 'session_verified' }
  | { type: 'submitted' }
  | { type: 'success'; message: string }
  | { type: 'failure'; message: string }
  | { type: 'stale'; message: string; refresh: boolean }
  | { type: 'recovered' };

export function punchBusy(state: PunchState) {
  return (
    state.status !== 'idle' && !(state.status === 'stale_session' && state.recovery === 'ready')
  );
}

function accuracy(state: PunchState) {
  return 'location' in state
    ? (state.location?.accuracy ?? null)
    : 'accuracy' in state
      ? state.accuracy
      : null;
}

export function attendancePunchReducer(state: PunchState, event: Event): PunchState {
  switch (event.type) {
    case 'start':
      if (punchBusy(state)) return state;
      return event.requiresLocation
        ? { status: 'locating', action: event.action }
        : event.action === 'out'
          ? { status: 'resolving_session', action: 'out', location: null }
          : { status: 'submitting', action: 'in', location: null };
    case 'located':
      if (state.status !== 'locating') return state;
      return state.action === 'out'
        ? { status: 'resolving_session', action: 'out', location: event.location }
        : { status: 'submitting', action: 'in', location: event.location };
    case 'session_verified':
      return state.status === 'resolving_session' ? { ...state, status: 'submitting' } : state;
    case 'submitted':
      return state.status === 'submitting' ? { ...state, status: 'refreshing' } : state;
    case 'success':
      return state.status === 'refreshing'
        ? {
            status: 'idle',
            accuracy: accuracy(state),
            feedback: { kind: 'success', message: event.message },
          }
        : state;
    case 'failure':
      return punchBusy(state)
        ? {
            status: 'idle',
            accuracy: accuracy(state),
            feedback: { kind: 'error', message: event.message },
          }
        : state;
    case 'stale':
      return state.status === 'submitting' || state.status === 'resolving_session'
        ? {
            status: 'stale_session',
            action: state.action,
            accuracy: accuracy(state),
            message: event.message,
            recovery: event.refresh ? 'refreshing' : 'ready',
          }
        : state;
    case 'recovered':
      return state.status === 'stale_session' ? { ...state, recovery: 'ready' } : state;
  }
}
