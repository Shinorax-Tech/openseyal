import { useCallback, useMemo, useRef, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { isAxiosError } from 'axios';
import Markdown from 'react-markdown';
import { useSeyalFeaturesIdentityProfileGetMeEndpoint } from '@/api/endpoints/identity-access/identity-access';
import { usePermissions } from '@/hooks/usePermissions';
import { getErrorMessage } from '@/lib/errorUtils';
import { Button } from '@/components/ui/button';
import { getOptions } from './api';

export function useAnnouncementContext() {
  const { data: profile } = useSeyalFeaturesIdentityProfileGetMeEndpoint();
  const { can } = usePermissions();
  const scope = useMemo(
    () => ['announcements', profile?.organizationId, profile?.employeeId] as const,
    [profile?.organizationId, profile?.employeeId],
  );
  const enabled = Boolean(profile?.organizationId && profile?.employeeId);
  const manage = can('announcements.manage');
  const options = useQuery({
    queryKey: [...scope, 'options', 'groups'],
    queryFn: async ({ signal }) => {
      const result = await getOptions(undefined, signal);
      if (
        !Number.isInteger(result.maxAudienceGroups) ||
        result.maxAudienceGroups <= 0 ||
        !Number.isInteger(result.maxTargetsPerDimension) ||
        result.maxTargetsPerDimension <= 0 ||
        typeof result.canTargetTeamOnly !== 'boolean'
      )
        throw new Error('Announcement settings are unavailable.');
      return result;
    },
    enabled: enabled && manage,
    retry: false,
  });
  return { scope, enabled, manage, options, employeeId: profile?.employeeId };
}
export function MarkdownContent({ content }: { content?: string }) {
  return (
    <div className="space-y-3 text-sm leading-7 wrap-break-word [&_a]:text-primary [&_a]:underline [&_blockquote]:border-l-2 [&_blockquote]:pl-4 [&_h1]:text-2xl [&_h2]:text-xl [&_h3]:text-lg [&_li]:ml-5 [&_ol]:list-decimal [&_pre]:overflow-auto [&_pre]:rounded-lg [&_pre]:bg-muted [&_pre]:p-3 [&_ul]:list-disc">
      <Markdown skipHtml>{content ?? ''}</Markdown>
    </div>
  );
}
export function ErrorNotice({ error }: { error: unknown }) {
  return error ? (
    <p
      role="alert"
      className="rounded-xl border border-destructive/30 bg-destructive-soft p-3 text-sm text-destructive"
    >
      {statusOf(error) === 403 && 'This action or audience is outside your current authority. '}
      {statusOf(error) === 412 && 'The saved version changed. Refresh before retrying. '}
      {statusOf(error) === 409 && 'This action is no longer applicable. '}
      {getErrorMessage(error)}
    </p>
  ) : null;
}
export function requestHeaders(token?: string) {
  return {
    headers: {
      'Idempotency-Key': crypto.randomUUID(),
      ...(token ? { 'If-Match': `"${token}"` } : {}),
    },
  };
}
export const statusOf = (error: unknown) =>
  isAxiosError(error) ? error.response?.status : undefined;
export const uncertain = (error: unknown) =>
  isAxiosError(error) &&
  error.code !== 'ERR_CANCELED' &&
  (!error.response || error.response.status >= 500);

// The retained closure owns the exact payload, token and key of an uncertain operation.
export function useOperation() {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [needsRetry, setNeedsRetry] = useState(false);
  const pending = useRef<(() => Promise<void>) | null>(null);
  const running = useRef(false);
  const run = useCallback(async (operation: () => Promise<void>) => {
    if (running.current) return;
    running.current = true;
    setBusy(true);
    setError(null);
    try {
      await operation();
      pending.current = null;
      setNeedsRetry(false);
    } catch (failure) {
      setError(failure);
      pending.current = uncertain(failure) ? operation : null;
      setNeedsRetry(Boolean(pending.current));
    } finally {
      running.current = false;
      setBusy(false);
    }
  }, []);
  return {
    busy,
    error,
    needsRetry,
    locked: busy || needsRetry,
    run,
    feedback: (
      <>
        <ErrorNotice error={error} />
        {needsRetry && (
          <div className="space-y-2 text-sm">
            <p>The result is unknown. Retry this operation before making further changes.</p>
            <Button
              type="button"
              disabled={busy}
              onClick={() => pending.current && void run(pending.current)}
            >
              Retry operation
            </Button>
          </div>
        )}
      </>
    ),
  };
}
