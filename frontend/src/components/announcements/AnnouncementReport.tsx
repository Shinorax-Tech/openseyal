import { useQuery } from '@tanstack/react-query';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { FilterBar, FilterSearch, FilterSelect } from '@/components/common/filters';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { MetricStrip } from '@/components/common/MetricStrip';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { createResourceQueryBuilder, ConditionalOperator as Op } from '@/lib/gridify';
import { getField, type ResourceFieldName } from '@/schema';
import { getRecipients, getStats, Status, type Announcement, type RecipientParams } from './api';
import { addSchemaOrder, displayTime } from './model';
import { ErrorNotice, useAnnouncementContext } from './shared';

export function AnnouncementReport({ item }: { item: Announcement }) {
  const { scope } = useAnnouncementContext();
  const url = useGridifyUrlParams({
    defaultOrderBy: 'name asc',
    searchKey: 'recipientSearch',
    managedFilterKeys: ['receipt'],
  });
  const [search, setSearch] = useDebouncedUrlSearch('recipientSearch');
  const filter = url.getParam('receipt') ?? 'all';
  const builder = createResourceQueryBuilder('AnnouncementRecipients')
    .setPage(url.page)
    .setPageSize(url.pageSize);
  if (url.search) builder.addResourceCondition('name', Op.Contains, url.search, false);
  const receiptFilter =
    filter === 'unread'
      ? (['isRead', false] as const)
      : item.requiresAcknowledgment && filter === 'pending'
        ? (['isAcknowledged', false] as const)
        : item.requiresAcknowledgment && filter === 'acknowledged'
          ? (['isAcknowledged', true] as const)
          : null;
  if (receiptFilter) {
    if (url.search) builder.and();
    builder.addResourceCondition(receiptFilter[0], Op.Equal, receiptFilter[1]);
  }
  addSchemaOrder(builder, 'AnnouncementRecipients', url.orderBy);
  const params: RecipientParams = builder.build();
  const stats = useQuery({
    queryKey: [...scope, 'reports', item.id, 'stats'],
    queryFn: ({ signal }) => getStats(item.id!, undefined, signal),
    refetchOnMount: 'always',
    refetchOnWindowFocus: true,
  });
  const recipients = useQuery({
    queryKey: [...scope, 'reports', item.id, 'recipients', params],
    queryFn: ({ signal }) => getRecipients(item.id!, params, undefined, signal),
    refetchOnMount: 'always',
    refetchOnWindowFocus: true,
  });
  const totals = stats.data;
  const columns: ResourceFieldName<'AnnouncementRecipients'>[] = [
    'name',
    'employeeCode',
    'readAt',
    ...(item.requiresAcknowledgment ? (['acknowledgedAt'] as const) : []),
  ];
  const metrics = [
    {
      label:
        item.status === Status.Draft || item.status === Status.Scheduled
          ? 'Current intended audience'
          : 'Current audience',
      value: totals?.totalTargeted ?? '-',
    },
    { label: 'Read', value: totals ? `${totals.readCount} (${totals.readPercentage}%)` : '-' },
    { label: 'Pending read', value: totals?.pendingReadCount ?? '-' },
    ...(item.requiresAcknowledgment
      ? [
          {
            label: 'Acknowledged',
            value: totals ? `${totals.acknowledgedCount} (${totals.acknowledgedPercentage}%)` : '-',
          },
          { label: 'Pending acknowledgment', value: totals?.pendingAcknowledgmentCount ?? '-' },
        ]
      : []),
  ];
  return (
    <section aria-label="Audience reporting" className="space-y-5">
      <MetricStrip items={metrics} />
      <ErrorNotice error={stats.error} />
      <FilterBar>
        <FilterSearch
          value={search}
          onValueChange={setSearch}
          placeholder="Search recipients…"
          aria-label="Search recipients"
        />
        <FilterSelect
          value={
            filter === 'all' || filter === 'unread' || item.requiresAcknowledgment ? filter : 'all'
          }
          onValueChange={(value) => url.setParam('receipt', value)}
          options={[
            { value: 'all', label: 'All recipients' },
            { value: 'unread', label: 'Unread' },
            ...(item.requiresAcknowledgment
              ? [
                  { value: 'pending', label: 'Pending acknowledgment' },
                  { value: 'acknowledged', label: 'Acknowledged' },
                ]
              : []),
          ]}
        />
      </FilterBar>
      <div className="overflow-hidden rounded-xl border border-border bg-card shadow-xs">
        <Table>
          <TableHeader>
            <TableRow>
              {columns.map((field) => {
                const metadata = getField('AnnouncementRecipients', field);
                return (
                  <TableHead key={field}>
                    {metadata?.sortable ? (
                      <SortableTableHead
                        field={field}
                        label={metadata.label}
                        sortField={url.getSortDirection(field) ? field : null}
                        sortDirection={url.getSortDirection(field)}
                        onSort={url.toggleSort}
                        className="h-auto px-0"
                      />
                    ) : (
                      (metadata?.label ?? field)
                    )}
                  </TableHead>
                );
              })}
            </TableRow>
          </TableHeader>
          <TableBody>
            {recipients.isPending ? (
              <TableRow>
                <TableCell
                  colSpan={columns.length}
                  className="py-12 text-center text-muted-foreground"
                >
                  Loading recipients…
                </TableCell>
              </TableRow>
            ) : recipients.error ? (
              <TableRow>
                <TableCell colSpan={columns.length} className="p-4 whitespace-normal">
                  <ErrorNotice error={recipients.error} />
                </TableCell>
              </TableRow>
            ) : !recipients.data?.data?.length ? (
              <TableRow>
                <TableCell
                  colSpan={columns.length}
                  className="py-12 text-center text-muted-foreground"
                >
                  No current recipients match these filters.
                </TableCell>
              </TableRow>
            ) : (
              recipients.data.data.map((recipient) => (
                <TableRow key={recipient.employeeId}>
                  <TableCell className="py-3 font-medium">{recipient.name}</TableCell>
                  <TableCell className="py-3 text-muted-foreground">
                    {recipient.employeeCode ?? '-'}
                  </TableCell>
                  <TableCell className="py-3">{displayTime(recipient.readAt)}</TableCell>
                  {item.requiresAcknowledgment && (
                    <TableCell className="py-3">{displayTime(recipient.acknowledgedAt)}</TableCell>
                  )}
                </TableRow>
              ))
            )}
          </TableBody>
        </Table>
        <GridifyPagination
          page={url.page}
          pageSize={url.pageSize}
          totalCount={recipients.data?.count ?? 0}
          onPageChange={url.setPage}
          onPageSizeChange={url.setPageSize}
        />
      </div>
    </section>
  );
}
