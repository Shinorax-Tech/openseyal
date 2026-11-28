import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { inspectorEntities, parseEntity, resolveAuditEntityType } from '@/lib/entityInspector';
import { useMemo } from 'react';
import { useQuery } from '@tanstack/react-query';
import { useSearchParams } from 'react-router-dom';
import {
  seyalFeaturesAuditLogsLogsGetAuditLogEndpoint as getAuditLog,
  seyalFeaturesAuditLogsLogsGetAuditLogsEndpoint as getAuditLogs,
} from '@/api/endpoints/system-audit-logs/system-audit-logs';
import {
  SeyalDomainEnumsAuditActionType,
  type SeyalFeaturesAuditLogsLogsAuditLogResponse,
} from '@/api/models';
import { Button } from '@/components/ui/button';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import {
  FilterBar,
  FilterDateRange,
  FilterSearch,
  FilterSelect,
} from '@/components/common/filters';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { PageHeader } from '@/components/common/PageHeader';
import { SearchSelect } from '@/components/common/SearchSelect';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { ConditionalOperator, GridifyQueryBuilder } from '@/lib/gridify';

const { loadEmployeeOptions } = createLookupLoaders(LookupContext.AuditLogFilter);

const auditLogKey = ['/api/v1/auditlogs'] as const;
const actionTypes = Object.values(SeyalDomainEnumsAuditActionType);

function actionLabel(value?: string | null) {
  return value ? value.replace(/([a-z])([A-Z])/g, '$1 $2') : '-';
}

function auditTimestamp(value?: string | null) {
  if (!value) return '-';
  const date = new Date(value);
  return Number.isNaN(date.getTime())
    ? '-'
    : date.toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' });
}

function makeFilter({
  search,
  actionType,
  employeeId,
  dateFrom,
  dateTo,
}: {
  search: string;
  actionType: string;
  employeeId: string;
  dateFrom: string;
  dateTo: string;
}) {
  const builder = new GridifyQueryBuilder();
  let hasCondition = false;
  const and = () => {
    if (hasCondition) builder.and();
    hasCondition = true;
  };
  if (search.trim()) {
    and();
    builder
      .startGroup()
      .addCondition('employeeName', ConditionalOperator.Contains, search.trim(), false)
      .or()
      .addCondition('userName', ConditionalOperator.Contains, search.trim(), false)
      .or()
      .addCondition('summary', ConditionalOperator.Contains, search.trim(), false)
      .or()
      .addCondition('entityType', ConditionalOperator.Contains, search.trim(), false)
      .or()
      .addCondition('entityId', ConditionalOperator.Contains, search.trim(), false)
      .endGroup();
  }
  if (actionType) {
    and();
    builder.addCondition('actionType', ConditionalOperator.Equal, actionType);
  }
  if (employeeId) {
    and();
    builder.addCondition('employeeId', ConditionalOperator.Equal, employeeId);
  }
  if (dateFrom) {
    and();
    builder.addCondition(
      'createdAt',
      ConditionalOperator.GreaterThanOrEqual,
      `${dateFrom}T00:00:00`,
    );
  }
  if (dateTo) {
    and();
    builder.addCondition('createdAt', ConditionalOperator.LessThanOrEqual, `${dateTo}T23:59:59`);
  }
  return builder.build().filter || undefined;
}

