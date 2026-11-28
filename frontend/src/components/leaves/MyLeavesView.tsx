import { refreshLeave } from '@/lib/leaveQueries';
import { usePermissions } from '@/hooks/usePermissions';
import { MyFormXX } from './earned/FormXX';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { XCircle } from '@/components/ui/icons';
import { TableActionButton } from '@/components/common/TableActionButton';
import { invalidateApprovalQueries } from '@/lib/approvalQueries';
import { useTabState } from '@/hooks/useTabState';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import React, { useMemo, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useQueryClient } from '@tanstack/react-query';
import { useAppStore } from '@/store';
import {
  getSeyalFeaturesLeaveManagementRequestsGetMyRequestsEndpointQueryKey,
  seyalFeaturesLeaveManagementRequestsCancelMyRequestEndpoint,
  useSeyalFeaturesLeaveManagementBalancesGetMyBalancesEndpoint,
  useSeyalFeaturesLeaveManagementRequestsGetMyRequestsEndpoint,
  useSeyalFeaturesLeaveManagementTransactionsGetMyTransactionsEndpoint,
  seyalFeaturesLeaveManagementRequestsGetMyRequestEndpoint,
} from '@/api/endpoints/leave-management/leave-management';
import { useSeyalFeaturesFilesAttachmentsGetFileDownloadUrlEndpoint } from '@/api/endpoints/file-management/file-management';
import type {
  SeyalFeaturesLeaveManagementMyLeaveRequestResponse,
  SeyalFeaturesLeaveManagementTransactionsLeaveTransactionResponse,
} from '@/api/models';
import { getEnumLabel, getFieldOptions } from '@/schema';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { MetricStrip } from '@/components/common/MetricStrip';
import { PageTabs } from '@/components/common/PageTabs';
import { PageHeader } from '@/components/common/PageHeader';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { ApprovalHistory } from '@/components/approvals/ApprovalHistory';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { FilterBar, FilterSelect } from '@/components/common/filters';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { errorStatus, leaveDate, leaveFilter } from './leaveUtils';
import {
  Sheet,
  SheetContent,
  SheetHeader,
  SheetTitle,
  SheetBody,
  SheetFooter,
} from '@/components/ui/sheet';

type Tab = 'requests' | 'ledger';

