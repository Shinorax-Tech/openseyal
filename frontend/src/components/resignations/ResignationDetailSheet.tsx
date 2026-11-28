import {
  useSeyalFeaturesCoreHRResignationsGetMyResignationEndpoint,
  useSeyalFeaturesCoreHRResignationsGetResignationEndpoint,
} from '@/api/endpoints/resignations/resignations';
import type { SeyalFeaturesCoreHRResignationsResignationResponse } from '@/api/models';
import { ApprovalHistory } from '@/components/approvals/ApprovalHistory';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import { DetailField } from '@/components/entity-inspector/InspectorShared';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import {
  Sheet,
  SheetContent,
  SheetBody,
  SheetFooter,
  SheetHeader,
  SheetTitle,
} from '@/components/ui/sheet';
import { getEnumLabel } from '@/schema';

type Resignation = SeyalFeaturesCoreHRResignationsResignationResponse;

interface ResignationDetailSheetProps {
  resignationId: string | null;
  ownRequest?: boolean;
  onOpenChange: (open: boolean) => void;
  onWithdraw?: (request: Resignation) => void;
  actionsDisabled?: boolean;
}

export function ResignationDetailSheet({
  resignationId,
  ownRequest = false,
  onOpenChange,
  onWithdraw,
  actionsDisabled,
}: ResignationDetailSheetProps) {
  const mine = useSeyalFeaturesCoreHRResignationsGetMyResignationEndpoint(resignationId || '', {
    query: { enabled: Boolean(resignationId) && ownRequest, staleTime: 0 },
  });
  const team = useSeyalFeaturesCoreHRResignationsGetResignationEndpoint(resignationId || '', {
    query: { enabled: Boolean(resignationId) && !ownRequest, staleTime: 0 },
  });
  const { data, isLoading, isFetching, isError, refetch } = ownRequest ? mine : team;
  const withdrawal = Boolean(
    data?.withdrawalRequestedAt ||
    data?.withdrawnAt ||
    data?.withdrawalReason ||
    data?.withdrawalRejectedReason ||
    data?.status === 'WithdrawalPending',
  );
  const reviewDates: [string, string | null | undefined][] = data
    ? [
        ['Submitted', data.createdAt],
        ['Approved', data.approvedAt],
        ['Rejected', data.rejectedAt],
      ]
    : [];
  const withdrawalDates: [string, string | null | undefined][] = data
    ? [
        ['Requested', data.withdrawalRequestedAt],
        ['Reviewed', data.withdrawalReviewedAt],
        ['Withdrawn', data.withdrawnAt],
      ]
    : [];

  return (
    <Sheet open={Boolean(resignationId)} onOpenChange={onOpenChange}>
      <SheetContent>
        <SheetHeader>
          <SheetTitle>Resignation details</SheetTitle>
        </SheetHeader>
        <SheetBody>
          {isLoading && (
            <p role="status" className="text-muted-foreground">
              Loading resignation…
            </p>
          )}
          {isError && (
            <NetworkUnavailable
              title="Could not load resignation"
              description="This request may be unavailable or you may not have access."
              onRetry={() => refetch()}
            />
          )}
          {data && !isError && (
            <div className="space-y-6">
              <div className="space-y-2">
                <p className="font-semibold">
                  <EntityLink
                    type="employee"
                    id={data.employeeId}
                    label={data.employeeName || 'Employee'}
                    avatarUrl={data.employeeProfileImageUrl ?? null}
                  />
                </p>
                {data.employeeCode && (
                  <p className="text-sm text-muted-foreground">{data.employeeCode}</p>
                )}
                <Badge
                  variant={
                    data.status === 'Rejected'
                      ? 'destructive'
                      : data.status === 'Approved'
                        ? 'default'
                        : 'secondary'
                  }
                >
                  {getEnumLabel('Resignations', 'status', data.status ?? '')}
                </Badge>
              </div>
              <dl className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <DetailField label="Branch">{data.branchName}</DetailField>
                <DetailField label="Department">{data.departmentName}</DetailField>
                <DetailField label="Notice date">{data.noticeDate}</DetailField>
                <DetailField label="Requested last working day">
                  {data.requestedLastWorkingDay}
                </DetailField>
                <DetailField label="Approved last working day">
                  {data.approvedLastWorkingDay}
                </DetailField>
                <DetailField label="Required notice">
                  {data.noticePeriodDaysRequired == null
                    ? '-'
                    : `${data.noticePeriodDaysRequired} days`}
                </DetailField>
                <DetailField label="Notice served">
                  {data.noticePeriodDaysServed == null
                    ? '-'
                    : `${data.noticePeriodDaysServed} days`}
                </DetailField>
                <DetailField label="Notice shortfall waived">
                  {data.waiveNoticeShortfall ? 'Yes' : 'No'}
                </DetailField>
              </dl>
              <section className="space-y-3">
                <h3 className="font-semibold">Request</h3>
                <dl className="space-y-4 whitespace-pre-wrap">
                  <DetailField label="Reason">{data.reason}</DetailField>
                  {data.employeeComments && (
                    <DetailField label="Employee comments">{data.employeeComments}</DetailField>
                  )}
                  {data.rejectedReason && (
                    <DetailField label="Rejection reason">{data.rejectedReason}</DetailField>
                  )}
                </dl>
                <dl className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                  {reviewDates.map(
                    ([label, value]) =>
                      value && (
                        <DetailField key={label} label={label}>
                          {new Date(value).toLocaleString()}
                        </DetailField>
                      ),
                  )}
                </dl>
              </section>
              {withdrawal && (
                <section className="space-y-3">
                  <h3 className="font-semibold">Withdrawal</h3>
                  {data.status === 'WithdrawalPending' && (
                    <p className="text-sm text-muted-foreground">
                      Withdrawal request awaiting review.
                    </p>
                  )}
                  <dl className="space-y-4 whitespace-pre-wrap">
                    {data.withdrawalReason && (
                      <DetailField label="Withdrawal reason">{data.withdrawalReason}</DetailField>
                    )}
                    {data.withdrawalRejectedReason && (
                      <DetailField label="Withdrawal rejection reason">
                        {data.withdrawalRejectedReason}
                      </DetailField>
                    )}
                  </dl>
                  <dl className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                    {withdrawalDates.map(
                      ([label, value]) =>
                        value && (
                          <DetailField key={label} label={label}>
                            {new Date(value).toLocaleString()}
                          </DetailField>
                        ),
                    )}
                  </dl>
                </section>
              )}
              <section className="space-y-3">
                <h3 className="font-semibold">Approval history</h3>
                <ApprovalHistory rounds={data.approvalRounds} steps={data.approvalSteps} />
              </section>
            </div>
          )}
        </SheetBody>
        {data &&
          !isError &&
          ownRequest &&
          onWithdraw &&
          (data.status === 'Pending' || data.status === 'Approved') && (
            <SheetFooter>
              <Button
                variant="outline"
                disabled={actionsDisabled || isFetching || !data.id}
                onClick={() => onWithdraw(data)}
              >
                {data.status === 'Approved' ? 'Request withdrawal' : 'Withdraw resignation'}
              </Button>
            </SheetFooter>
          )}
      </SheetContent>
    </Sheet>
  );
}
