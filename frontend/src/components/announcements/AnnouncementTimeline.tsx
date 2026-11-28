import { useEffect } from 'react';
import { useInfiniteQuery } from '@tanstack/react-query';
import type { GridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { ConditionalOperator as Op, createResourceQueryBuilder } from '@/lib/gridify';
import { getFeed } from './api';
import { AnnouncementFeed } from './AnnouncementFeed';
import { ErrorNotice, useAnnouncementContext } from './shared';

export function AnnouncementTimeline({
  url,
  canCreate,
}: {
  url: GridifyUrlParams;
  canCreate: boolean;
}) {
  const { scope, enabled } = useAnnouncementContext();
  const builder = createResourceQueryBuilder('Announcements')
    .setPage(1)
    .setPageSize(url.pageSize)
    .addResourceOrderBy('publishedAt');
  if (url.search) builder.addResourceCondition('title', Op.Contains, url.search, false);
  const params = builder.build();
  const before = url.getParam('before');
  // The URL retains the number of cursor batches to restore on reload or navigation.
  const history = Math.max(1, Number.parseInt(url.getParam('history') ?? '1', 10) || 1);
  const query = useInfiniteQuery({
    queryKey: [...scope, 'employee', 'list', 'timeline', params, before],
    queryFn: ({ signal, pageParam }) =>
      getFeed({ ...params, before: pageParam }, undefined, signal),
    initialPageParam: before,
    getNextPageParam: (last) => (last.hasMore ? (last.olderCursor ?? undefined) : undefined),
    enabled,
    refetchOnWindowFocus: true,
  });
  const loaded = query.data?.pages.length ?? 0;
  const needsOlder = loaded > 0 && loaded < history && query.hasNextPage;
  const fetchNextPage = query.fetchNextPage;
  useEffect(() => {
    if (needsOlder && !query.isFetching && !query.isFetchNextPageError)
      void fetchNextPage({ cancelRefetch: false });
  }, [needsOlder, loaded, query.isFetching, query.isFetchNextPageError, fetchNextPage]);

  const pages = query.data?.pages.slice(0, history) ?? [];
  // Each batch is already chronological; the API supplies older batches after newer ones.
  const items = [...pages].reverse().flatMap((page) => page.data);
  function loadOlder() {
    if (query.isFetching) return;
    if (query.isFetchNextPageError) void fetchNextPage({ cancelRefetch: false });
    else url.setParam('history', pages.length + 1, false);
  }
  return (
    <>
      {query.isRefetchError && !query.isFetchNextPageError && <ErrorNotice error={query.error} />}
      <AnnouncementFeed
        publisher={false}
        items={items}
        count={query.data?.pages[0]?.count ?? 0}
        loading={query.isPending}
        error={query.isLoadingError ? query.error : null}
        url={url}
        canCreate={canCreate}
        timeline={{
          hasOlder: Boolean(pages.at(-1)?.hasMore),
          loadingOlder:
            query.isFetchingNextPage || Boolean(needsOlder && !query.isFetchNextPageError),
          loadOlder,
          error: query.isFetchNextPageError ? query.error : null,
        }}
      />
    </>
  );
}