export const MyLeavesView: React.FC = () => {
  const client = useQueryClient();
  const openModal = useAppStore((state) => state.openModal);
  const [searchParams, setSearchParams] = useSearchParams();
  const [cancelTarget, setCancelTarget] =
    useState<SeyalFeaturesLeaveManagementMyLeaveRequestResponse | null>(null);
  const [detail, setDetail] = useState<SeyalFeaturesLeaveManagementMyLeaveRequestResponse | null>(
    null,
  );
  const tab = useTabState<Tab>({
    storageKey: 'my-leaves',
    tabs: ['requests', 'ledger'],
    defaultTab: 'requests',
  });
  const statusFilter = searchParams.get('status') ?? '';
  const typeFilter = searchParams.get('leaveType') ?? '';
  const { page, pageSize, orderBy, setPage, setPageSize, toggleSort, getSortDirection } =
    useGridifyUrlParams({
      defaultPageSize: 15,
      allowedPageSizes: [10, 15, 25, 50],
      defaultOrderBy: 'createdAt desc',
    });
  const { profile } = usePermissions();
  const balancesQuery = useSeyalFeaturesLeaveManagementBalancesGetMyBalancesEndpoint();
  const requestsQuery = useSeyalFeaturesLeaveManagementRequestsGetMyRequestsEndpoint(
    {
      page,
      pageSize,
      orderBy: orderBy || undefined,
      filter: statusFilter
        ? leaveFilter('LeaveRequests', { conditions: [['status', statusFilter]] })
        : undefined,
    },
    { query: { enabled: tab === 'requests' } },
  );
  const ledgerQuery = useSeyalFeaturesLeaveManagementTransactionsGetMyTransactionsEndpoint(
    {
      page,
      pageSize,
      orderBy: orderBy || undefined,
      filter: typeFilter
        ? leaveFilter('LeaveTransactions', { conditions: [['leaveType', typeFilter]] })
        : undefined,
    },
    { query: { enabled: tab === 'ledger' } },
  );
  const balances = useMemo(
    () => (Array.isArray(balancesQuery.data) ? balancesQuery.data : []),
    [balancesQuery.data],
  );
  const requests = requestsQuery.data?.data ?? [];
  const ledger = ledgerQuery.data?.data ?? [];
  const statusOptions = getFieldOptions('LeaveRequests', 'status');
  const typeOptions = getFieldOptions('LeaveTransactions', 'leaveType');

  const setTab = (next: Tab) => {
    setSearchParams(
      (previous) => {
        const params = new URLSearchParams(previous);
        params.set('tab', next);
        params.set('page', '1');
        params.delete('orderBy');
        return params;
      },
      { replace: true },
    );
  };

  const cancel = async () => {
    if (!cancelTarget?.id || !cancelTarget.concurrencyToken) return;
    try {
      await seyalFeaturesLeaveManagementRequestsCancelMyRequestEndpoint(cancelTarget.id, {
        headers: { 'If-Match': cancelTarget.concurrencyToken },
      });
      await Promise.all([invalidateApprovalQueries(client), refreshLeave(client)]);
      toast.add({
        title: 'Request cancelled',
        description: 'Your leave request was cancelled.',
        type: 'success',
      });
      setCancelTarget(null);
    } catch (error: unknown) {
      if (errorStatus(error) === 412) {
        toast.add({
          title: 'Record changed',
          description: 'Record has changed by another user. Reloading latest data...',
          type: 'info',
        });
        await client.invalidateQueries({
          queryKey: getSeyalFeaturesLeaveManagementRequestsGetMyRequestsEndpointQueryKey(),
        });
      } else {
        toast.add({
          title: 'Could not cancel request',
          description: getErrorMessage(error, 'Please try again.'),
          type: 'error',
        });
      }
    }
  };

  const sortedBalances = useMemo(
    () => [...balances].sort((a, b) => String(a.leaveType).localeCompare(String(b.leaveType))),
    [balances],
  );
  const today = new Date().toISOString().slice(0, 10);

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="My Leaves"
        actions={
          <>
            {profile?.employeeId && <MyFormXX employeeId={profile.employeeId} />}
            <PageHeaderButton mutation onClick={() => openModal('leave')}>
              Apply for Leave
            </PageHeaderButton>
          </>
        }
      />
      {balancesQuery.isError ? (
        <p className="text-sm text-destructive">Could not load leave balances.</p>
      ) : null}
      {sortedBalances.length ? (
        <MetricStrip
          items={sortedBalances.map((balance) => ({
            label: getEnumLabel('LeaveRequests', 'type', String(balance.leaveType)),
            value: (
              <>
                {balance.availableBalance ?? 0}{' '}
                <span className="font-sans text-xs font-normal text-muted-foreground">
                  days available
                </span>
                <span className="mt-1 block font-sans text-xs font-normal text-muted-foreground">
                  {balance.accruedBalance ?? 0} accrued · {balance.pendingDays ?? 0} pending
                </span>
                {balance.leaveType === 'Earned' && (
                  <span className="mt-1 block font-sans text-xs font-normal text-muted-foreground">
                    {balance.statutoryAccruedDays ?? 0} statutory accrued
                    <br />
                    {balance.refusedCarryForwardDays ?? 0} protected carry-forward (included)
                    <br />
                    {balance.statutoryPayableDays ?? 0} payable
                  </span>
                )}
              </>
            ),
          }))}
        />
      ) : !balancesQuery.isLoading ? (
        <p className="text-sm text-muted-foreground">No leave balances available.</p>
      ) : null}

      <PageTabs
        value={tab}
        onValueChange={(value) => setTab(value as Tab)}
        tabs={[
          { value: 'requests', label: 'My Requests' },
          { value: 'ledger', label: 'My Ledger' },
        ]}
      />

      {tab === 'requests' ? (
        <FilterBar>
          <FilterSelect
            value={statusFilter || 'all'}
            onValueChange={(value) =>
              setSearchParams(
                (previous) => {
                  const next = new URLSearchParams(previous);
                  if (value === 'all') next.delete('status');
                  else next.set('status', value);
                  next.set('page', '1');
                  return next;
                },
                { replace: true },
              )
            }
            placeholder="All statuses"
            width="w-40"
            options={[{ value: 'all', label: 'All statuses' }, ...statusOptions]}
          />
        </FilterBar>
      ) : (
        <FilterBar>
          <FilterSelect
            value={typeFilter || 'all'}
            onValueChange={(value) =>
              setSearchParams(
                (previous) => {
                  const next = new URLSearchParams(previous);
                  if (value === 'all') next.delete('leaveType');
                  else next.set('leaveType', value);
                  next.set('page', '1');
                  return next;
                },
                { replace: true },
              )
            }
            placeholder="All leave types"
            width="w-40"
            options={[{ value: 'all', label: 'All leave types' }, ...typeOptions]}
          />
        </FilterBar>
      )}

      {tab === 'requests' ? (
        <div className="rounded-xl border border-border bg-card">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>
                  <SortableTableHead
                    field="type"
                    label="Type"
                    sortField={getSortDirection('type') ? 'type' : null}
                    sortDirection={getSortDirection('type')}
                    onSort={toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="startDate"
                    label="Date range"
                    sortField={getSortDirection('startDate') ? 'startDate' : null}
                    sortDirection={getSortDirection('startDate')}
                    onSort={toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="totalDays"
                    label="Days"
                    sortField={getSortDirection('totalDays') ? 'totalDays' : null}
                    sortDirection={getSortDirection('totalDays')}
                    onSort={toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="reason"
                    label="Reason"
                    sortField={getSortDirection('reason') ? 'reason' : null}
                    sortDirection={getSortDirection('reason')}
                    onSort={toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="status"
                    label="Status"
                    sortField={getSortDirection('status') ? 'status' : null}
                    sortDirection={getSortDirection('status')}
                    onSort={toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="proofFileName"
                    label="Proof"
                    sortField={getSortDirection('proofFileName') ? 'proofFileName' : null}
                    sortDirection={getSortDirection('proofFileName')}
                    onSort={toggleSort}
                  />
                </TableHead>
                <TableHead />
              </TableRow>
            </TableHeader>
            <TableBody>
              {requestsQuery.isLoading && (
                <TableRow>
                  <TableCell
                    colSpan={7}
                    className="py-10 text-center text-muted-foreground"
                    role="status"
                  >
                    Loading leave requests…
                  </TableCell>
                </TableRow>
              )}
              {requests.map((request: SeyalFeaturesLeaveManagementMyLeaveRequestResponse) => {
                const canCancel =
                  (request.status === 'Pending' || request.status === 'Approved') &&
                  Boolean(request.startDate && request.startDate >= today);
                return (
                  <TableRow
                    key={request.id}
                    onActivate={() => {
                      if (!request.id) return;
                      void seyalFeaturesLeaveManagementRequestsGetMyRequestEndpoint(request.id)
                        .then(setDetail)
                        .catch(() =>
                          toast.add({
                            title: 'Could not load request',
                            description: 'Please try again.',
                            type: 'error',
                          }),
                        );
                    }}
                  >
                    <TableCell>
                      {getEnumLabel('LeaveRequests', 'type', String(request.type))}
                    </TableCell>
                    <TableCell>
                      {leaveDate(request.startDate)} – {leaveDate(request.endDate)}
                    </TableCell>
                    <TableCell>{request.totalDays ?? 0}</TableCell>
                    <TableCell className="max-w-56 truncate">{request.reason}</TableCell>
                    <TableCell>
                      <Badge
                        variant={
                          request.status === 'Approved'
                            ? 'default'
                            : request.status === 'Rejected'
                              ? 'destructive'
                              : 'secondary'
                        }
                        title={request.rejectedReason ?? undefined}
                      >
                        {request.status}
                      </Badge>
                    </TableCell>
                    <TableCell>
                      {request.proofId ? <AttachmentLink fileId={request.proofId} /> : '-'}
                    </TableCell>
                    <TableCell className="space-x-1 text-right">
                      {canCancel ? (
                        <TableActionButton
                          onClick={() => setCancelTarget(request)}
                          label="Cancel leave request"
                          tone="destructive"
                        >
                          <XCircle aria-hidden="true" />
                        </TableActionButton>
                      ) : null}
                    </TableCell>
                  </TableRow>
                );
              })}
              {!requests.length && !requestsQuery.isLoading ? (
                <TableRow>
                  <TableCell colSpan={7} className="py-10 text-center text-muted-foreground">
                    No leave requests found.
                  </TableCell>
                </TableRow>
              ) : null}
            </TableBody>
          </Table>
          <GridifyPagination
            page={page}
            pageSize={pageSize}
            totalCount={requestsQuery.data?.count ?? 0}
            onPageChange={setPage}
            onPageSizeChange={setPageSize}
          />
        </div>
      ) : (
        <div className="rounded-xl border border-border bg-card">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>
                  <SortableTableHead
                    field="createdAt"
                    label="Date"
                    sortField={getSortDirection('createdAt') ? 'createdAt' : null}
                    sortDirection={getSortDirection('createdAt')}
                    onSort={toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="leaveType"
                    label="Leave type"
                    sortField={getSortDirection('leaveType') ? 'leaveType' : null}
                    sortDirection={getSortDirection('leaveType')}
                    onSort={toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="type"
                    label="Transaction"
                    sortField={getSortDirection('type') ? 'type' : null}
                    sortDirection={getSortDirection('type')}
                    onSort={toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="change"
                    label="Change"
                    sortField={getSortDirection('change') ? 'change' : null}
                    sortDirection={getSortDirection('change')}
                    onSort={toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="note"
                    label="Note"
                    sortField={getSortDirection('note') ? 'note' : null}
                    sortDirection={getSortDirection('note')}
                    onSort={toggleSort}
                  />
                </TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {ledgerQuery.isLoading && (
                <TableRow>
                  <TableCell
                    colSpan={5}
                    className="py-10 text-center text-muted-foreground"
                    role="status"
                  >
                    Loading transactions…
                  </TableCell>
                </TableRow>
              )}
              {ledger.map(
                (row: SeyalFeaturesLeaveManagementTransactionsLeaveTransactionResponse) => (
                  <TableRow key={row.id}>
                    <TableCell>{leaveDate(row.createdAt)}</TableCell>
                    <TableCell>
                      {getEnumLabel('LeaveRequests', 'type', String(row.leaveType))}
                    </TableCell>
                    <TableCell>
                      {getEnumLabel('LeaveTransactions', 'type', String(row.type))}
                    </TableCell>
                    <TableCell
                      className={Number(row.change) >= 0 ? 'text-success' : 'text-destructive'}
                    >
                      {Number(row.change) > 0 ? '+' : ''}
                      {row.change}
                    </TableCell>
                    <TableCell>{row.note || '-'}</TableCell>
                  </TableRow>
                ),
              )}
              {!ledger.length && !ledgerQuery.isLoading ? (
                <TableRow>
                  <TableCell colSpan={5} className="py-10 text-center text-muted-foreground">
                    No leave transactions found.
                  </TableCell>
                </TableRow>
              ) : null}
            </TableBody>
          </Table>
          <GridifyPagination
            page={page}
            pageSize={pageSize}
            totalCount={ledgerQuery.data?.count ?? 0}
            onPageChange={setPage}
            onPageSizeChange={setPageSize}
          />
        </div>
      )}
      <ConfirmDialog
        open={Boolean(cancelTarget)}
        onOpenChange={(open) => !open && setCancelTarget(null)}
        title="Cancel leave request"
        description={
          cancelTarget?.status === 'Approved'
            ? `Cancelling will restore ${cancelTarget.totalDays ?? 0} days to your ${cancelTarget.type} balance.`
            : 'Are you sure you want to cancel this request?'
        }
        confirmLabel="Cancel request"
        onConfirm={cancel}
      />
      <Sheet open={Boolean(detail)} onOpenChange={(open) => !open && setDetail(null)}>
        <SheetContent>
          <SheetHeader>
            <SheetTitle>Leave request</SheetTitle>
          </SheetHeader>
          <SheetBody>
            {detail ? (
              <div className="space-y-4 text-sm">
                <p>
                  {getEnumLabel('LeaveRequests', 'type', String(detail.type))} · {detail.totalDays}{' '}
                  days
                </p>
                <p>
                  {leaveDate(detail.startDate)} – {leaveDate(detail.endDate)}
                </p>
                <p className="wrap-break-word whitespace-pre-wrap">{detail.reason}</p>
                <p>
                  Status: {getEnumLabel('LeaveRequests', 'status', detail.status ?? '')}
                  {detail.rejectedReason ? ` · ${detail.rejectedReason}` : ''}
                </p>
                {detail.proofId ? <AttachmentLink fileId={detail.proofId} /> : null}
                <section className="space-y-3">
                  <h3 className="font-medium">Approval progress</h3>
                  <ApprovalHistory rounds={detail.approvalRounds} steps={detail.approvalSteps} />
                </section>
              </div>
            ) : null}
          </SheetBody>
          <SheetFooter>
            <Button variant="outline" onClick={() => setDetail(null)}>
              Close
            </Button>
          </SheetFooter>
        </SheetContent>
      </Sheet>
    </div>
  );
};

const AttachmentLink: React.FC<{ fileId: string }> = ({ fileId }) => {
  const query = useSeyalFeaturesFilesAttachmentsGetFileDownloadUrlEndpoint(fileId);
  return query.data?.url ? (
    <a className="text-primary underline" href={query.data.url} target="_blank" rel="noreferrer">
      View
    </a>
  ) : (
    <span className="text-muted-foreground">Loading</span>
  );
};
