import { useCallback, useEffect, useLayoutEffect, useReducer, useRef } from 'react';
import { useAuth, useClerk, useSignIn } from '@clerk/react';
import { useNavigate } from 'react-router-dom';
import { signInErrorMessage } from './signInErrors';

type FactorStrategy = 'email_code' | 'phone_code' | 'totp' | 'backup_code';
type ReadyState =
  | { status: 'credentials'; error?: string }
  | { status: 'mfa_challenge'; strategy: FactorStrategy; error?: string }
  | { status: 'reset_code'; activity: 'idle'; error?: string }
  | { status: 'new_password'; activity: 'idle'; error?: string };
export type SignInState =
  | ReadyState
  | { status: 'submitting_credentials'; operation: 'password' | 'reset' }
  | { status: 'submitting_credentials'; operation: 'sso'; activity: 'waiting' | 'running' }
  | { status: 'oauth_redirect' }
  | { status: 'submitting_mfa'; strategy: FactorStrategy }
  | { status: 'reset_code'; activity: 'verifying' }
  | { status: 'new_password'; activity: 'submitting' }
  | { status: 'complete'; activity: 'finalizing' | 'done'; previous: ReadyState };

type Event =
  | {
      type:
        | 'password'
        | 'reset'
        | 'oauth'
        | 'sso'
        | 'verify_mfa'
        | 'verify_reset'
        | 'new_password'
        | 'back';
    }
  | { type: 'challenge'; strategy: FactorStrategy }
  | { type: 'reset_sent' | 'password_required' | 'complete' | 'finalized' }
  | { type: 'failure'; error: string };

function readyState(state: SignInState): ReadyState {
  switch (state.status) {
    case 'mfa_challenge':
    case 'submitting_mfa':
      return { status: 'mfa_challenge', strategy: state.strategy };
    case 'reset_code':
      return { status: 'reset_code', activity: 'idle' };
    case 'new_password':
      return { status: 'new_password', activity: 'idle' };
    case 'complete':
      return state.previous;
    default:
      return { status: 'credentials' };
  }
}

export function signInReducer(state: SignInState, event: Event): SignInState {
  switch (event.type) {
    case 'password':
    case 'reset':
      return state.status === 'credentials'
        ? { status: 'submitting_credentials', operation: event.type }
        : state;
    case 'oauth':
      return state.status === 'credentials' ? { status: 'oauth_redirect' } : state;
    case 'sso':
      return state.status === 'submitting_credentials' &&
        state.operation === 'sso' &&
        state.activity === 'waiting'
        ? { ...state, activity: 'running' }
        : state;
    case 'verify_mfa':
      return state.status === 'mfa_challenge'
        ? { status: 'submitting_mfa', strategy: state.strategy }
        : state;
    case 'verify_reset':
      return state.status === 'reset_code' && state.activity === 'idle'
        ? { status: 'reset_code', activity: 'verifying' }
        : state;
    case 'new_password':
      return state.status === 'new_password' && state.activity === 'idle'
        ? { status: 'new_password', activity: 'submitting' }
        : state;
    case 'back':
      return !isBusy(state) ? { status: 'credentials' } : state;
    case 'failure':
      return isBusy(state) ? { ...readyState(state), error: event.error } : state;
    case 'challenge':
      return state.status === 'submitting_credentials' ||
        state.status === 'submitting_mfa' ||
        (state.status === 'new_password' && state.activity === 'submitting') ||
        (state.status === 'reset_code' && state.activity === 'verifying')
        ? { status: 'mfa_challenge', strategy: event.strategy }
        : state;
    case 'reset_sent':
      return state.status === 'submitting_credentials' && state.operation === 'reset'
        ? { status: 'reset_code', activity: 'idle' }
        : state;
    case 'password_required':
      return isBusy(state) && state.status !== 'complete' && state.status !== 'oauth_redirect'
        ? { status: 'new_password', activity: 'idle' }
        : state;
    case 'complete':
      return isBusy(state) && state.status !== 'complete' && state.status !== 'oauth_redirect'
        ? { status: 'complete', activity: 'finalizing', previous: readyState(state) }
        : state;
    case 'finalized':
      return state.status === 'complete' ? { ...state, activity: 'done' } : state;
  }
}

function isBusy(state: SignInState) {
  return (
    state.status === 'submitting_credentials' ||
    state.status === 'submitting_mfa' ||
    state.status === 'oauth_redirect' ||
    state.status === 'complete' ||
    (state.status === 'reset_code' && state.activity === 'verifying') ||
    (state.status === 'new_password' && state.activity === 'submitting')
  );
}

