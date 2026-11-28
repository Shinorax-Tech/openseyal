import { useEffect, useRef, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  useSeyalFeaturesApprovalsGetApprovalDetailEndpoint,
  getSeyalFeaturesApprovalsGetApprovalDetailEndpointQueryKey,
} from '@/api/endpoints/approvals/approvals';
import type { SeyalFeaturesApprovalsApprovalDetailResponse as Detail } from '@/api/models';
import { ApprovalEvidence } from './ApprovalEvidence';
import { ApprovalHistory } from './ApprovalHistory';
import { ApprovalDecisionDialog, type ApprovalAction } from './ApprovalDecisionDialog';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { DetailField } from '@/components/entity-inspector/InspectorShared';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { ArrowLeft, X } from '@/components/ui/icons';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import { formatCurrency } from '@/lib/formatCurrency';
import { toast } from '@/components/ui/toast';
import { getEnumLabel } from '@/schema';
import { getErrorMessage } from '@/lib/errorUtils';
import { invalidateApprovalDecision, invalidateApprovalQueries } from '@/lib/approvalQueries';

export function ApprovalReviewPanel({
  approvalId,
  onClose,
  onSelect,
}: {
  approvalId: string;
  onClose: () => void;
  onSelect: (id: string) => void;
}) {
  const client = useQueryClient();
  const validId = /^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/i.test(approvalId);
  const query = useSeyalFeaturesApprovalsGetApprovalDetailEndpoint(approvalId, {
    query: { enabled: validId, retry: false, staleTime: 0 },
  });
  const [task, setTask] = useState<{ detail: Detail; action: ApprovalAction } | null>(null);
  const heading = useRef<HTMLHeadingElement>(null);
  useEffect(() => {
    heading.current?.focus();
  }, []);
  const detail = query.data;
  const currency =
    detail?.evidence?.kind === 'ReimbursementClaim' ? detail.evidence.request.currency : undefined;
  const actionable =
    detail?.isCurrent && detail.roundStatus === 'Pending' && !query.isFetching && !query.isError;
  const success = (result: Detail) => {
    client.setQueryData(
      getSeyalFeaturesApprovalsGetApprovalDetailEndpointQueryKey(approvalId),
      result,
    );
    setTask(null);
    toast.add({
      title:
        result.roundStatus === 'Pending'
          ? 'Your approval was recorded'
          : result.roundStatus === 'Approved'
            ? 'Request approved'
            : 'Request rejected',
      description:
        result.roundStatus === 'Pending' ? 'Other approvals are still pending.' : undefined,
      type: 'success',
    });
    void invalidateApprovalDecision(client, result.requestType);
  };
  return (
    <section
      aria-labelledby="approval-review-title"
      className="flex max-h-[calc(100dvh-12rem)] min-w-0 flex-col overflow-hidden rounded-xl border bg-card lg:sticky lg:top-4 lg:max-h-[calc(100dvh-8rem)]"
    >
      <header className="flex items-center gap-2 border-b p-4">
        <Button variant="ghost" size="icon-sm" onClick={onClose} aria-label="Back to inbox">
          <ArrowLeft />
        </Button>
        <h2
          id="approval-review-title"
          ref={heading}
          tabIndex={-1}
          className="flex-1 font-semibold outline-none"
        >
          Request review
        </h2>
        <Button variant="ghost" size="icon-sm" onClick={onClose} aria-label="Close request">
          <X />
        </Button>
      </header>
      {!validId ? (
        <p role="alert" className="p-6">
          This approval link is invalid.
        </p>
      ) : query.isPending ? (
        <p role="status" className="p-6 text-muted-foreground">
          Loading request…
        </p>
      ) : query.isError ? (
        <NetworkUnavailable
          title="Request unavailable"
          description={getErrorMessage(
            query.error,
            'This request may no longer be available or you may not have access.',
          )}
          onRetry={() => void query.refetch()}
        />
      ) : (
        detail && (
          <>
            <div className="min-h-0 flex-1 space-y-6 overflow-y-auto p-5">
              <div className="space-y-2">
                <div className="flex flex-wrap items-center gap-2">
                  <Badge variant="secondary">
                    {getEnumLabel('Approvals', 'requestType', detail.requestType || '')}
                  </Badge>
                  <Badge variant="outline">
                    {getEnumLabel('Approvals', 'purpose', detail.purpose || '')}
                  </Badge>
                  <Badge>
                    {getEnumLabel('Approvals', 'roundStatus', detail.roundStatus || '')}
                  </Badge>
                </div>
                <EntityLink
                  type="employee"
                  id={detail.employeeId}
                  label={detail.employeeName}
                  avatarUrl={detail.evidence?.request.employeeProfileImageUrl}
                />
                <p className="text-xs text-muted-foreground">
                  {[detail.employeeCode, detail.branchName, detail.departmentName]
                    .filter(Boolean)
                    .join(' · ')}
                </p>
                <p className="text-xs text-muted-foreground">
                  Round {detail.roundNumber} · Submitted{' '}
                  {detail.createdAt ? new Date(detail.createdAt).toLocaleString() : '-'}
                </p>
              </div>
              {!detail.isCurrent && (
                <div className="space-y-2 rounded-lg bg-muted p-3 text-sm">
                  <p>This is a previous review round.</p>
                  {detail.currentApprovalId && detail.currentApprovalId !== approvalId && (
                    <Button
                      variant="outline"
                      size="sm"
                      onClick={() => onSelect(detail.currentApprovalId!)}
                    >
                      View current review
                    </Button>
                  )}
                </div>
              )}
              {detail.myApprovalStepStatus && (
                <p className="text-sm">
                  Your review:{' '}
                  {getEnumLabel('Approvals', 'myApprovalStepStatus', detail.myApprovalStepStatus)}
                </p>
              )}
              <section className="space-y-3">
                <h3 className="font-medium">Request details</h3>
                {detail.evidence ? (
                  <ApprovalEvidence evidence={detail.evidence} />
                ) : (
                  <p className="text-sm text-muted-foreground">Request details are unavailable.</p>
                )}
              </section>
              {detail.terms &&
                (detail.terms.approvedAmount != null ||
                  detail.terms.approvedLastWorkingDay ||
                  detail.terms.waiveNoticeShortfall != null) && (
                  <section className="space-y-3">
                    <h3 className="font-medium">
                      {detail.terms.fixed ? 'Agreed terms' : 'Proposed terms'}
                    </h3>
                    <dl className="grid gap-4 sm:grid-cols-2">
                      {detail.terms.approvedAmount != null && (
                        <DetailField label="Approved amount">
                          {formatCurrency(detail.terms.approvedAmount, currency)}
                        </DetailField>
                      )}
                      {detail.terms.approvedLastWorkingDay && (
                        <DetailField label="Last working day">
                          {detail.terms.approvedLastWorkingDay}
                        </DetailField>
                      )}
                      {detail.terms.waiveNoticeShortfall != null && (
                        <DetailField label="Notice shortfall waived">
                          {detail.terms.waiveNoticeShortfall ? 'Yes' : 'No'}
                        </DetailField>
                      )}
                    </dl>
                  </section>
                )}
              <section className="space-y-3">
                <h3 className="font-medium">Approval history</h3>
                <ApprovalHistory
                  rounds={detail.approvalRounds}
                  steps={detail.approvalSteps}
                  currency={currency}
                />
              </section>
            </div>
            <footer className="sticky bottom-0 flex flex-wrap gap-2 border-t bg-card p-4">
              {detail.canApprove && (
                <Button
                  mutation
                  disabled={!actionable || !detail.myApprovalStepConcurrencyToken}
                  onClick={() =>
                    setTask({ detail, action: { decision: 'Approve', override: false } })
                  }
                >
                  Approve
                </Button>
              )}
              {detail.canReject && (
                <Button
                  mutation
                  variant="destructive"
                  disabled={!actionable || !detail.myApprovalStepConcurrencyToken}
                  onClick={() =>
                    setTask({ detail, action: { decision: 'Reject', override: false } })
                  }
                >
                  Reject
                </Button>
              )}
              {detail.canOverride && (
                <Button
                  mutation
                  variant="outline"
                  disabled={!actionable || !detail.concurrencyToken}
                  onClick={() =>
                    setTask({ detail, action: { decision: 'Approve', override: true } })
                  }
                >
                  Override decision
                </Button>
              )}
              {!(detail.canApprove || detail.canReject || detail.canOverride) && (
                <p className="text-sm text-muted-foreground">No decision is needed from you.</p>
              )}
            </footer>
          </>
        )
      )}
      {task && (
        <ApprovalDecisionDialog
          detail={task.detail}
          action={task.action}
          onClose={() => setTask(null)}
          onSuccess={success}
          onStale={() => {
            void invalidateApprovalQueries(client);
          }}
        />
      )}
    </section>
  );
}
