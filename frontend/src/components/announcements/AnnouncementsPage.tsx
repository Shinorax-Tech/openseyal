import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { Megaphone, PenLine } from '@/components/ui/icons';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { PageHeader } from '@/components/common/PageHeader';
import { FilterSearch } from '@/components/common/filters';
import { Button } from '@/components/ui/button';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { createResourceQueryBuilder, ConditionalOperator as Op } from '@/lib/gridify';
import { getManagementList } from './api';
import { addSchemaOrder } from './model';
import { useAnnouncementContext } from './shared';
import { AnnouncementFeed } from './AnnouncementFeed';
import { AnnouncementTimeline } from './AnnouncementTimeline';

export function AnnouncementsPage({ publisher = false }: { publisher?: boolean }) {
  const { scope, enabled, manage, options } = useAnnouncementContext();
  const url = useGridifyUrlParams({
    defaultOrderBy: publisher ? 'createdAt desc' : 'publishedAt asc',
  });
  const [search, setSearch] = useDebouncedUrlSearch();
  const builder = createResourceQueryBuilder('Announcements')
    .setPage(url.page)
    .setPageSize(url.pageSize);
  if (url.search) builder.addResourceCondition('title', Op.Contains, url.search, false);
  addSchemaOrder(builder, 'Announcements', url.orderBy);
  const params = builder.build();
  const allowed = !publisher || manage;
  const query = useQuery({
    queryKey: [...scope, 'management', 'list', params],
    queryFn: ({ signal }) => getManagementList(params, undefined, signal),
    enabled: enabled && publisher && Boolean(allowed),
    refetchOnWindowFocus: true,
  });
  if (publisher && !allowed)
    return (
      <div className="space-y-5 p-6">
        <PageHeader
          title="Manage announcements"
          actions={
            <PageHeaderButton
              variant="outline"
              nativeButton={false}
              render={<Link to="/announcements" />}
            >
              Back to feed
            </PageHeaderButton>
          }
        />
        <p>Publisher access is unavailable.</p>
      </div>
    );
  return (
    <div className="flex w-full flex-1 flex-col pt-2">
      <header className="flex flex-wrap items-center justify-between gap-3 pb-3">
        <div className="flex items-center gap-3">
          <div className="flex size-9 items-center justify-center rounded-xl bg-primary/10 text-primary">
            <Megaphone className="size-5" />
          </div>
          <h1 className="text-xl font-semibold tracking-tight">
            {publisher ? 'Manage announcements' : 'Announcements'}
          </h1>
        </div>
        <div className="flex items-center gap-2">
          {publisher ? (
            <Button
              variant="ghost"
              size="sm"
              nativeButton={false}
              render={<Link to="/announcements" />}
            >
              Back to feed
            </Button>
          ) : (
            manage && (
              <Button
                variant="ghost"
                size="sm"
                nativeButton={false}
                render={<Link to="/announcements/publisher" />}
              >
                Manage posts
              </Button>
            )
          )}
          {manage && options.data?.canCreate && (
            <Button
              size="sm"
              nativeButton={false}
              render={<Link to="/announcements/publisher/new" />}
            >
              <PenLine className="size-3.5" />
              Write an announcement
            </Button>
          )}
        </div>
      </header>
      <FilterSearch
        value={search}
        onValueChange={(value) => {
          setSearch(value);
          if (!publisher && (url.getParam('history') || url.getParam('before')))
            url.setParams({ history: null, before: null }, false);
        }}
        placeholder="Find an announcement…"
        aria-label="Search announcement titles"
      />
      {publisher ? (
        <AnnouncementFeed
          publisher={publisher}
          items={query.data?.data ?? []}
          count={query.data?.count ?? 0}
          loading={query.isPending}
          error={query.error}
          url={url}
          canCreate={Boolean(manage && options.data?.canCreate)}
        />
      ) : (
        <AnnouncementTimeline
          key={JSON.stringify([scope, url.search, url.pageSize, url.getParam('before')])}
          url={url}
          canCreate={Boolean(manage && options.data?.canCreate)}
        />
      )}
    </div>
  );
}
