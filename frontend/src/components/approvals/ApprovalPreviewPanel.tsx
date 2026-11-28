import { useQuery } from '@tanstack/react-query';
import { seyalFeaturesApprovalsGetApproversPreviewEndpoint } from '@/api/endpoints/approvals/approvals';
import type { SeyalDomainEntitiesApprovalsApprovalRequestType } from '@/api/models/seyalDomainEntitiesApprovalsApprovalRequestType';

interface ApprovalPreviewPanelProps {
  requestType: SeyalDomainEntitiesApprovalsApprovalRequestType;
  date?: string;
  startDate?: string;
  endDate?: string;
  isHalfDay?: boolean;
  enabled: boolean;
}

export function ApprovalPreviewPanel({
  requestType,
  date,
  startDate,
  endDate,
  isHalfDay = false,
  enabled,
}: ApprovalPreviewPanelProps) {
  const params = {
    requestType,
    date: date || null,
    startDate: startDate || null,
    endDate: endDate || null,
    isHalfDay,
  };
  const preview = useQuery({
    queryKey: ['/api/v1/approvals/preview', params],
    queryFn: () => seyalFeaturesApprovalsGetApproversPreviewEndpoint(params),
    enabled,
  });

  if (!enabled) return null;

  return (
    <section className="space-y-2 rounded-lg border bg-muted/20 p-3 text-sm" aria-live="polite">
      <h3 className="font-medium">Who will review this?</h3>
      {preview.isLoading || preview.isFetching ? (
        <p className="text-muted-foreground">Checking approvers…</p>
      ) : preview.isError ? (
        <p className="text-destructive">Could not load approvers.</p>
      ) : preview.data ? (
        <>
          <p className="text-muted-foreground">
            {preview.data.willAutoApprove
              ? 'This request will be approved automatically.'
              : preview.data.approvalRequired
                ? 'This request requires approval.'
                : 'No approval is required.'}
          </p>
          {preview.data.errors?.length ? (
            <ul className="list-disc space-y-1 pl-5 text-destructive">
              {preview.data.errors.map((error) => (
                <li key={error}>{error}</li>
              ))}
            </ul>
          ) : null}
          {preview.data.approvers?.length ? (
            <ol className="space-y-1">
              {preview.data.approvers.map((approver) => (
                <li key={approver.employeeId}>
                  <span className="font-medium">{approver.name}</span>
                  {approver.designationTitle ? (
                    <span className="text-muted-foreground"> · {approver.designationTitle}</span>
                  ) : null}
                  {approver.inclusionReasons ? (
                    <p className="text-xs text-muted-foreground">{approver.inclusionReasons}</p>
                  ) : null}
                </li>
              ))}
            </ol>
          ) : null}
        </>
      ) : null}
    </section>
  );
}
