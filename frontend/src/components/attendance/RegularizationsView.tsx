import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { RotateCcw } from '@/components/ui/icons';
import { TableActionButton } from '@/components/common/TableActionButton';
import { invalidateApprovalQueries } from '@/lib/approvalQueries';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import React, { useMemo, useRef, useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useSearchParams } from 'react-router-dom';
import { v7 as uuidv7 } from 'uuid';
import { ApprovalHistory } from '@/components/approvals/ApprovalHistory';
import { ApprovalPreviewPanel } from '@/components/approvals/ApprovalPreviewPanel';
import {
  DialogBody,
  DialogGrid,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { useSeyalFeaturesIdentityProfileGetMeEndpoint } from '@/api/endpoints/identity-access/identity-access';
import {
  getSeyalFeaturesAttendanceRegularizationsGetMyRegularizationsEndpointQueryKey,
  getSeyalFeaturesAttendanceRegularizationsGetMyRegularizationEndpointQueryKey,
  seyalFeaturesAttendanceRegularizationsCancelMyRegularizationEndpoint,
  seyalFeaturesAttendanceRegularizationsCreateMyRegularizationEndpoint,
  seyalFeaturesAttendanceRegularizationsGetMyRegularizationEndpoint,
  useSeyalFeaturesAttendanceRegularizationsGetMyRegularizationsEndpoint,
} from '@/api/endpoints/attendance-regularizations/attendance-regularizations';
import type { SeyalFeaturesAttendanceRegularizationsRegularizationResponse as Regularization } from '@/api/models';
import { SeyalDomainEnumsRegularizationReasonType } from '@/api/models';
import { SeyalDomainEntitiesApprovalsApprovalRequestType as ApprovalRequestType } from '@/api/models';
import { getFieldOptions } from '@/schema';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { DatePicker } from '@/components/common/DatePicker';
import { SearchSelect } from '@/components/common/SearchSelect';
import {
  FilterBar,
  FilterDateRange,
  FilterSearch,
  FilterSelect,
} from '@/components/common/filters';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { PageHeader } from '@/components/common/PageHeader';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { useSeyalFeaturesCoreHRBranchesGetBranchEndpoint } from '@/api/endpoints/core-hr/core-hr';
import { ConditionalOperator, GridifyQueryBuilder } from '@/lib/gridify';
import { useDebounce } from '@/hooks/useDebounce';

const { loadBranchOptions } = createLookupLoaders(LookupContext.RegularizationFilter);

const dateOffset = (date: string, offset: number) => {
  const [year, month, day] = date.split('-').map(Number);
  const adjusted = new Date(Date.UTC(year, month - 1, day + offset));
  return `${adjusted.getUTCFullYear()}-${String(adjusted.getUTCMonth() + 1).padStart(2, '0')}-${String(adjusted.getUTCDate()).padStart(2, '0')}`;
};
const branchNowParts = (timezone?: string | null) => {
  const parts = new Intl.DateTimeFormat('en-CA', {
    timeZone: timezone || undefined,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    hourCycle: 'h23',
  }).formatToParts(new Date());
  const value = (type: string) => parts.find((part) => part.type === type)?.value ?? '';
  return {
    date: `${value('year')}-${value('month')}-${value('day')}`,
    time: `${value('hour')}:${value('minute')}`,
  };
};
const localTime = (iso?: string | null, timezone?: string | null) =>
  iso
    ? new Intl.DateTimeFormat(undefined, {
        timeZone: timezone || undefined,
        hour: '2-digit',
        minute: '2-digit',
        second: '2-digit',
        hourCycle: 'h23',
      }).format(new Date(iso))
    : '-';
const localStamp = (date: string, time: string) =>
  `${date}T${time.length === 5 ? `${time}:00` : time}`;
const messageForError = (error: unknown) => {
  const status = (error as { response?: { status?: number } })?.response?.status;
  if (status === 400)
    return getErrorMessage(
      error,
      'Check the date and punch times, including daylight saving time.',
    );
  if (status === 403) return 'This action is unavailable to your account.';
  if (status === 404) return 'This request is unavailable or outside your scope.';
  if (status === 409)
    return getErrorMessage(
      error,
      'The request has expired, conflicts with another session, or is no longer valid.',
    );
  if (status === 412)
    return 'This request changed. It has been refreshed; review it before trying again.';
  return getErrorMessage(error, 'Unable to complete the action. Please try again.');
};
const notify = (type: 'success' | 'error', title: string, description?: string) =>
  toast.add({ title, description, type });

export const RegularizationsView: React.FC = () => {
  const client = useQueryClient();
  const [searchParams] = useSearchParams();
  const state = useGridifyUrlParams({
    defaultPageSize: 20,
    allowedPageSizes: [10, 20, 50],
    defaultOrderBy: 'createdAt desc',
  });
  const { setParam } = state;
  const { data: profile } = useSeyalFeaturesIdentityProfileGetMeEndpoint();
  const branchQuery = useSeyalFeaturesCoreHRBranchesGetBranchEndpoint(profile?.branchId || '', {
    query: { enabled: Boolean(profile?.branchId) },
  });
  const branchTimezone = branchQuery.data?.timezone;
  const branchToday = branchNowParts(branchTimezone).date;
  const [initialDate, setInitialDate] = useState(() => searchParams.get('date') || branchToday);
  const [date, setDate] = useState(initialDate);
  const [inTime, setInTime] = useState('09:00:00');
  const [outDate, setOutDate] = useState(initialDate);
  const [outTime, setOutTime] = useState('');
  const [reasonType, setReasonType] = useState<string>(
    SeyalDomainEnumsRegularizationReasonType.ForgotToPunch,
  );
  const [reason, setReason] = useState('');
  const [createOpen, setCreateOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  const idempotencyKeys = useRef(new Map<string, string>());
  const keyFor = (operation: string) => {
    const existing = idempotencyKeys.current.get(operation);
    if (existing) return existing;
    const key = uuidv7();
    idempotencyKeys.current.set(operation, key);
    return key;
  };
  const clearKey = (operation: string, error?: unknown) => {
    const status = (error as { response?: { status?: number } })?.response?.status;
    if (!error || status) idempotencyKeys.current.delete(operation);
  };
  const status = state.getParam('status') || 'Pending';
  const searchParam = state.getParam('search') || '';
  const [searchInput, setSearchInput] = useState(searchParam);
  const debouncedSearch = useDebounce(searchInput, 300);
  const branchId = state.getParam('branch') || '';
  const reasonTypeFilter = state.getParam('reasonType') || '';
  const dateFrom = state.getParam('dateFrom');
  const dateTo = state.getParam('dateTo');
  React.useEffect(() => setSearchInput(searchParam), [searchParam]);
  React.useEffect(() => {
    if (debouncedSearch.trim() !== searchParam) setParam('search', debouncedSearch.trim());
  }, [debouncedSearch, searchParam, setParam]);
  const filter = useMemo(() => {
    const builder = new GridifyQueryBuilder();
    let hasCondition = false;
    const addCondition = (field: string, operator: ConditionalOperator, value: string) => {
      if (hasCondition) builder.and();
      builder.addCondition(field, operator, value, false);
      hasCondition = true;
    };
    if (debouncedSearch.trim()) {
      builder
        .startGroup()
        .addCondition('employeeName', ConditionalOperator.Contains, debouncedSearch.trim(), false)
        .or()
        .addCondition('employeeCode', ConditionalOperator.Contains, debouncedSearch.trim(), false)
        .or()
        .addCondition('reason', ConditionalOperator.Contains, debouncedSearch.trim(), false)
        .endGroup();
      hasCondition = true;
    }
    if (branchId) addCondition('branchId', ConditionalOperator.Equal, branchId);
    if (status !== 'All') addCondition('status', ConditionalOperator.Equal, status);
    if (reasonTypeFilter) addCondition('reasonType', ConditionalOperator.Equal, reasonTypeFilter);
    if (dateFrom) addCondition('date', ConditionalOperator.GreaterThanOrEqual, dateFrom);
    if (dateTo) addCondition('date', ConditionalOperator.LessThanOrEqual, dateTo);
    return builder.build().filter || undefined;
  }, [branchId, dateFrom, dateTo, debouncedSearch, reasonTypeFilter, status]);
  const params = {
    page: state.page,
    pageSize: state.pageSize,
    orderBy: state.orderBy || 'createdAt desc',
    filter,
    actionableOnly: false,
  };
  const query = useSeyalFeaturesAttendanceRegularizationsGetMyRegularizationsEndpoint(params);
  const selectedId = state.getParam('regularizationId');
  const detail = useQuery({
    queryKey: getSeyalFeaturesAttendanceRegularizationsGetMyRegularizationEndpointQueryKey(
      selectedId || '',
    ),
    queryFn: ({ signal }) =>
      seyalFeaturesAttendanceRegularizationsGetMyRegularizationEndpoint(
        selectedId!,
        undefined,
        signal,
      ),
    enabled: Boolean(selectedId),
    retry: false,
  });
  const rows = query.data?.data ?? [];
  const reasonOptions = getFieldOptions('AttendanceRegularizations', 'reasonType');
  const statusOptions = getFieldOptions('AttendanceRegularizations', 'status');

  const refresh = async () => {
    await Promise.all([
      client.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceRegularizationsGetMyRegularizationsEndpointQueryKey(),
      }),
      invalidateApprovalQueries(client),
      ...(selectedId
        ? [
            client.invalidateQueries({
              queryKey:
                getSeyalFeaturesAttendanceRegularizationsGetMyRegularizationEndpointQueryKey(
                  selectedId,
                ),
            }),
          ]
        : []),
    ]);
  };
  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    const branchNow = branchNowParts(branchTimezone);
    const checkInLocal = localStamp(date, inTime);
    const checkOutLocal = outTime ? localStamp(outDate, outTime) : undefined;
    if (
      checkInLocal > localStamp(branchNow.date, branchNow.time) ||
      (checkOutLocal && checkOutLocal > localStamp(branchNow.date, branchNow.time))
    ) {
      notify('error', 'Punch times must be in the past.');
      return;
    }
    if (checkOutLocal && checkOutLocal <= checkInLocal) {
      notify('error', 'Check out must be after check in.');
      return;
    }
    setBusy(true);
    const payload = {
      date,
      checkInTime: inTime.length === 5 ? `${inTime}:00` : inTime,
      checkOutTime: outTime ? (outTime.length === 5 ? `${outTime}:00` : outTime) : null,
      checkOutDate: outTime ? outDate : null,
      reasonType:
        reasonType as (typeof SeyalDomainEnumsRegularizationReasonType)[keyof typeof SeyalDomainEnumsRegularizationReasonType],
      reason: reason.trim(),
    };
    const operation = `submit:${JSON.stringify(payload)}`;
    try {
      await seyalFeaturesAttendanceRegularizationsCreateMyRegularizationEndpoint(payload, {
        headers: { 'Idempotency-Key': keyFor(operation) },
      });
      clearKey(operation);
      setReason('');
      setCreateOpen(false);
      notify('success', 'Request submitted', 'Attendance will update after approval.');
      await refresh();
    } catch (error) {
      clearKey(operation, error);
      notify('error', 'Could not submit request', messageForError(error));
    } finally {
      setBusy(false);
    }
  };
  const cancel = async (item: Regularization) => {
    setBusy(true);
    const operation = `cancel:${item.id}:${item.concurrencyToken}`;
    try {
      await seyalFeaturesAttendanceRegularizationsCancelMyRegularizationEndpoint(item.id!, {
        headers: { 'If-Match': item.concurrencyToken!, 'Idempotency-Key': keyFor(operation) },
      });
      clearKey(operation);
      notify('success', 'Request cancelled');
      await refresh();
    } catch (error) {
      clearKey(operation, error);
      if ((error as { response?: { status?: number } })?.response?.status === 412) await refresh();
      notify('error', 'Could not cancel request', messageForError(error));
    } finally {
      setBusy(false);
    }
  };
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      date !== initialDate ||
      outDate !== initialDate ||
      inTime !== '09:00:00' ||
      Boolean(outTime || reason) ||
      reasonType !== SeyalDomainEnumsRegularizationReasonType.ForgotToPunch,
    disabled: busy,
    onClose: () => setCreateOpen(false),
    active: createOpen,
  });
  return (
    <div className="space-y-5">
      <PageHeader
        title="My Regularization Requests"
        actions={
          <PageHeaderButton
            onClick={() => {
              const today = searchParams.get('date') || branchToday;
              setInitialDate(today);
              setDate(today);
              setOutDate(today);
              setInTime('09:00:00');
              setOutTime('');
              setReasonType(SeyalDomainEnumsRegularizationReasonType.ForgotToPunch);
              setReason('');
              setCreateOpen(true);
            }}
          >
            Request punch correction
          </PageHeaderButton>
        }
      />

      <Dialog open={createOpen} onOpenChange={handleOpenChange}>
        <DialogContent layout="two-column">
          <DialogHeader>
            <DialogTitle>Request a punch correction</DialogTitle>
            <DialogDescription>Enter the corrected punch details for review.</DialogDescription>
          </DialogHeader>
          <form onSubmit={submit} className="dialog-form">
            <DialogBody>
              <DialogGrid columns={2} className="gap-3">
                <div className="space-y-1">
                  <Label htmlFor="regularization-date">Date</Label>
                  <DatePicker
                    id="regularization-date"
                    value={date}
                    maxDate={branchToday}
                    minDate={dateOffset(branchToday, -2)}
                    clearable={false}
                    onChange={(value) => {
                      if (!value) return;
                      setDate(value);
                      if (outDate < value) setOutDate(value);
                    }}
                  />
                </div>
                <div className="space-y-1">
                  <Label htmlFor="regularization-checkin">Check in</Label>
                  <Input
                    id="regularization-checkin"
                    type="time"
                    step="1"
                    value={inTime}
                    onChange={(event) => setInTime(event.target.value)}
                    className="appearance-none bg-background [&::-webkit-calendar-picker-indicator]:hidden [&::-webkit-calendar-picker-indicator]:appearance-none"
                    required
                  />
                </div>
                <div className="space-y-1">
                  <Label htmlFor="regularization-checkout-date">Check out date (optional)</Label>
                  <DatePicker
                    id="regularization-checkout-date"
                    value={outDate}
                    disabled={!outTime}
                    clearable={false}
                    minDate={date}
                    maxDate={branchToday}
                    onChange={(value) => value && setOutDate(value)}
                  />
                </div>
                <div className="space-y-1">
                  <Label htmlFor="regularization-checkout">Check out (optional)</Label>
                  <Input
                    id="regularization-checkout"
                    type="time"
                    step="1"
                    value={outTime}
                    onChange={(event) => setOutTime(event.target.value)}
                    className="appearance-none bg-background [&::-webkit-calendar-picker-indicator]:hidden [&::-webkit-calendar-picker-indicator]:appearance-none"
                  />
                </div>
              </DialogGrid>
              <DialogGrid columns={2} className="gap-3">
                <div className="space-y-1">
                  <Label>Reason type</Label>
                  <Select
                    value={reasonType}
                    onValueChange={(value) => value && setReasonType(value)}
                  >
                    <SelectTrigger>
                      <SelectValue>
                        {reasonOptions.find((option) => option.value === reasonType)?.label}
                      </SelectValue>
                    </SelectTrigger>
                    <SelectContent>
                      {reasonOptions.map((option) => (
                        <SelectItem key={option.value} value={option.value}>
                          {option.label}
                        </SelectItem>
                      ))}
                    </SelectContent>
                  </Select>
                </div>
                <div className="space-y-1">
                  <Label htmlFor="regularization-reason">Reason</Label>
                  <Textarea
                    id="regularization-reason"
                    value={reason}
                    onChange={(event) => setReason(event.target.value)}
                    maxLength={2000}
                    required
                  />
                </div>
              </DialogGrid>
              <ApprovalPreviewPanel
                requestType={ApprovalRequestType.AttendanceRegularization}
                date={date}
                enabled={Boolean(date && profile?.employeeId)}
              />
            </DialogBody>
            <DialogFooter>
              <Button type="button" variant="outline" onClick={requestClose}>
                Cancel
              </Button>
              <Button type="submit" disabled={busy || !profile?.employeeId || !reason.trim()}>
                Submit request
              </Button>
            </DialogFooter>
          </form>
          {discardDialog}
        </DialogContent>
      </Dialog>

      <FilterBar>
        <FilterSearch
          value={searchInput}
          onValueChange={setSearchInput}
          placeholder="Employee name or code"
        />
        <SearchSelect
          value={branchId || null}
          onValueChange={(value) => state.setParam('branch', value)}
          loadOptions={loadBranchOptions}
          initialOption={
            branchId
              ? {
                  value: branchId,
                  label:
                    rows.find((row) => row.branchId === branchId)?.branchName || 'Selected branch',
                }
              : null
          }
          placeholder="All branches"
          defaultOption={{ value: null, label: 'All branches' }}
          triggerClassName="w-44"
        />
        <FilterSelect
          value={status}
          onValueChange={(value) => state.setParam('status', value)}
          placeholder="All statuses"
          options={[{ value: 'All', label: 'All statuses' }, ...statusOptions]}
          width="w-40"
        />
        <FilterSelect
          value={reasonTypeFilter || 'all'}
          onValueChange={(value) => state.setParam('reasonType', value)}
          placeholder="All reason types"
          options={[{ value: 'all', label: 'All reason types' }, ...reasonOptions]}
          width="w-48"
        />
        <FilterDateRange
          dateFrom={dateFrom}
          dateTo={dateTo}
          onChange={(from, to) => state.setParams({ dateFrom: from, dateTo: to })}
          placeholder="Request date range"
        />
      </FilterBar>
      <div className="overflow-x-auto rounded-xl border border-border bg-card shadow-xs">
        {query.isLoading ? (
          <div className="p-8 text-center text-sm text-muted-foreground">Loading requests…</div>
        ) : query.isError ? (
          <div className="p-8 text-center text-sm text-muted-foreground">
            Requests are unavailable. Check your access and try again.
          </div>
        ) : (
          <Table>
            <TableHeader className="bg-muted/40">
              <TableRow>
                <TableHead>
                  <SortableTableHead
                    field="date"
                    label="Date"
                    sortField={state.sortColumn}
                    sortDirection={state.sortDirection}
                    onSort={state.toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="checkIn"
                    label="Check in"
                    sortField={state.sortColumn}
                    sortDirection={state.sortDirection}
                    onSort={state.toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="checkOut"
                    label="Check out"
                    sortField={state.sortColumn}
                    sortDirection={state.sortDirection}
                    onSort={state.toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="reasonType"
                    label="Reason type"
                    sortField={state.sortColumn}
                    sortDirection={state.sortDirection}
                    onSort={state.toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="reason"
                    label="Reason"
                    sortField={state.sortColumn}
                    sortDirection={state.sortDirection}
                    onSort={state.toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="createdAt"
                    label="Submitted"
                    sortField={state.sortColumn}
                    sortDirection={state.sortDirection}
                    onSort={state.toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="status"
                    label="Status"
                    sortField={state.sortColumn}
                    sortDirection={state.sortDirection}
                    onSort={state.toggleSort}
                  />
                </TableHead>
                <TableHead>Actions</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {rows.length === 0 ? (
                <TableRow>
                  <TableCell colSpan={8} className="h-28 text-center text-muted-foreground">
                    No requests found.
                  </TableCell>
                </TableRow>
              ) : (
                rows.map((item) => (
                  <TableRow
                    key={item.id}
                    onActivate={
                      item.id
                        ? () => state.setParam('regularizationId', item.id!, false)
                        : undefined
                    }
                  >
                    <TableCell>{item.date}</TableCell>
                    <TableCell>{localTime(item.checkIn, item.timezone)}</TableCell>
                    <TableCell>{localTime(item.checkOut, item.timezone)}</TableCell>
                    <TableCell>
                      {reasonOptions.find((option) => option.value === item.reasonType)?.label ??
                        item.reasonType}
                    </TableCell>
                    <TableCell className="max-w-64 whitespace-normal">{item.reason}</TableCell>
                    <TableCell>
                      {item.createdAt ? new Date(item.createdAt).toLocaleString() : '-'}
                    </TableCell>
                    <TableCell>
                      {statusOptions.find((option) => option.value === item.status)?.label ??
                        item.status ??
                        '-'}
                    </TableCell>

                    <TableCell>
                      <div className="flex gap-1">
                        {item.status === 'Pending' && (
                          <TableActionButton
                            disabled={busy}
                            onClick={() => void cancel(item)}
                            label="Cancel"
                            tone="destructive"
                          >
                            <RotateCcw aria-hidden="true" />
                          </TableActionButton>
                        )}
                      </div>
                    </TableCell>
                  </TableRow>
                ))
              )}
            </TableBody>
          </Table>
        )}
        <GridifyPagination
          page={state.page}
          pageSize={state.pageSize}
          totalCount={query.data?.count ?? 0}
          onPageChange={state.setPage}
          onPageSizeChange={state.setPageSize}
        />
      </div>

      <Dialog
        open={Boolean(selectedId)}
        onOpenChange={(open) => !open && state.setParam('regularizationId', null, false)}
      >
        <DialogContent layout="wide">
          <DialogHeader>
            <DialogTitle>Regularization details</DialogTitle>
            <DialogDescription>Request details and approval history.</DialogDescription>
          </DialogHeader>
          <DialogBody>
            {detail.isPending ? (
              <p className="text-sm text-muted-foreground">Loading request details…</p>
            ) : detail.isError ? (
              <div className="text-sm text-destructive">
                <p>{messageForError(detail.error)}</p>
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
              <div className="space-y-5">
                <dl className="grid grid-cols-[minmax(7rem,auto)_1fr] gap-x-4 gap-y-3 text-sm">
                  <dt className="text-muted-foreground">Date</dt>
                  <dd>{detail.data.date || '-'}</dd>
                  <dt className="text-muted-foreground">Check in</dt>
                  <dd>{localTime(detail.data.checkIn, detail.data.timezone)}</dd>
                  <dt className="text-muted-foreground">Check out</dt>
                  <dd>{localTime(detail.data.checkOut, detail.data.timezone)}</dd>
                  <dt className="text-muted-foreground">Reason type</dt>
                  <dd>
                    {reasonOptions.find((option) => option.value === detail.data.reasonType)
                      ?.label ??
                      detail.data.reasonType ??
                      '-'}
                  </dd>
                  <dt className="text-muted-foreground">Status</dt>
                  <dd>
                    {statusOptions.find((option) => option.value === detail.data.status)?.label ??
                      detail.data.status ??
                      '-'}
                  </dd>
                  <dt className="text-muted-foreground">Submitted</dt>
                  <dd>
                    {detail.data.createdAt ? new Date(detail.data.createdAt).toLocaleString() : '-'}
                  </dd>
                  {detail.data.approvedAt && (
                    <>
                      <dt className="text-muted-foreground">Approved</dt>
                      <dd>{new Date(detail.data.approvedAt).toLocaleString()}</dd>
                    </>
                  )}
                  {detail.data.rejectedAt && (
                    <>
                      <dt className="text-muted-foreground">Rejected</dt>
                      <dd>{new Date(detail.data.rejectedAt).toLocaleString()}</dd>
                    </>
                  )}
                  {detail.data.cancelledAt && (
                    <>
                      <dt className="text-muted-foreground">Cancelled</dt>
                      <dd>{new Date(detail.data.cancelledAt).toLocaleString()}</dd>
                    </>
                  )}
                </dl>
                <section className="space-y-2 text-sm">
                  <h3 className="font-medium">Reason</h3>
                  <p className="rounded-lg bg-muted p-3 whitespace-pre-wrap">
                    {detail.data.reason || 'No reason provided.'}
                  </p>
                  {detail.data.rejectedReason && (
                    <p className="whitespace-pre-wrap text-destructive">
                      Review note: {detail.data.rejectedReason}
                    </p>
                  )}
                </section>
                <section className="space-y-2">
                  <h3 className="text-sm font-medium">Approval history</h3>
                  <ApprovalHistory
                    rounds={detail.data.approvalRounds}
                    steps={detail.data.approvalSteps}
                  />
                </section>
              </div>
            ) : null}
          </DialogBody>
        </DialogContent>
      </Dialog>
    </div>
  );
};
