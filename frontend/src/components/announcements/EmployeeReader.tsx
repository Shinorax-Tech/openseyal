import { useAnnouncementReceiptRunner } from './useAnnouncementReceiptRunner';
import { useEffect, useMemo } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { ArrowLeft } from '@/components/ui/icons';
import { ProfileAvatar } from '@/components/ui/avatar';
import { getEnumLabel } from '@/schema';
import { getFeedItem } from './api';
import { displayTime, receiptToken } from './model';
import { useAnnouncementReadVisibility } from './useAnnouncementReadVisibility';
import { ErrorNotice, MarkdownContent, statusOf, useAnnouncementContext } from './shared';

export function EmployeeReader() {
  const { id = '' } = useParams();
  const { scope } = useAnnouncementContext();
  return <Reader key={JSON.stringify([...scope, id])} id={id} />;
}
function Reader({ id }: { id: string }) {
  const { scope, enabled } = useAnnouncementContext();
  const client = useQueryClient();
  const key = useMemo(() => [...scope, 'employee', 'detail', id], [scope, id]);
  const query = useQuery({
    queryKey: key,
    queryFn: ({ signal }) => getFeedItem(id, undefined, signal),
    enabled: enabled && Boolean(id),
    retry: false,
  });
  const runner = useAnnouncementReceiptRunner({ id, queryKey: key, scope, refetch: query.refetch });
  const item = query.data;
  const sync = runner.sync;
  useEffect(() => {
    if (item) sync(item);
  }, [item, sync]);
  const content = useAnnouncementReadVisibility({
    enabled:
      Boolean(
        item &&
        receiptToken(item) &&
        !query.isError &&
        !item.isRead &&
        item.capabilities?.canMarkRead,
      ) &&
      !runner.locked &&
      !runner.error,
    receiptKey: `${id}:${item && receiptToken(item)}`,
    onRead: () => runner.record('read'),
    onDwellChange: runner.onDwellChange,
  });
  useEffect(() => {
    if (statusOf(query.error) === 404)
      void client.invalidateQueries({ queryKey: [...scope, 'employee', 'list'] });
  }, [query.error, client, scope]);
  return (
    <div className="mx-auto w-full max-w-4xl space-y-6 py-6">
      <Button variant="ghost" size="sm" nativeButton={false} render={<Link to="/announcements" />}>
        <ArrowLeft className="size-4" />
        Back to announcements
      </Button>
      {query.isPending && <p>Loading announcement…</p>}
      {statusOf(query.error) === 404 ? (
        <p role="alert">This announcement is no longer available.</p>
      ) : (
        <ErrorNotice error={query.error} />
      )}
      {item && statusOf(query.error) !== 404 && (
        <>
          <div className="flex items-center gap-3">
            <ProfileAvatar
              fallback="user"
              src={item.authorProfileImageUrl}
              name={item.authorName}
              className="size-11"
            />
            <div>
              <div className="flex flex-wrap items-baseline gap-x-2 gap-y-1">
                <p className="text-sm font-semibold">{item.authorName}</p>
                {(item.authorDesignationName || item.authorDepartmentName) && (
                  <span className="text-xs text-muted-foreground">
                    {[item.authorDesignationName, item.authorDepartmentName]
                      .filter(Boolean)
                      .join(' · ')}
                  </span>
                )}
              </div>
              <p className="mt-1 text-xs text-muted-foreground">
                {displayTime(item.publishedAt)} ·{' '}
                {getEnumLabel('Announcements', 'priority', item.priority ?? '')}
                {item.isPinned ? ' · Pinned' : ''}
              </p>
            </div>
          </div>
          <article
            ref={content}
            className="rounded-2xl rounded-tl-sm border border-border/60 bg-muted/25 p-5 select-text sm:ml-14 sm:p-6"
          >
            <h1 className="mb-3 text-xl font-semibold tracking-tight">{item.title}</h1>
            <MarkdownContent content={item.content} />
          </article>
          <p className="text-sm text-muted-foreground">
            {item.readAt ? `Read ${displayTime(item.readAt)}` : 'Unread'}
            {item.acknowledgedAt
              ? ` · Acknowledged ${displayTime(item.acknowledgedAt)}`
              : item.requiresAcknowledgment
                ? ' · Acknowledgment required'
                : ''}
          </p>
          <ErrorNotice error={runner.error} />
          {runner.needsRetry && (
            <div className="space-y-2 text-sm">
              <p>The result is unknown. Retry this operation before continuing.</p>
              <Button disabled={runner.busy} onClick={runner.retry}>
                Retry operation
              </Button>
            </div>
          )}
          {runner.error && !runner.locked && !item.isRead && item.capabilities?.canMarkRead && (
            <Button disabled={query.isError} onClick={() => runner.record('read')}>
              Retry recording read
            </Button>
          )}
          {item.capabilities?.canAcknowledge && (
            <Button
              disabled={runner.locked || !item.isRead || query.isError}
              onClick={() => runner.record('acknowledge')}
            >
              {runner.state.status === 'acknowledging' ? 'Acknowledging…' : 'Acknowledge'}
            </Button>
          )}
        </>
      )}
    </div>
  );
}
