import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { TableActionButton } from '@/components/common/TableActionButton';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { useMemo } from 'react';
import { Loader2, Pencil, Plus } from '@/components/ui/icons';
import {
  useSeyalFeaturesNotificationsTemplatesGetTemplatesEndpoint,
  useSeyalFeaturesNotificationsTemplatesGetTemplateCatalogEndpoint,
  useSeyalFeaturesNotificationsTemplatesGetTemplateBranchesEndpoint,
} from '@/api/endpoints/notifications-templating/notifications-templating';
import { PageHeader } from '@/components/common/PageHeader';
import { FilterBar, FilterSearch, FilterSelect } from '@/components/common/filters';
import { SearchSelect } from '@/components/common/SearchSelect';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import { Badge } from '@/components/ui/badge';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';
import { getEnumLabel, getFieldOptions } from '@/schema';
import { TemplateEditorDialog } from './TemplateEditorDialog';
import { loadTemplateBranches } from './templateUtils';

const events = getFieldOptions('NotificationTemplates', 'eventType');
const channels = getFieldOptions('NotificationTemplates', 'channel');

export function NotificationTemplatesPage() {
  const url = useGridifyUrlParams({
    defaultPageSize: 20,
    defaultOrderBy: 'eventType asc',
    managedFilterKeys: ['event', 'channel', 'scope', 'branch'],
  });
  const [searchDraft, setSearchDraft] = useDebouncedUrlSearch();
  const catalog = useSeyalFeaturesNotificationsTemplatesGetTemplateCatalogEndpoint();
  const event = url.getParam('event') ?? 'all';
  const channel = url.getParam('channel') ?? 'all';
  const scope = url.getParam('scope') ?? 'all';
  const branch = url.getParam('branch');
  const editor = url.getParam('template');
  const selectedBranch = useSeyalFeaturesNotificationsTemplatesGetTemplateBranchesEndpoint(
    {
      page: 1,
      pageSize: 1,
      filter: createResourceQueryBuilder('NotificationTemplateBranches')
        .addResourceCondition('id', ConditionalOperator.Equal, branch ?? '')
        .build().filter,
    },
    { query: { enabled: Boolean(branch) } },
  ).data?.data?.[0];

  const query = useMemo(() => {
    const builder = createResourceQueryBuilder('NotificationTemplates');
    const conditions: ['eventType' | 'channel' | 'branchId', string][] = [];
    if (event !== 'all') conditions.push(['eventType', event]);
    if (channel !== 'all') conditions.push(['channel', channel]);
    if (scope === 'organization') conditions.push(['branchId', 'null']);
    if (scope === 'branch' && branch) conditions.push(['branchId', branch]);
    if (scope === 'branch' && !branch) conditions.push(['branchId', 'null']);
    conditions.forEach(([field, value], index) => {
      if (index) builder.and();
      builder.addResourceCondition(
        field,
        field === 'branchId' && scope === 'branch' && !branch
          ? ConditionalOperator.NotEqual
          : ConditionalOperator.Equal,
        value,
      );
    });
    if (url.search.trim()) {
      if (conditions.length) builder.and();
      builder.addResourceCondition(
        'subjectTemplate',
        ConditionalOperator.Contains,
        url.search.trim(),
        false,
      );
    }
    return {
      includeDeleted: false,
      page: url.page,
      pageSize: url.pageSize,
      orderBy: url.orderBy,
      filter: builder.build().filter,
    };
  }, [event, channel, scope, branch, url.page, url.pageSize, url.orderBy, url.search]);
  const list = useSeyalFeaturesNotificationsTemplatesGetTemplatesEndpoint(query);

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Notification templates"
        actions={
          <PageHeaderButton
            onClick={() => url.setParam('template', 'new', false)}
            disabled={!catalog.data}
          >
            <Plus />
            Create template
          </PageHeaderButton>
        }
      />
      <FilterBar>
        <FilterSearch
          value={searchDraft}
          onValueChange={setSearchDraft}
          placeholder="Search subjects"
        />
        <FilterSelect
          value={scope}
          onValueChange={(value) => url.setParams({ scope: value, branch: null })}
          options={[
            { value: 'all', label: 'All scopes' },
            { value: 'organization', label: 'Organization-wide' },
            { value: 'branch', label: 'Branch' },
          ]}
          aria-label="Scope"
        />
        {scope === 'branch' && (
          <SearchSelect
            value={branch}
            onValueChange={(value) => url.setParam('branch', value)}
            loadOptions={loadTemplateBranches}
            initialOption={
              selectedBranch?.id
                ? { value: selectedBranch.id, label: selectedBranch.name ?? '' }
                : undefined
            }
            placeholder="Select branch"
            aria-label="Branch"
            className="w-48"
          />
        )}
        <FilterSelect
          value={event}
          onValueChange={(value) => url.setParam('event', value)}
          options={[{ value: 'all', label: 'All events' }, ...events]}
          aria-label="Event"
        />
        <FilterSelect
          value={channel}
          onValueChange={(value) => url.setParam('channel', value)}
          options={[{ value: 'all', label: 'All channels' }, ...channels]}
          aria-label="Channel"
        />
      </FilterBar>
      {catalog.isError && (
        <NetworkUnavailable
          title="Couldn't load template options"
          onRetry={() => void catalog.refetch()}
        />
      )}
      {list.isError ? (
        <NetworkUnavailable
          title="Couldn't load notification templates"
          onRetry={() => void list.refetch()}
        />
      ) : (
        <div className="overflow-hidden rounded-xl border border-border bg-card">
          <div className="overflow-x-auto">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>
                    <SortableTableHead
                      field="eventType"
                      label="Event"
                      sortField={url.getSortDirection('eventType') ? 'eventType' : null}
                      sortDirection={url.getSortDirection('eventType')}
                      onSort={url.toggleSort}
                    />
                  </TableHead>
                  <TableHead>
                    <SortableTableHead
                      field="channel"
                      label="Channel"
                      sortField={url.getSortDirection('channel') ? 'channel' : null}
                      sortDirection={url.getSortDirection('channel')}
                      onSort={url.toggleSort}
                    />
                  </TableHead>
                  <TableHead>
                    <SortableTableHead
                      field="branchName"
                      label="Scope"
                      sortField={url.getSortDirection('branchName') ? 'branchName' : null}
                      sortDirection={url.getSortDirection('branchName')}
                      onSort={url.toggleSort}
                    />
                  </TableHead>
                  <TableHead>
                    <SortableTableHead
                      field="subjectTemplate"
                      label="Subject"
                      sortField={url.getSortDirection('subjectTemplate') ? 'subjectTemplate' : null}
                      sortDirection={url.getSortDirection('subjectTemplate')}
                      onSort={url.toggleSort}
                    />
                  </TableHead>
                  <TableHead>Actions</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {list.isLoading ? (
                  <TableRow>
                    <TableCell colSpan={5} className="h-36 text-center">
                      <Loader2 className="mx-auto size-5 animate-spin" />
                      <span className="sr-only">Loading templates</span>
                    </TableCell>
                  </TableRow>
                ) : !list.data?.data?.length ? (
                  <TableRow>
                    <TableCell colSpan={5} className="py-12 text-center text-muted-foreground">
                      No custom templates found. Built-in messages apply until you create one.
                    </TableCell>
                  </TableRow>
                ) : (
                  list.data.data.map((template) => (
                    <TableRow key={template.id}>
                      <TableCell>
                        {getEnumLabel(
                          'NotificationTemplates',
                          'eventType',
                          template.eventType ?? '',
                        )}
                      </TableCell>
                      <TableCell>
                        <div className="flex flex-col items-start gap-1">
                          {getEnumLabel('NotificationTemplates', 'channel', template.channel ?? '')}
                          {!catalog.data?.events
                            ?.find((item) => item.eventType === template.eventType)
                            ?.deliverableChannels?.includes(template.channel!) &&
                            catalog.data && <Badge variant="outline">Not delivered</Badge>}
                        </div>
                      </TableCell>
                      <TableCell>{template.branchName ?? 'Organization-wide'}</TableCell>
                      <TableCell className="max-w-80 truncate">
                        {template.subjectTemplate}
                      </TableCell>
                      <TableCell className="space-x-1 text-right">
                        <TableActionButton
                          disabled={!template.id}
                          onClick={() => url.setParam('template', template.id, false)}
                          label={`Edit ${getEnumLabel('NotificationTemplates', 'eventType', template.eventType ?? '')} template`}
                        >
                          <Pencil aria-hidden="true" />
                        </TableActionButton>
                      </TableCell>
                    </TableRow>
                  ))
                )}
              </TableBody>
            </Table>
          </div>
          <GridifyPagination
            page={url.page}
            pageSize={url.pageSize}
            totalCount={list.data?.count ?? 0}
            onPageChange={url.setPage}
            onPageSizeChange={url.setPageSize}
          />
        </div>
      )}
      {editor && catalog.data && (
        <TemplateEditorDialog
          key={editor}
          templateId={editor === 'new' ? null : editor}
          catalog={catalog.data}
          onClose={() => url.setParam('template', null, false)}
        />
      )}
    </div>
  );
}