export function AuditLogsPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const url = useGridifyUrlParams({
    defaultPageSize: 25,
    allowedPageSizes: [10, 15, 25, 50],
    defaultOrderBy: 'createdAt desc',
  });
  const actionType = url.getParam('actionType') ?? '';
  const employeeId = url.getParam('employeeId') ?? '';
  const dateFrom = url.getParam('dateFrom') ?? '';
  const dateTo = url.getParam('dateTo') ?? '';
  const selectedId = searchParams.get('auditLogId');
  const filter = useMemo(
    () => makeFilter({ search: url.search, actionType, employeeId, dateFrom, dateTo }),
    [url.search, actionType, employeeId, dateFrom, dateTo],
  );
  const params = {
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy,
    filter,
  };
  const logs = useQuery({
    queryKey: [...auditLogKey, params],
    queryFn: ({ signal }) => getAuditLogs(params, undefined, signal),
    retry: false,
  });
  const detail = useQuery({
    queryKey: [...auditLogKey, selectedId],
    queryFn: ({ signal }) => getAuditLog(selectedId!, undefined, signal),
    enabled: Boolean(selectedId),
    retry: false,
  });
  const rows = logs.data?.data ?? [];
  const actionOptions = actionTypes.map((value) => ({ value, label: actionLabel(value) }));

  function selectLog(id: string | undefined) {
    const next = new URLSearchParams(searchParams);
    if (id) next.set('auditLogId', id);
    else next.delete('auditLogId');
    setSearchParams(next);
  }

  return (
    <div className="flex flex-col gap-4">
      <PageHeader title="Audit logs" />
      <FilterBar>
        <FilterSearch
          value={url.search}
          onValueChange={(value) => url.setSearch(value)}
          placeholder="Search actor, summary, or entity"
        />
        <SearchSelect
          value={employeeId || null}
          onValueChange={(value) => url.setParam('employeeId', value)}
          loadOptions={loadEmployeeOptions}
          initialOption={
            employeeId
              ? {
                  value: employeeId,
                  label:
                    rows.find((row) => row.employeeId === employeeId)?.employeeName ??
                    'Selected employee',
                }
              : null
          }
          placeholder="Filter by employee"
          defaultOption={{ value: null, label: 'All employees' }}
          searchPlaceholder="Search employees..."
          triggerClassName="w-48"
          aria-label="Filter by employee actor"
        />
        <FilterSelect
          value={actionType || 'all'}
          onValueChange={(value) => url.setParam('actionType', value === 'all' ? null : value)}
          options={[{ value: 'all', label: 'All actions' }, ...actionOptions]}
          placeholder="All actions"
          width="w-44"
        />
        <FilterDateRange
          dateFrom={dateFrom || null}
          dateTo={dateTo || null}
          onChange={(from, to) => url.setParams({ dateFrom: from, dateTo: to })}
        />
      </FilterBar>

      {logs.isError ? (
        <div className="rounded-xl border border-destructive/30 p-6 text-sm text-destructive">
          <p>Audit logs could not be loaded. Check your access and try again.</p>
          <Button className="mt-3" size="sm" variant="outline" onClick={() => void logs.refetch()}>
            Retry
          </Button>
        </div>
      ) : (
        <div className="overflow-hidden rounded-xl border border-border bg-card">
          <div className="overflow-x-auto">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>
                    <SortableTableHead
                      field="createdAt"
                      label="When"
                      sortField={url.sortColumn}
                      sortDirection={url.sortDirection}
                      onSort={url.toggleSort}
                    />
                  </TableHead>
                  <TableHead>Actor</TableHead>
                  <TableHead>
                    <SortableTableHead
                      field="actionType"
                      label="Action"
                      sortField={url.sortColumn}
                      sortDirection={url.sortDirection}
                      onSort={url.toggleSort}
                    />
                  </TableHead>
                  <TableHead>Entity</TableHead>
                  <TableHead>Summary</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {logs.isPending ? (
                  <TableRow>
                    <TableCell colSpan={5} className="py-10 text-center text-muted-foreground">
                      Loading audit logs…
                    </TableCell>
                  </TableRow>
                ) : (
                  rows.map((row) => (
                    <TableRow
                      key={row.id}
                      onActivate={row.id ? () => selectLog(row.id) : undefined}
                    >
                      <TableCell className="whitespace-nowrap">
                        {auditTimestamp(row.createdAt)}
                      </TableCell>
                      <TableCell>
                        <EntityLink
                          type="employee"
                          id={row.employeeId}
                          label={row.employeeName || row.userName || 'System'}
                        />
                      </TableCell>
                      <TableCell>{actionLabel(row.actionType)}</TableCell>
                      <TableCell>
                        <AuditEntityReference log={row} />
                      </TableCell>
                      <TableCell className="max-w-sm truncate">{row.summary || '-'}</TableCell>
                    </TableRow>
                  ))
                )}
                {!logs.isPending && rows.length === 0 && (
                  <TableRow>
                    <TableCell colSpan={5} className="py-12 text-center text-muted-foreground">
                      No audit logs match these filters.
                    </TableCell>
                  </TableRow>
                )}
              </TableBody>
            </Table>
          </div>
          <GridifyPagination
            page={url.page}
            pageSize={url.pageSize}
            totalCount={logs.data?.count ?? 0}
            onPageChange={url.setPage}
            onPageSizeChange={url.setPageSize}
            pageSizeOptions={[10, 15, 25, 50]}
          />
        </div>
      )}

      <Dialog open={Boolean(selectedId)} onOpenChange={(open) => !open && selectLog(undefined)}>
        <DialogContent layout="one-column">
          <DialogHeader>
            <DialogTitle>Audit log details</DialogTitle>
            <DialogDescription>Review the recorded action and its changes.</DialogDescription>
          </DialogHeader>
          <DialogBody>
            {detail.isPending ? (
              <p className="text-sm text-muted-foreground">Loading audit log…</p>
            ) : detail.isError ? (
              <div className="text-sm text-destructive">
                <p>This audit log could not be loaded. Check your access and try again.</p>
                <Button
                  className="mt-3"
                  size="sm"
                  variant="outline"
                  onClick={() => void detail.refetch()}
                >
                  Retry
                </Button>
              </div>
            ) : detail.data ? (
              <AuditLogDetail log={detail.data} />
            ) : null}
          </DialogBody>
        </DialogContent>
      </Dialog>
    </div>
  );
}

