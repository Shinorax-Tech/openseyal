import {
  useSeyalFeaturesAttendanceWfhGetMyWfhRequestEndpoint,
  useSeyalFeaturesAttendanceWfhGetWfhRequestEndpoint,
} from '@/api/endpoints/attendance-wfh/attendance-wfh';
import { ApprovalHistory } from '@/components/approvals/ApprovalHistory';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { Sheet, SheetContent, SheetBody, SheetHeader, SheetTitle } from '@/components/ui/sheet';
import { getEnumLabel } from '@/schema';
import { getErrorMessage } from '@/lib/errorUtils';

interface WfhRequestDetailSheetProps {
  requestId: string | null;
  ownRequest?: boolean;
  onOpenChange: (open: boolean) => void;
}

export function WfhRequestDetailSheet({
  requestId,
  ownRequest = false,
  onOpenChange,
}: WfhRequestDetailSheetProps) {
  const mine = useSeyalFeaturesAttendanceWfhGetMyWfhRequestEndpoint(requestId || '', {
    query: { enabled: Boolean(requestId) && ownRequest },
  });
  const team = useSeyalFeaturesAttendanceWfhGetWfhRequestEndpoint(requestId || '', {
    query: { enabled: Boolean(requestId) && !ownRequest },
  });
  const { data, isLoading, isError, error, refetch } = ownRequest ? mine : team;
  const fields = data
    ? [
        [
          'Dates',
          data.startDate === data.endDate ? data.startDate : `${data.startDate} – ${data.endDate}`,
        ],
        ['Days', `${data.totalDays ?? '-'}${data.isHalfDay ? ' (half day)' : ''}`],
        ['Status', getEnumLabel('WfhRequests', 'status', data.status ?? '')],
        ['Branch', data.branchName || '-'],
        ['Department', data.departmentName || '-'],
        ['Approved by', data.approvedByName],
        ['Approved at', data.approvedAt && new Date(data.approvedAt).toLocaleString()],
        ['Rejected at', data.rejectedAt && new Date(data.rejectedAt).toLocaleString()],
        ['Cancelled at', data.cancelledAt && new Date(data.cancelledAt).toLocaleString()],
      ]
    : [];

  return (
    <Sheet open={Boolean(requestId)} onOpenChange={onOpenChange}>
      <SheetContent>
        <SheetHeader>
          <SheetTitle>WFH request details</SheetTitle>
        </SheetHeader>
        <SheetBody>
          {isLoading && (
            <p role="status" className="text-muted-foreground">
              Loading request…
            </p>
          )}
          {isError && (
            <NetworkUnavailable
              title="Could not load request"
              description={getErrorMessage(
                error,
                'This request may be unavailable or you may not have access.',
              )}
              onRetry={() => refetch()}
            />
          )}
          {data && !isError && (
            <div className="space-y-6">
              <div>
                <EntityLink
                  type="employee"
                  id={data.employeeId}
                  label={data.employeeName || 'Employee'}
                  avatarUrl={data.employeeProfileImageUrl ?? null}
                />
                <p className="text-sm text-muted-foreground">{data.employeeCode}</p>
              </div>
              <dl className="divide-y divide-border text-sm">
                {fields.map(
                  ([label, value]) =>
                    value && (
                      <div key={label} className="grid grid-cols-2 gap-4 py-3">
                        <dt className="text-muted-foreground">{label}</dt>
                        <dd className="text-right">{value}</dd>
                      </div>
                    ),
                )}
              </dl>
              <section className="space-y-2">
                <h3 className="font-medium">Reason</h3>
                <p className="text-sm wrap-break-word whitespace-pre-wrap">
                  {data.reason || 'No reason provided.'}
                </p>
              </section>
              {data.rejectedReason && (
                <section className="space-y-2">
                  <h3 className="font-medium">Rejection reason</h3>
                  <p className="text-sm wrap-break-word whitespace-pre-wrap">
                    {data.rejectedReason}
                  </p>
                </section>
              )}
              <section className="space-y-2">
                <h3 className="font-medium">Approval history</h3>
                <ApprovalHistory rounds={data.approvalRounds} steps={data.approvalSteps} />
              </section>
            </div>
          )}
        </SheetBody>
      </SheetContent>
    </Sheet>
  );
}
