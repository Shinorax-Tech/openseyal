import { useTabState } from '@/hooks/useTabState';
import { ApprovalInboxFilters } from './ApprovalInboxFilters';
import { approvalInboxQuery } from './approvalInboxQuery';
import { useSearchParams } from 'react-router-dom';
import { useSeyalFeaturesApprovalsGetApprovalInboxEndpoint } from '@/api/endpoints/approvals/approvals';
import {
  SeyalFeaturesApprovalsApprovalInboxView as View,
  type SeyalDomainEntitiesApprovalsApprovalRequestType as RequestType,
} from '@/api/models';
import { usePermissions } from '@/hooks/usePermissions';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { getEnumLabel, getFieldOptions } from '@/schema';
import { PageHeader } from '@/components/common/PageHeader';
import { PageTabs } from '@/components/common/PageTabs';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';

import { Badge } from '@/components/ui/badge';
import { ApprovalReviewPanel } from './ApprovalReviewPanel';

const pageSizes = [10, 20, 50];

export function ApprovalInboxPage() {
  const { can } = usePermissions();
  const [params, setParams] = useSearchParams();
  const canOverride = can('approvals.override');
  const view = useTabState({
    storageKey: 'approval-inbox',
    tabs: [View.Assigned, View.Reviewed, ...(canOverride ? [View.Overrides] : [])],
    defaultTab: View.Assigned,
    requestedTab: params.get('view'),
  });
  const state = useGridifyUrlParams({
    defaultPageSize: 20,
    allowedPageSizes: pageSizes,
    defaultOrderBy: view === View.Reviewed ? 'createdAt desc' : 'createdAt asc',
  });
  const typeOptions = getFieldOptions('Approvals', 'requestType');
  const requestType = typeOptions.find((option) => option.value === params.get('requestType'))
    ?.value as RequestType | undefined;
  const purpose = getFieldOptions('Approvals', 'purpose').find(
    (option) => option.value === params.get('purpose'),
  )?.value;
  const roundStatus = getFieldOptions('Approvals', 'roundStatus').find(
    (option) => option.value === params.get('roundStatus'),
  )?.value;
  const approvalId = params.get('approvalId');
  const query = useSeyalFeaturesApprovalsGetApprovalInboxEndpoint(
    approvalInboxQuery(state, view, requestType, purpose, roundStatus),
  );
  const rows = query.data?.data || [];
  function select(id: string | null) {
    setParams((previous) => {
      const next = new URLSearchParams(previous);
      if (id) next.set('approvalId', id);
      else next.delete('approvalId');
      return next;
    });
  }
  return (
    <div className="min-w-0 space-y-5">
      <PageHeader title="Approval Center" />
      <PageTabs
        value={view}
        tabs={Object.values(View)
          .filter((value) => value !== View.Overrides || canOverride)
          .map((value) => ({ value, label: value }))}
        onValueChange={(value) => state.setParams({ tab: value, approvalId: null, orderBy: null })}
      />
      <div className={approvalId ? 'hidden lg:block' : ''}>
        <ApprovalInboxFilters
          state={state}
          requestType={requestType}
          purpose={purpose}
          roundStatus={roundStatus}
        />
      </div>
      <div
        className={
          approvalId
            ? 'grid min-w-0 items-start gap-5 lg:grid-cols-[minmax(0,1fr)_minmax(24rem,1fr)]'
            : 'min-w-0'
        }
      >
        <div
          className={`${approvalId ? 'hidden lg:block' : ''} min-w-0 overflow-hidden rounded-xl border bg-card`}
        >
          {query.isPending ? (
            <p role="status" className="p-8 text-center text-muted-foreground">
              Loading requests…
            </p>
          ) : query.isError ? (
            <NetworkUnavailable
              title="Could not load approvals"
              onRetry={() => void query.refetch()}
            />
          ) : (
            <div className="overflow-x-auto">
              <Table>
                <TableHeader>
                  <TableRow>
                    {[
                      ['employeeName', 'Employee'],
                      ['requestType', 'Request'],
                      ['createdAt', 'Submitted'],
                      ['roundStatus', 'Round status'],
                    ].map(([field, label]) => (
                      <TableHead key={field}>
                        <SortableTableHead
                          field={field}
                          label={label}
                          sortField={state.getSortDirection(field) ? field : null}
                          sortDirection={state.getSortDirection(field)}
                          onSort={state.toggleSort}
                        />
                      </TableHead>
                    ))}
                    {view === View.Reviewed && <TableHead>Your review</TableHead>}
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {rows.map((row) => (
                    <TableRow
                      key={row.approvalId}
                      data-state={row.approvalId === approvalId ? 'selected' : undefined}
                      onActivate={row.approvalId ? () => select(row.approvalId!) : undefined}
                    >
                      <TableCell>
                        <div className="font-medium">{row.employeeName}</div>
                        <div className="text-xs text-muted-foreground">{row.employeeCode}</div>
                        <div className="text-xs text-muted-foreground">
                          {[row.branchName, row.departmentName].filter(Boolean).join(' · ')}
                        </div>
                      </TableCell>
                      <TableCell className="max-w-64">
                        <span className="font-medium">
                          {getEnumLabel('Approvals', 'requestType', row.requestType || '')}
                        </span>
                        <div className="text-xs text-muted-foreground">
                          {getEnumLabel('Approvals', 'purpose', row.purpose || '')} · Round{' '}
                          {row.roundNumber}
                        </div>
                        <p
                          className="mt-1 truncate text-xs text-muted-foreground"
                          title={row.summary}
                        >
                          {row.summary}
                        </p>
                      </TableCell>
                      <TableCell className="text-xs">
                        {row.createdAt ? new Date(row.createdAt).toLocaleDateString() : '-'}
                      </TableCell>
                      <TableCell>
                        <Badge variant="secondary">
                          {getEnumLabel('Approvals', 'roundStatus', row.roundStatus || '')}
                        </Badge>
                      </TableCell>
                      {view === View.Reviewed && (
                        <TableCell>
                          {row.myApprovalStepStatus
                            ? getEnumLabel(
                                'Approvals',
                                'myApprovalStepStatus',
                                row.myApprovalStepStatus,
                              )
                            : '-'}
                        </TableCell>
                      )}
                    </TableRow>
                  ))}
                  {!rows.length && (
                    <TableRow>
                      <TableCell
                        colSpan={view === View.Reviewed ? 5 : 4}
                        className="p-10 text-center text-muted-foreground"
                      >
                        {view === View.Assigned
                          ? 'No requests awaiting your review.'
                          : view === View.Overrides
                            ? 'No requests available to override.'
                            : 'No reviewed requests found.'}
                      </TableCell>
                    </TableRow>
                  )}
                </TableBody>
              </Table>
            </div>
          )}
          {!query.isError && (
            <GridifyPagination
              page={state.page}
              pageSize={state.pageSize}
              totalCount={query.data?.count || 0}
              onPageChange={state.setPage}
              onPageSizeChange={state.setPageSize}
              pageSizeOptions={pageSizes}
              compact={Boolean(approvalId)}
            />
          )}
        </div>
        {approvalId && (
          <ApprovalReviewPanel
            key={approvalId}
            approvalId={approvalId}
            onClose={() => select(null)}
            onSelect={select}
          />
        )}
      </div>
    </div>
  );
}
