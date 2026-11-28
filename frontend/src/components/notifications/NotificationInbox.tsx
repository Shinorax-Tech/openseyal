import { useEffect, useRef, useState } from 'react';
import { useInfiniteQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import {
  seyalFeaturesNotificationsInboxArchiveInboxItemEndpoint as archiveItem,
  seyalFeaturesNotificationsInboxReadAllInboxEndpoint as readAll,
  seyalFeaturesNotificationsInboxReadInboxItemEndpoint as readItem,
  seyalFeaturesNotificationsInboxSeeInboxEndpoint as seeInbox,
  seyalFeaturesNotificationsInboxUnreadInboxItemEndpoint as unreadItem,
  seyalFeaturesNotificationsInboxListInboxEndpoint as listInbox,
  useSeyalFeaturesNotificationsInboxInboxSummaryEndpoint as useInboxSummary,
} from '@/api/endpoints/notification-inbox/notification-inbox';
import type { SeyalFeaturesNotificationsInboxInAppNotificationResponse as Notification } from '@/api/models';
import { Button } from '@/components/ui/button';
import { Bell } from '@/components/ui/icons';
import { Popover, PopoverContent, PopoverTitle, PopoverTrigger } from '@/components/ui/popover';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { inboxListKey, invalidateInbox, useInboxUpdates } from './useInboxUpdates';

interface NotificationInboxProps {
  canUpdate: boolean;
  resolveAction: (url: string | null) => string | null;
}

export function NotificationInbox({ canUpdate, resolveAction }: NotificationInboxProps) {
  const [open, setOpen] = useState(false);
  const summary = useInboxSummary();
  const unseen = summary.data?.unseenCount ?? 0;
  useInboxUpdates();

  return (
    <Popover open={open} onOpenChange={setOpen}>
      <PopoverTrigger
        render={<Button variant="ghost" size="icon-sm" className="relative" />}
        aria-label={unseen ? `Notifications, ${unseen} new` : 'Notifications'}
      >
        <Bell className="size-4" />
        {unseen > 0 && (
          <span
            aria-hidden="true"
            className="absolute -top-1 -right-1 rounded-full bg-primary px-1 text-[10px] leading-4 text-primary-foreground"
          >
            {unseen > 99 ? '99+' : unseen}
          </span>
        )}
      </PopoverTrigger>
      <PopoverContent align="end" className="w-96 max-w-[calc(100vw-2rem)] gap-0 p-0">
        {open && (
          <InboxList
            canUpdate={canUpdate}
            resolveAction={resolveAction}
            onNavigate={() => setOpen(false)}
          />
        )}
      </PopoverContent>
    </Popover>
  );
}

function InboxList({
  canUpdate,
  resolveAction,
  onNavigate,
}: NotificationInboxProps & { onNavigate: () => void }) {
  const client = useQueryClient();
  const inbox = useInfiniteQuery({
    queryKey: [...inboxListKey, 'infinite'],
    initialPageParam: null as string | null,
    queryFn: ({ pageParam, signal }) =>
      listInbox({ before: pageParam, includeArchived: false, pageSize: 20 }, undefined, signal),
    getNextPageParam: (page) => page.olderCursor ?? undefined,
  });

  const firstPage = inbox.data?.pages[0];
  const latest = firstPage?.data[0]?.createdAt;
  const unseen = firstPage?.unseenCount ?? 0;
  const lastSeen = useRef<string | undefined>(undefined);
  const { mutate: markSeen, isPending: isMarkingSeen } = useMutation({
    mutationFn: (upTo: string) => seeInbox({ upTo }),
    onSuccess: () => invalidateInbox(client),
  });

  const update = useMutation({
    mutationFn: async (
      action:
        | { type: 'read' | 'unread' | 'archive'; item: Notification }
        | { type: 'readAll'; upTo: string },
    ) => {
      switch (action.type) {
        case 'read':
          await readItem(action.item.id);
          break;
        case 'unread':
          await unreadItem(action.item.id);
          break;
        case 'archive':
          await archiveItem(action.item.id, {
            headers: { 'If-Match': action.item.concurrencyToken },
          });
          break;
        case 'readAll':
          await readAll({ upTo: action.upTo, category: null, entityId: null, entityType: null });
          break;
      }
    },
    onSettled: () => invalidateInbox(client),
    onError: (error) => {
      toast.add({ title: getErrorMessage(error, 'Could not update notifications'), type: 'error' });
    },
  });
  const updatePending = update.isPending;

  useEffect(() => {
    if (
      canUpdate &&
      latest &&
      unseen &&
      !updatePending &&
      !isMarkingSeen &&
      lastSeen.current !== latest
    ) {
      lastSeen.current = latest;
      markSeen(latest);
    }
  }, [canUpdate, latest, unseen, markSeen, updatePending, isMarkingSeen]);

  const busy =
    updatePending ||
    isMarkingSeen ||
    Boolean(canUpdate && latest && unseen && lastSeen.current !== latest);

  return (
    <>
      <div className="flex min-h-12 items-center justify-between gap-2 border-b px-4 py-2">
        <PopoverTitle>Notifications</PopoverTitle>
        {canUpdate && latest && Boolean(firstPage?.unreadCount) && (
          <Button
            size="xs"
            variant="ghost"
            disabled={busy}
            onClick={() => update.mutate({ type: 'readAll', upTo: latest })}
          >
            Mark all as read
          </Button>
        )}
      </div>
      <div className="max-h-[min(28rem,55dvh)] overflow-y-auto">
        {inbox.isPending ? (
          <p role="status" className="px-4 py-6 text-muted-foreground">
            Loading notifications…
          </p>
        ) : !firstPage ? (
          <div className="space-y-2 px-4 py-6">
            <p role="alert">Couldn’t load notifications.</p>
            <Button size="sm" variant="outline" onClick={() => void inbox.refetch()}>
              Try again
            </Button>
          </div>
        ) : firstPage.data.length === 0 ? (
          <p className="px-4 py-6 text-muted-foreground">You’re all caught up.</p>
        ) : (
          <ul className="divide-y">
            {inbox.data?.pages
              .flatMap((page) => page.data)
              .map((item) => {
                const action = resolveAction(item.actionUrl);
                return (
                  <li key={item.id} className="px-4 py-3">
                    <div className="flex items-start justify-between gap-2">
                      <h3 className="min-w-0 font-medium wrap-break-word">
                        {!item.readAt && (
                          <>
                            <span
                              className="mr-2 inline-block size-2 rounded-full bg-primary align-middle"
                              aria-hidden="true"
                            />
                            <span className="sr-only">Unread. </span>
                          </>
                        )}
                        {item.title}
                      </h3>
                      <time
                        dateTime={item.createdAt}
                        className="shrink-0 text-xs text-muted-foreground"
                      >
                        {new Date(item.createdAt).toLocaleDateString(undefined, {
                          dateStyle: 'medium',
                        })}
                      </time>
                    </div>
                    <p className="mt-1 text-sm wrap-break-word whitespace-pre-wrap text-muted-foreground">
                      {item.body}
                    </p>
                    {(action || canUpdate) && (
                      <div className="mt-2 flex flex-wrap items-center gap-1">
                        {action && (
                          <Button
                            size="xs"
                            variant="link"
                            nativeButton={false}
                            render={<Link to={action} />}
                            onClick={() => {
                              if (canUpdate && !item.readAt) update.mutate({ type: 'read', item });
                              onNavigate();
                            }}
                          >
                            Open
                          </Button>
                        )}
                        {canUpdate && (
                          <>
                            <Button
                              size="xs"
                              variant="ghost"
                              disabled={busy}
                              onClick={() =>
                                update.mutate({ type: item.readAt ? 'unread' : 'read', item })
                              }
                            >
                              {item.readAt ? 'Mark unread' : 'Mark read'}
                            </Button>
                            <Button
                              size="xs"
                              variant="ghost"
                              disabled={busy}
                              onClick={() => update.mutate({ type: 'archive', item })}
                            >
                              Archive
                            </Button>
                          </>
                        )}
                      </div>
                    )}
                  </li>
                );
              })}
          </ul>
        )}
        {inbox.hasNextPage && (
          <div className="border-t p-2 text-center">
            <Button
              size="sm"
              variant="ghost"
              disabled={inbox.isFetching}
              onClick={() => void inbox.fetchNextPage()}
            >
              {inbox.isFetchingNextPage
                ? 'Loading…'
                : inbox.isFetchNextPageError
                  ? 'Retry loading older notifications'
                  : 'Load older notifications'}
            </Button>
          </div>
        )}
      </div>
    </>
  );
}
