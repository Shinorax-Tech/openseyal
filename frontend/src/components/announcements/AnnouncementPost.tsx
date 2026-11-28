import { Link } from 'react-router-dom';
import { useQueryClient, type InfiniteData } from '@tanstack/react-query';
import { BarChart3, CheckCheck, ExternalLink, Pencil, Pin } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import { ProfileAvatar } from '@/components/ui/avatar';
import { Badge } from '@/components/ui/badge';
import { getEnumLabel } from '@/schema';
import {
  acknowledge,
  getFeedItem,
  markRead,
  Priority,
  type Announcement,
  type FeedResponse,
} from './api';
import { applyReceipt, displayTime, receiptToken } from './model';
import { useAnnouncementReadVisibility } from './useAnnouncementReadVisibility';
import {
  MarkdownContent,
  requestHeaders,
  statusOf,
  useAnnouncementContext,
  useOperation,
} from './shared';

export function AnnouncementPost({
  item,
  publisher = false,
}: {
  item: Announcement;
  publisher?: boolean;
}) {
  const { scope } = useAnnouncementContext();
  const client = useQueryClient();
  const operation = useOperation();
  const href = publisher ? `/announcements/publisher/${item.id}` : `/announcements/${item.id}`;
  const timestamp = publisher ? item.createdAt : item.publishedAt;
  const post = useAnnouncementReadVisibility({
    enabled:
      !publisher &&
      !item.isRead &&
      Boolean(item.id && receiptToken(item) && item.capabilities?.canMarkRead) &&
      !operation.locked &&
      !operation.error,
    receiptKey: `${item.id}:${receiptToken(item)}`,
    onRead: () => record('read'),
  });
  function record(kind: 'read' | 'acknowledge') {
    if (!item.id || !receiptToken(item)) return;
    const id = item.id;
    const headers = requestHeaders(receiptToken(item));
    void operation.run(async () => {
      try {
        const receipt = await (kind === 'read' ? markRead : acknowledge)(id, headers);
        client.setQueryData<Announcement>(
          [...scope, 'employee', 'detail', id],
          applyReceipt(item, receipt),
        );
        client.setQueriesData<InfiniteData<FeedResponse, string | null>>(
          { queryKey: [...scope, 'employee', 'list'] },
          (previous) =>
            previous && {
              ...previous,
              pages: previous.pages.map((page) => ({
                ...page,
                data: page.data.map((post) =>
                  post.id === id ? applyReceipt(post, receipt) : post,
                ),
              })),
            },
        );
        await client.invalidateQueries({ queryKey: [...scope, 'employee', 'list'] });
      } catch (error) {
        if ([403, 404, 409, 412].includes(statusOf(error) ?? 0)) {
          // Refresh the receipt token before allowing another attempt.
          await client.invalidateQueries({ queryKey: [...scope, 'employee'] });
          const fresh = await client.fetchQuery({
            queryKey: [...scope, 'employee', 'detail', id],
            queryFn: ({ signal }) => getFeedItem(id, undefined, signal),
            staleTime: 0,
          });
          if (kind === 'read' ? fresh.isRead : fresh.isAcknowledged) return;
        }
        throw error;
      }
    });
  }
  return (
    <article
      ref={post}
      data-announcement-id={item.id}
      className="group/post relative flex gap-2 px-1 py-2 transition-colors focus-within:bg-muted/35 hover:bg-muted/35 sm:gap-3"
    >
      <ProfileAvatar
        fallback="user"
        src={item.authorProfileImageUrl}
        name={item.authorName}
        className="mt-0.5 size-8"
      />
      <div className="min-w-0 flex-1 select-text">
        <div className="flex flex-wrap items-baseline gap-x-2 gap-y-1 pr-4">
          <span className="text-sm font-semibold">{item.authorName || 'Unknown author'}</span>
          {(item.authorDesignationName || item.authorDepartmentName) && (
            <span className="text-xs text-muted-foreground">
              {[item.authorDesignationName, item.authorDepartmentName].filter(Boolean).join(' · ')}
            </span>
          )}
          <time
            dateTime={timestamp ?? undefined}
            title={displayTime(timestamp)}
            className="text-xs text-muted-foreground"
          >
            {timestamp
              ? new Date(timestamp).toLocaleTimeString(undefined, {
                  hour: 'numeric',
                  minute: '2-digit',
                })
              : ''}
          </time>
          {!publisher && !item.isRead && (
            <span className="flex items-center gap-1 text-xs text-primary">
              <span className="size-1.5 rounded-full bg-primary" />
              Unread
            </span>
          )}
          {item.isPinned && (
            <span className="flex items-center gap-1 text-xs text-muted-foreground">
              <Pin className="size-3" />
              Pinned
            </span>
          )}
          {item.priority && item.priority !== Priority.Normal && (
            <Badge variant="secondary" className="text-[10px]">
              {getEnumLabel('Announcements', 'priority', item.priority)}
            </Badge>
          )}
          {publisher && (
            <Badge variant="outline" className="text-[10px]">
              {getEnumLabel('Announcements', 'status', item.status ?? '')}
            </Badge>
          )}
        </div>
        <div className="mt-1 rounded-2xl rounded-tl-sm border border-border/60 bg-muted/25 px-3 py-2">
          <h2 className="mb-1 text-base leading-snug font-semibold">{item.title}</h2>
          <MarkdownContent content={item.content} />
        </div>
        {publisher && item.scheduledFor && (
          <p className="mt-3 text-xs text-muted-foreground">
            Scheduled for {displayTime(item.scheduledFor)}
          </p>
        )}
        {publisher && item.expiresAt && (
          <p className="mt-2 text-xs text-muted-foreground">
            {Date.parse(item.expiresAt) <= Date.now() ? 'Expired' : 'Expires'}{' '}
            {displayTime(item.expiresAt)}
          </p>
        )}
        {!publisher && item.requiresAcknowledgment && (
          <div className="mt-3 flex flex-wrap items-center gap-2">
            {item.isAcknowledged ? (
              <span className="flex items-center gap-1 text-xs text-success">
                <CheckCheck className="size-3.5" />
                Acknowledged
              </span>
            ) : (
              <span className="text-xs text-muted-foreground">Acknowledgment requested</span>
            )}
          </div>
        )}
        {operation.feedback}
        <div className="mt-3 flex flex-wrap items-center gap-1 rounded-lg border bg-card p-1 shadow-xs sm:pointer-events-none sm:absolute sm:top-0 sm:right-1 sm:z-10 sm:mt-0 sm:-translate-y-1/2 sm:opacity-0 sm:transition-opacity sm:group-focus-within/post:pointer-events-auto sm:group-focus-within/post:opacity-100 sm:group-hover/post:pointer-events-auto sm:group-hover/post:opacity-100 [@media(hover:none)]:pointer-events-auto [@media(hover:none)]:static [@media(hover:none)]:mt-3 [@media(hover:none)]:translate-y-0 [@media(hover:none)]:opacity-100">
          <Button variant="ghost" size="sm" nativeButton={false} render={<Link to={href} />}>
            <ExternalLink className="size-3.5" />
            Open
          </Button>
          {!publisher && item.capabilities?.canAcknowledge && !item.isAcknowledged && (
            <Button
              variant="ghost"
              size="sm"
              disabled={operation.locked}
              onClick={() => record('acknowledge')}
            >
              <CheckCheck className="size-3.5" />
              Acknowledge
            </Button>
          )}
          {publisher && item.capabilities?.canEdit && (
            <Button variant="ghost" size="sm" nativeButton={false} render={<Link to={href} />}>
              <Pencil className="size-3.5" />
              Edit
            </Button>
          )}
          {publisher && item.capabilities?.canViewStatistics && (
            <Button
              variant="ghost"
              size="sm"
              nativeButton={false}
              render={<Link to={`${href}?tab=report`} />}
            >
              <BarChart3 className="size-3.5" />
              Insights
            </Button>
          )}
        </div>
      </div>
    </article>
  );
}