export function useSignInFlow(ticket: string | null, sso: boolean) {
  const { isLoaded } = useAuth();
  const clerk = useClerk();
  const { signIn } = useSignIn();
  const navigate = useNavigate();
  const [state, dispatch] = useReducer(
    signInReducer,
    sso
      ? { status: 'submitting_credentials', operation: 'sso', activity: 'waiting' }
      : { status: 'credentials' },
  );
  // Mirrors the reducer synchronously to reject a second click before React commits.
  const runtime = useRef({ state, mounted: false, generation: 0 });
  const send = useCallback((event: Event) => {
    const previous = runtime.current.state;
    runtime.current.state = signInReducer(previous, event);
    dispatch(event);
    return runtime.current.state !== previous;
  }, []);
  useLayoutEffect(() => {
    const lifetime = runtime.current;
    lifetime.mounted = true;
    return () => {
      lifetime.mounted = false;
      lifetime.generation++;
    };
  }, []);

  const run = useCallback(
    async (event: Event, operation: (active: () => boolean) => Promise<void>, fallback: string) => {
      if (!isLoaded || !runtime.current.mounted || !send(event)) return;
      const generation = runtime.current.generation;
      const active = () => runtime.current.mounted && generation === runtime.current.generation;
      try {
        await operation(active);
      } catch (error) {
        if (active())
          send({
            type: 'failure',
            error: signInErrorMessage(
              error,
              fallback,
              !ticket && signIn.status === 'needs_first_factor'
                ? signIn.supportedFirstFactors.map((factor) => factor.strategy)
                : undefined,
            ),
          });
      }
    },
    [isLoaded, ticket, signIn, send],
  );

  const resolveStatus = useCallback(
    async (active: () => boolean) => {
      if (!active()) return;
      switch (signIn.status) {
        case 'complete': {
          if (!send({ type: 'complete' })) return;
          const result = await signIn.finalize({
            navigate: ({ decorateUrl }) => {
              if (!active()) return;
              const destination = decorateUrl('/dashboard');
              if (destination.startsWith('http')) window.location.href = destination;
              else navigate(destination);
            },
          });
          if (result.error) throw result.error;
          if (active()) send({ type: 'finalized' });
          return;
        }
        case 'needs_second_factor':
        case 'needs_client_trust': {
          const strategy = signIn.supportedSecondFactors
            .map((factor) => factor.strategy)
            .find((value): value is FactorStrategy =>
              ['email_code', 'phone_code', 'totp', 'backup_code'].includes(value),
            );
          if (!strategy)
            throw new Error(
              'Your account requires a verification method this sign-in page does not support.',
            );
          if (strategy === 'email_code') {
            const result = await signIn.mfa.sendEmailCode();
            if (result.error) throw result.error;
          } else if (strategy === 'phone_code') {
            const result = await signIn.mfa.sendPhoneCode();
            if (result.error) throw result.error;
          }
          if (active()) send({ type: 'challenge', strategy });
          return;
        }
        case 'needs_new_password':
          send({ type: 'password_required' });
          return;
        default:
          throw new Error('Additional account verification is required.');
      }
    },
    [signIn, navigate, send],
  );

  useEffect(() => {
    if (!isLoaded || !sso) return;
    let disposed = false;
    // Defer work so Strict Mode's effect replay cannot start a second Clerk request.
    queueMicrotask(() => {
      if (!disposed) void run({ type: 'sso' }, resolveStatus, 'Unable to start verification.');
    });
    return () => {
      disposed = true;
    };
  }, [isLoaded, sso, run, resolveStatus]);

  return {
    state,
    isLoaded,
    busy: isBusy(state),
    error: 'error' in state ? state.error : undefined,
    back: () => send({ type: 'back' }),
    password: (emailAddress: string, password: string) =>
      run(
        { type: 'password' },
        async (active) => {
          if (ticket) {
            const result = await signIn.ticket({ ticket });
            if (result.error) throw result.error;
            if (!active()) return;
            if (signIn.status === 'needs_first_factor' || signIn.status === 'needs_identifier') {
              const result = await signIn.password({ emailAddress, password });
              if (result.error) throw result.error;
            }
          } else {
            const result = await signIn.password({ emailAddress, password });
            if (result.error) throw result.error;
          }
          await resolveStatus(active);
        },
        'Failed to sign in. Please check your credentials.',
      ),
    google: () =>
      run(
        { type: 'oauth' },
        async () => {
          if (!clerk.client) throw new Error('Sign-in is still loading. Please try again.');
          await clerk.client.signIn.authenticateWithRedirect({
            strategy: 'oauth_google',
            redirectUrl: '/sso-callback',
            redirectUrlComplete: '/dashboard',
          });
        },
        'Unable to continue with Google.',
      ),
    verifyMfa: (code: string) =>
      run(
        { type: 'verify_mfa' },
        async (active) => {
          const current = runtime.current.state;
          if (current.status !== 'submitting_mfa') return;
          const result =
            current.strategy === 'email_code'
              ? await signIn.mfa.verifyEmailCode({ code })
              : current.strategy === 'phone_code'
                ? await signIn.mfa.verifyPhoneCode({ code })
                : current.strategy === 'totp'
                  ? await signIn.mfa.verifyTOTP({ code })
                  : await signIn.mfa.verifyBackupCode({ code });
          if (result.error) throw result.error;
          if (!active()) return;
          if (signIn.status !== 'complete' && signIn.status !== 'needs_new_password')
            throw new Error('Verification is incomplete. Please try again.');
          await resolveStatus(active);
        },
        'Invalid verification code.',
      ),
    reset: (emailAddress: string) =>
      run(
        { type: 'reset' },
        async (active) => {
          const created = await signIn.create({ identifier: emailAddress });
          if (created.error) throw created.error;
          if (!active()) return;
          const sent = await signIn.resetPasswordEmailCode.sendCode();
          if (sent.error) throw sent.error;
          if (active()) send({ type: 'reset_sent' });
        },
        'Unable to send a password reset code.',
      ),
    verifyReset: (code: string) =>
      run(
        { type: 'verify_reset' },
        async (active) => {
          const result = await signIn.resetPasswordEmailCode.verifyCode({ code });
          if (result.error) throw result.error;
          await resolveStatus(active);
        },
        'Invalid verification code.',
      ),
    newPassword: (password: string) =>
      run(
        { type: 'new_password' },
        async (active) => {
          const result = await signIn.resetPasswordEmailCode.submitPassword({ password });
          if (result.error) throw result.error;
          await resolveStatus(active);
        },
        'Unable to update your password.',
      ),
  };
}
