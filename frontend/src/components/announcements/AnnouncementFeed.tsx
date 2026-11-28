import { Fragment, useEffect, useRef } from 'react';
import { Link } from 'react-router-dom';
import { ArrowDown, ArrowUp, Loader2, Megaphone } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import type { GridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import type { Announcement } from './api';
import { ErrorNotice } from './shared';
import { AnnouncementPost } from './AnnouncementPost';
import { useAnnouncementTimelineScroll } from './useAnnouncementTimelineScroll';

type TimelineControls = {
  hasOlder: boolean;
  loadingOlder: boolean;
  loadOlder: () => void;
  error: unknown;
};

function postDate(item: Announcement, publisher: boolean) {
  const value = publisher ? item.createdAt : item.publishedAt;
  return value
    ? new Date(value).toLocaleDateString(undefined, {
        weekday: 'long',
        month: 'long',
        day: 'numeric',
        year: 'numeric',
      })
    : 'Announcements';
}

export function AnnouncementFeed({
  publisher,
  items,
  count,
  loading,
  error,
  url,
  canCreate,
  timeline,
}: {
  publisher: boolean;
  items: Announcement[];
  count: number;
  loading: boolean;
  error: unknown;
  url: GridifyUrlParams;
  canCreate: boolean;
  timeline?: TimelineControls;
}) {
  const start = useRef<HTMLElement>(null);
  const lastLocation = useRef('');
  const pages = Math.max(1, Math.ceil(count / url.pageSize));
  const location = `${publisher}:${url.searchParams.toString()}`;
  const setPage = url.setPage;
  const scroll = useAnnouncementTimelineScroll({
    enabled: Boolean(timeline),
    items,
    loading,
    hasOlder: timeline?.hasOlder ?? false,
    loadingOlder: timeline?.loadingOlder ?? false,
    error: timeline?.error,
    loadOlder: timeline?.loadOlder ?? (() => undefined),
  });

  useEffect(() => {
    if (!timeline && !loading && !error && url.page > pages) setPage(pages);
  }, [timeline, loading, error, pages, setPage, url.page]);

  useEffect(() => {
    if (timeline || loading || error || lastLocation.current === location) return;
    if (lastLocation.current) start.current?.scrollIntoView({ block: 'start' });
    lastLocation.current = location;
  }, [timeline, loading, error, location]);

  return (
    <section
      ref={start}
      aria-label={publisher ? 'Announcement publishing feed' : 'Announcement feed'}
      className="flex min-h-96 flex-1 flex-col"
    >
      {error ? (
        <div className="py-3">
          <ErrorNotice error={error} />
        </div>
      ) : loading ? (
        <div role="status" className="space-y-5 py-5">
          {[0, 1, 2].map((key) => (
            <div key={key} className="flex animate-pulse gap-3">
              <div className="size-10 shrink-0 rounded-full bg-muted" />
              <div className="flex-1 space-y-3">
                <div className="h-3 w-36 rounded bg-muted" />
                <div className="h-4 w-2/3 rounded bg-muted" />
                <div className="h-16 rounded bg-muted/60" />
              </div>
            </div>
          ))}
          <span className="sr-only">Loading announcements…</span>
        </div>
      ) : !items.length ? (
        <div className="flex flex-1 flex-col items-center justify-center gap-3 px-3 py-10 text-center">
          <div className="rounded-2xl bg-primary/5 p-4 text-primary">
            <Megaphone className="size-7" />
          </div>
          <h2 className="font-semibold">
            {url.search ? 'No matching announcements' : 'You’re all caught up'}
          </h2>
          <p className="max-w-sm text-sm text-muted-foreground">
            {url.search
              ? 'Try a different search or filter.'
              : 'Organization news and updates will appear here.'}
          </p>
        </div>
      ) : (
        <>
          {timeline && (
            <div ref={scroll.top} className="min-h-px">
              <ErrorNotice error={timeline.error} />
              {timeline.hasOlder && (
                <div className="flex justify-center py-2">
                  <Button
                    variant="ghost"
                    size="sm"
                    disabled={timeline.loadingOlder}
                    onClick={scroll.requestOlder}
                  >
                    {timeline.loadingOlder ? (
                      <Loader2 className="size-3.5 animate-spin" />
                    ) : (
                      <ArrowUp className="size-3.5" />
                    )}
                    {timeline.loadingOlder
                      ? 'Loading older announcements…'
                      : timeline.error
                        ? 'Retry loading older announcements'
                        : 'Older announcements'}
                  </Button>
                </div>
              )}
            </div>
          )}
          {!timeline && url.page > 1 && (
            <div className="flex justify-center pt-2">
              <Button variant="ghost" size="sm" onClick={() => setPage(url.page - 1)}>
                <ArrowUp className="size-3.5" />
                Newer announcements
              </Button>
            </div>
          )}
          <div ref={scroll.list} className="py-1">
            {items.map((item, index) => {
              const date = postDate(item, publisher);
              return (
                <Fragment key={item.id}>
                  {(index === 0 || date !== postDate(items[index - 1], publisher)) && (
                    <div className="my-3 flex items-center gap-3">
                      <div className="h-px flex-1 bg-border" />
                      <span className="text-xs font-medium text-muted-foreground">{date}</span>
                      <div className="h-px flex-1 bg-border" />
                    </div>
                  )}
                  <AnnouncementPost item={item} publisher={publisher} />
                </Fragment>
              );
            })}
          </div>
          {!timeline && url.page < pages && (
            <div className="flex justify-center pb-2">
              <Button variant="ghost" size="sm" onClick={() => setPage(url.page + 1)}>
                <ArrowDown className="size-3.5" />
                Older announcements
              </Button>
            </div>
          )}
          {!timeline && pages > 1 && (
            <p className="pb-2 text-center text-xs text-muted-foreground">
              Page {url.page} of {pages}
            </p>
          )}
        </>
      )}
      {canCreate ? (
        <div className="sticky bottom-0 z-20 mt-auto bg-card/95 py-2 backdrop-blur-sm">
          <Link
            to="/announcements/publisher/new"
            className="flex items-center gap-2 rounded-xl border border-border bg-background px-3 py-2 text-sm text-muted-foreground transition-colors hover:border-primary/40 hover:text-foreground focus-visible:outline-2 focus-visible:outline-primary"
          >
            <Megaphone className="size-4 text-primary" />
            Share an announcement…
            <span className="ml-auto rounded-md bg-primary px-3 py-1.5 text-xs font-medium text-primary-foreground">
              Compose
            </span>
          </Link>
        </div>
      ) : (
        <p className="mt-auto border-t py-2 text-center text-xs text-muted-foreground">
          Organization news, shared with you.
        </p>
      )}
      <div ref={scroll.bottom} />
    </section>
  );
}