function AuditLogDetail({ log }: { log: SeyalFeaturesAuditLogsLogsAuditLogResponse }) {
  return (
    <div className="space-y-5 text-sm">
      <dl className="grid grid-cols-[minmax(7rem,auto)_1fr] gap-x-4 gap-y-3">
        <dt className="text-muted-foreground">When</dt>
        <dd>{auditTimestamp(log.createdAt)}</dd>
        <dt className="text-muted-foreground">Actor</dt>
        <dd>
          <EntityLink
            type="employee"
            id={log.employeeId}
            label={log.employeeName || log.userName || 'System'}
          />
        </dd>
        <dt className="text-muted-foreground">Action</dt>
        <dd>{actionLabel(log.actionType)}</dd>
        <dt className="text-muted-foreground">Entity type</dt>
        <dd>
          <AuditEntityReference log={log} />
        </dd>
        <dt className="text-muted-foreground">Entity ID</dt>
        <dd className="break-all">
          <AuditEntityReference log={log} showId />
        </dd>
        <dt className="text-muted-foreground">Summary</dt>
        <dd className="whitespace-pre-wrap">{log.summary || '-'}</dd>
        <dt className="text-muted-foreground">Record ID</dt>
        <dd className="break-all">{log.id || '-'}</dd>
      </dl>
      <section className="space-y-2">
        <h3 className="font-medium">Changes</h3>
        <pre className="max-h-72 overflow-auto rounded-lg bg-muted p-3 text-xs wrap-break-word whitespace-pre-wrap">
          {log.changes || 'No change details recorded.'}
        </pre>
      </section>
    </div>
  );
}

function AuditEntityReference({
  log,
  showId = false,
}: {
  log: SeyalFeaturesAuditLogsLogsAuditLogResponse;
  showId?: boolean;
}) {
  const type = resolveAuditEntityType(log.entityType);
  const entity = type && log.entityId ? parseEntity(`${type}:${log.entityId}`) : null;
  if (!entity) return <>{(showId ? log.entityId : log.entityType) || '-'}</>;
  return (
    <EntityLink
      type={entity.type}
      id={entity.id}
      label={showId ? log.entityId : inspectorEntities[entity.type].label}
    />
  );
}
