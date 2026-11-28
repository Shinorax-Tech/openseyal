import { usePermissions } from '@/hooks/usePermissions';
import { StatutoryRefusal } from '@/components/leaves/earned/StatutoryRefusal';
import { useSeyalFeaturesLeaveManagementRequestsGetRequestEndpoint } from '@/api/endpoints/leave-management/leave-management';
import { useSeyalFeaturesFilesAttachmentsGetFileDownloadUrlEndpoint } from '@/api/endpoints/file-management/file-management';
import { ApprovalHistory } from '@/components/approvals/ApprovalHistory';
import { leaveDate } from '@/components/leaves/leaveUtils';
import { getEnumLabel } from '@/schema';
import { DetailField, InspectorSection, QueryContent } from './InspectorShared';
import { EntityLink } from './EntityLink';

export function LeaveRequestInspector({ id }: { id: string }) {
  const query = useSeyalFeaturesLeaveManagementRequestsGetRequestEndpoint(id, {
    query: { retry: false },
  });
  const request = query.data;
  const { check } = usePermissions();
  return (
    <div className="min-h-0 flex-1 overflow-y-auto p-6">
      <QueryContent query={query}>
        {request && (
          <div className="space-y-5">
            <InspectorSection title="Leave request">
              <dl className="grid grid-cols-2 gap-5">
                <DetailField label="Employee">
                  <EntityLink
                    type="employee"
                    id={request.employeeId}
                    label={request.employeeName}
                    code={request.employeeCode}
                    avatarUrl={request.employeeProfileImageUrl ?? null}
                  />
                </DetailField>
                <DetailField label="Status">
                  {getEnumLabel('LeaveRequests', 'status', request.status ?? '')}
                </DetailField>
                <DetailField label="Leave type">
                  {getEnumLabel('LeaveRequests', 'type', request.type ?? '')}
                </DetailField>
                <DetailField label="Days">{request.totalDays}</DetailField>
                <DetailField label="From">{leaveDate(request.startDate)}</DetailField>
                <DetailField label="To">{leaveDate(request.endDate)}</DetailField>
                <DetailField label="Branch">
                  <EntityLink type="branch" id={request.branchId} label={request.branchName} />
                </DetailField>
                <DetailField label="Department">
                  <EntityLink
                    type="department"
                    id={request.departmentId}
                    label={request.departmentName}
                  />
                </DetailField>
                <DetailField label="Reason">{request.reason}</DetailField>
                {request.rejectedReason && (
                  <DetailField label="Rejection reason">{request.rejectedReason}</DetailField>
                )}
                {request.proofId && (
                  <DetailField label="Proof">
                    <ProofLink id={request.proofId} name={request.proofFileName} />
                  </DetailField>
                )}
              </dl>
              {request.type === 'Earned' &&
                request.status === 'Rejected' &&
                check('leaves.manage', {
                  branchId: request.branchId,
                  departmentId: request.departmentId,
                }).allowed && (
                  <div className="mt-4">
                    <StatutoryRefusal
                      id={id}
                      request={request}
                      refreshing={query.isFetching}
                      reload={() => {
                        void query.refetch();
                      }}
                    />
                  </div>
                )}
            </InspectorSection>
            <InspectorSection title="Approval history">
              <ApprovalHistory rounds={request.approvalRounds} steps={request.approvalSteps} />
            </InspectorSection>
          </div>
        )}
      </QueryContent>
    </div>
  );
}

function ProofLink({ id, name }: { id: string; name?: string | null }) {
  const query = useSeyalFeaturesFilesAttachmentsGetFileDownloadUrlEndpoint(id, {
    query: { retry: false },
  });
  if (!query.data?.url)
    return <span>{query.isError ? 'Proof unavailable' : 'Loading proof…'}</span>;
  return (
    <a href={query.data.url} target="_blank" rel="noreferrer" className="text-primary underline">
      {name || 'Open proof'}
    </a>
  );
}
