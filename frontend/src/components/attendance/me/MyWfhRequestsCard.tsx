import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { TableActionButton } from '@/components/common/TableActionButton';
import { WfhRequestDetailSheet } from '@/components/attendance/WfhRequestDetailSheet';
import { useQueryClient } from '@tanstack/react-query';
import { invalidateWfhQueries } from '@/lib/attendanceQueries';
import React, { useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { format } from 'date-fns';
import { Home, Plus, RotateCcw } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import { Textarea } from '@/components/ui/textarea';
import { Checkbox } from '@/components/ui/checkbox';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { Label } from '@/components/ui/label';
import {
  DialogBody,
  DialogGrid,
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { ApprovalHistoryDisclosure } from '@/components/approvals/ApprovalHistoryDisclosure';
import { DatePicker } from '@/components/common/DatePicker';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { setConcurrencyToken } from '@/api/axios-client';
import {
  useSeyalFeaturesAttendanceWfhGetMyWfhBalanceEndpoint,
  useSeyalFeaturesAttendanceWfhListMyWfhRequestsEndpoint,
  useSeyalFeaturesAttendanceWfhCreateMyWfhRequestEndpoint,
  useSeyalFeaturesAttendanceWfhCancelMyWfhRequestEndpoint,
} from '@/api/endpoints/attendance-wfh/attendance-wfh';
import { useSeyalFeaturesAttendanceSessionsGetTodayAttendanceEndpoint } from '@/api/endpoints/attendance-shifts/attendance-shifts';
import type { SeyalFeaturesAttendanceWfhWfhRequestResponse } from '@/api/models/seyalFeaturesAttendanceWfhWfhRequestResponse';
import { getEnumLabel } from '@/schema';
import { MetricStrip } from '@/components/common/MetricStrip';
import { ApprovalPreviewPanel } from '@/components/approvals/ApprovalPreviewPanel';
import { SeyalDomainEntitiesApprovalsApprovalRequestType as ApprovalRequestType } from '@/api/models';
import { useSeyalFeaturesIdentityProfileGetMeEndpoint } from '@/api/endpoints/identity-access/identity-access';

const today = () => format(new Date(), 'yyyy-MM-dd');

export const MyWfhRequestsCard: React.FC = () => {
  const queryClient = useQueryClient();
  const { data: profile } = useSeyalFeaturesIdentityProfileGetMeEndpoint();
  const earliestStart =
    profile?.joinedAt && profile.joinedAt > today() ? profile.joinedAt : today();
  const [searchParams, setSearchParams] = useSearchParams();
  const page = Math.max(1, Number(searchParams.get('wfhPage') || '1'));
  const pageSize = Math.max(1, Number(searchParams.get('wfhPageSize') || '10'));
  const { data: balance, isLoading: balanceLoading } =
    useSeyalFeaturesAttendanceWfhGetMyWfhBalanceEndpoint();
  const { data: todayAttendance } = useSeyalFeaturesAttendanceSessionsGetTodayAttendanceEndpoint();
  const { data: requests, isLoading: requestsLoading } =
    useSeyalFeaturesAttendanceWfhListMyWfhRequestsEndpoint({
      page,
      pageSize,
      orderBy: 'startDate desc',
      actionableOnly: false,
    });
  const createRequest = useSeyalFeaturesAttendanceWfhCreateMyWfhRequestEndpoint();
  const cancelRequest = useSeyalFeaturesAttendanceWfhCancelMyWfhRequestEndpoint();
  const [dialogOpen, setDialogOpen] = useState(false);
  const [cancelTarget, setCancelTarget] =
    useState<SeyalFeaturesAttendanceWfhWfhRequestResponse | null>(null);
  const [initialDate, setInitialDate] = useState('');
  const [startDate, setStartDate] = useState(today());
  const [endDate, setEndDate] = useState(today());
  const [isHalfDay, setIsHalfDay] = useState(false);
  const [reason, setReason] = useState('');

  const resetRequestForm = () => {
    setInitialDate(earliestStart);
    setStartDate(earliestStart);
    setEndDate(earliestStart);
    setIsHalfDay(false);
    setReason('');
  };
  const changeDialogOpen = (open: boolean) => {
    if (!open) resetRequestForm();
    setDialogOpen(open);
  };
  const hasDateRangeError = Boolean(startDate && endDate && endDate < startDate);
  const beforeJoining = Boolean(profile?.joinedAt && startDate && startDate < profile.joinedAt);

  const submit = async () => {
    if (hasDateRangeError || beforeJoining) return;
    try {
      const created = await createRequest.mutateAsync({
        data: { startDate, endDate, isHalfDay, reason: reason.trim() },
      });
      await invalidateWfhQueries(queryClient);
      changeDialogOpen(false);
      toast.add({
        title: 'Request submitted',
        description:
          created.status === 'Approved'
            ? 'Your WFH request was approved.'
            : 'Your WFH request is waiting for approval.',
        type: 'success',
      });
    } catch (error) {
      toast.add({
        title: 'Could not submit request',
        description: getErrorMessage(error, 'Please check the dates and try again.'),
        type: 'error',
      });
    }
  };

  const cancel = async () => {
    if (!cancelTarget?.id || !cancelTarget.concurrencyToken) {
      toast.add({
        title: 'Could not cancel request',
        description: 'Please try again.',
        type: 'error',
      });
      return;
    }
    setConcurrencyToken(cancelTarget.id, cancelTarget.concurrencyToken);
    try {
      await cancelRequest.mutateAsync({ id: cancelTarget.id, data: {} });
      await invalidateWfhQueries(queryClient);
      setCancelTarget(null);
      toast.add({
        title: 'Request cancelled',
        description: 'Your WFH request was cancelled.',
        type: 'success',
      });
    } catch (error) {
      toast.add({
        title: 'Could not cancel request',
        description: getErrorMessage(error),
        type: 'error',
      });
    }
  };

  const rows = requests?.data ?? [];
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      Boolean(reason.trim() || isHalfDay) || startDate !== initialDate || endDate !== initialDate,
    disabled: createRequest.isPending,
    onClose: () => changeDialogOpen(false),
    active: dialogOpen,
  });
  return (
    <section className="space-y-5">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="flex items-start gap-3">
          <div className="flex h-10 w-10 items-center justify-center rounded-xl border border-info/20 bg-info-soft text-info">
            <Home className="h-5 w-5" />
          </div>
          <div>
            <h2 className="font-semibold text-foreground">Work from home</h2>
          </div>
        </div>
        <Button
          onClick={() => {
            resetRequestForm();
            setDialogOpen(true);
          }}
        >
          <Plus className="mr-2 h-4 w-4" />
          Request WFH
        </Button>
      </div>
      <MetricStrip
        items={[
          {
            label: 'Available',
            value: balanceLoading ? '-' : `${balance?.availableDays ?? 0} days`,
          },
          { label: 'Used', value: `${balance?.usedDays ?? 0} days` },
          { label: 'Pending', value: `${balance?.pendingDays ?? 0} days` },
          {
            label: 'Period',
            value:
              balance?.periodStart && balance.periodEnd
                ? `${balance.periodStart} – ${balance.periodEnd}`
                : 'No active policy',
          },
        ]}
      />
      <div className="overflow-x-auto border-y border-border">
        <Table className="min-w-[620px]">
          <TableHeader>
            <TableRow>
              <TableHead>Dates</TableHead>
              <TableHead>Days</TableHead>
              <TableHead>Reason</TableHead>
              <TableHead>Status</TableHead>
              <TableHead>Action</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {requestsLoading ? (
              <TableRow>
                <TableCell className="py-4 text-muted-foreground" colSpan={5}>
                  Loading requests…
                </TableCell>
              </TableRow>
            ) : rows.length === 0 ? (
              <TableRow>
                <TableCell className="py-4 text-muted-foreground" colSpan={5}>
                  No WFH requests yet.
                </TableCell>
              </TableRow>
            ) : (
              rows.map((request) => {
                const cancellable =
                  (request.status === 'Pending' || request.status === 'Approved') &&
                  Boolean(request.startDate && request.startDate >= today()) &&
                  !(request.startDate === today() && (todayAttendance?.sessions?.length ?? 0) > 0);
                return (
                  <TableRow
                    key={request.id}
                    onActivate={
                      request.id
                        ? () =>
                            setSearchParams((previous) => {
                              const next = new URLSearchParams(previous);
                              next.set('myWfhRequest', request.id!);
                              return next;
                            })
                        : undefined
                    }
                  >
                    <TableCell>
                      {request.startDate === request.endDate
                        ? request.startDate
                        : `${request.startDate} – ${request.endDate}`}
                    </TableCell>
                    <TableCell>
                      {request.totalDays}
                      {request.isHalfDay ? ' (half day)' : ''}
                    </TableCell>
                    <TableCell className="max-w-56 truncate" title={request.reason}>
                      {request.reason}
                    </TableCell>
                    <TableCell>
                      <span
                        className={
                          request.status === 'Approved'
                            ? 'text-sm font-medium text-success'
                            : 'text-sm text-muted-foreground'
                        }
                      >
                        {getEnumLabel('WfhRequests', 'status', request.status ?? '')}
                      </span>
                      {request.rejectedReason && (
                        <p className="mt-1 text-xs text-destructive">{request.rejectedReason}</p>
                      )}
                      <ApprovalHistoryDisclosure
                        rounds={request.approvalRounds}
                        steps={request.approvalSteps}
                      />
                    </TableCell>
                    <TableCell className="space-x-1 text-right">
                      {cancellable && (
                        <TableActionButton
                          onClick={() => setCancelTarget(request)}
                          label="Cancel"
                          tone="destructive"
                        >
                          <RotateCcw aria-hidden="true" />
                        </TableActionButton>
                      )}
                    </TableCell>
                  </TableRow>
                );
              })
            )}
          </TableBody>
        </Table>
        {requests && (
          <GridifyPagination
            page={page}
            pageSize={pageSize}
            totalCount={requests.count ?? 0}
            onPageChange={(nextPage) =>
              setSearchParams(
                (previous) => {
                  const next = new URLSearchParams(previous);
                  next.set('wfhPage', String(nextPage));
                  return next;
                },
                { replace: true },
              )
            }
            onPageSizeChange={(nextPageSize) => {
              setSearchParams(
                (previous) => {
                  const next = new URLSearchParams(previous);
                  next.set('wfhPageSize', String(nextPageSize));
                  next.set('wfhPage', '1');
                  return next;
                },
                { replace: true },
              );
            }}
          />
        )}
      </div>
      <WfhRequestDetailSheet
        requestId={searchParams.get('myWfhRequest')}
        ownRequest
        onOpenChange={(open) => {
          if (!open)
            setSearchParams((previous) => {
              const next = new URLSearchParams(previous);
              next.delete('myWfhRequest');
              return next;
            });
        }}
      />
      <Dialog open={dialogOpen} onOpenChange={handleOpenChange}>
        <DialogContent layout="one-column">
          <DialogHeader>
            <DialogTitle>Request work from home</DialogTitle>
          </DialogHeader>
          <DialogBody>
            <DialogGrid columns={2} className="gap-4 py-2">
              <div className="grid gap-1.5 text-sm">
                <Label htmlFor="wfh-start-date">Start date</Label>
                <DatePicker
                  id="wfh-start-date"
                  value={startDate}
                  minDate={earliestStart}
                  onChange={(value) => {
                    if (!value) return;
                    setStartDate(value);
                    if (endDate < value) setEndDate(value);
                    setIsHalfDay(false);
                  }}
                  clearable={false}
                />
              </div>
              <div className="grid gap-1.5 text-sm">
                <Label htmlFor="wfh-end-date">End date</Label>
                <DatePicker
                  id="wfh-end-date"
                  value={endDate}
                  minDate={startDate > earliestStart ? startDate : earliestStart}
                  onChange={(event) => {
                    if (!event) return;
                    setEndDate(event);
                    if (event !== startDate) setIsHalfDay(false);
                  }}
                  clearable={false}
                />
              </div>
            </DialogGrid>
            {hasDateRangeError && (
              <p role="alert" className="text-sm text-destructive">
                End date must be on or after the start date.
              </p>
            )}
            {beforeJoining && (
              <p role="alert" className="text-sm text-destructive">
                WFH must start on or after your joining date ({profile?.joinedAt}).
              </p>
            )}
            <label className="flex items-center gap-2 text-sm">
              <Checkbox
                checked={isHalfDay}
                disabled={startDate !== endDate}
                onCheckedChange={(checked) => setIsHalfDay(checked === true)}
              />
              Half day
            </label>
            <ApprovalPreviewPanel
              requestType={ApprovalRequestType.Wfh}
              startDate={startDate}
              endDate={endDate}
              isHalfDay={isHalfDay}
              enabled={
                dialogOpen && !hasDateRangeError && !beforeJoining && Boolean(startDate && endDate)
              }
            />
            <div className="grid gap-1.5 text-sm">
              <Label htmlFor="wfh-reason">Reason</Label>
              <Textarea
                id="wfh-reason"
                maxLength={1024}
                value={reason}
                onChange={(event) => setReason(event.target.value)}
                placeholder="Why are you requesting WFH?"
              />
            </div>
          </DialogBody>
          <DialogFooter>
            <Button variant="outline" onClick={requestClose}>
              Cancel
            </Button>
            <Button
              onClick={submit}
              disabled={
                createRequest.isPending ||
                !reason.trim() ||
                !startDate ||
                !endDate ||
                beforeJoining ||
                hasDateRangeError
              }
            >
              {createRequest.isPending ? 'Submitting…' : 'Submit request'}
            </Button>
          </DialogFooter>
          {discardDialog}
        </DialogContent>
      </Dialog>
      <ConfirmDialog
        open={Boolean(cancelTarget)}
        onOpenChange={(open) => {
          if (!open) setCancelTarget(null);
        }}
        title="Cancel WFH request?"
        description="The request will be cancelled."
        confirmLabel="Cancel request"
        isLoading={cancelRequest.isPending}
        onConfirm={cancel}
      />
    </section>
  );
};
