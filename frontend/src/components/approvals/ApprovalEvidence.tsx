import type { ReactNode } from 'react';
import type { SeyalFeaturesApprovalsApprovalEvidence as Evidence } from '@/api/models';
import { useSeyalFeaturesFilesAttachmentsGetFileDownloadUrlEndpoint } from '@/api/endpoints/file-management/file-management';
import { DetailField } from '@/components/entity-inspector/InspectorShared';
import { formatCurrency } from '@/lib/formatCurrency';
import { getEnumLabel } from '@/schema';

export function ApprovalProof({ id, name }: { id: string; name?: string | null }) {
  const query = useSeyalFeaturesFilesAttachmentsGetFileDownloadUrlEndpoint(id, {
    query: { retry: false },
  });
  return (
    <DetailField label="Proof">
      {query.data?.url ? (
        <a
          className="text-primary underline"
          href={query.data.url}
          target="_blank"
          rel="noreferrer"
        >
          {name || 'Open proof'}
        </a>
      ) : query.isError ? (
        <button className="text-primary underline" onClick={() => void query.refetch()}>
          Proof unavailable · Retry
        </button>
      ) : (
        'Loading proof…'
      )}
    </DetailField>
  );
}

function stamp(value?: string | null, timezone?: string) {
  return value ? new Date(value).toLocaleString(undefined, { timeZone: timezone }) : '-';
}

export function ApprovalEvidence({ evidence }: { evidence: Evidence }) {
  let fields: [string, ReactNode][];
  let proof: ReactNode;
  switch (evidence.kind) {
    case 'Leave': {
      const r = evidence.request;
      fields = [
        ['Leave type', getEnumLabel('LeaveRequests', 'type', r.type || '')],
        ['From', r.startDate],
        ['To', r.endDate],
        ['Days', r.totalDays],
        ['Partial start', r.partialStartAt && stamp(r.partialStartAt)],
        ['Partial end', r.partialEndAt && stamp(r.partialEndAt)],
        ['Reason', r.reason],
        ['Rejection reason', r.rejectedReason],
      ];
      if (r.proofId) proof = <ApprovalProof id={r.proofId} name={r.proofFileName} />;
      break;
    }
    case 'Wfh': {
      const r = evidence.request;
      fields = [
        ['From', r.startDate],
        ['To', r.endDate],
        ['Days', r.totalDays],
        ['Half day', r.isHalfDay ? 'Yes' : 'No'],
        ['Reason', r.reason],
        ['Rejection reason', r.rejectedReason],
      ];
      break;
    }
    case 'AttendanceRegularization': {
      const r = evidence.request;
      fields = [
        ['Date', r.date],
        ['Requested check in', stamp(r.checkIn, r.timezone)],
        ['Requested check out', stamp(r.checkOut, r.timezone)],
        ['Time zone', r.timezone],
        [
          'Reason type',
          getEnumLabel('AttendanceRegularizations', 'reasonType', r.reasonType || ''),
        ],
        ['Reason', r.reason],
        ['Rejection reason', r.rejectedReason],
      ];
      break;
    }
    case 'ReimbursementClaim': {
      const r = evidence.request;
      fields = [
        ['Claim number', r.claimNumber],
        ['Component', r.reimbursementComponentName],
        ['Claim date', r.claimDate],
        [
          'Claimed amount',
          r.claimedAmount != null ? formatCurrency(r.claimedAmount, r.currency) : '-',
        ],
        [
          'Reserved amount',
          r.reservedAmount != null ? formatCurrency(r.reservedAmount, r.currency) : '-',
        ],
        ['Description', r.description],
        ['Rejection reason', r.rejectedReason],
      ];
      if (r.proofFileId) proof = <ApprovalProof id={r.proofFileId} name={r.proofFileName} />;
      break;
    }
    case 'Resignation': {
      const r = evidence.request;
      fields = [
        ['Notice date', r.noticeDate],
        ['Requested last working day', r.requestedLastWorkingDay],
        ['Approved last working day', r.approvedLastWorkingDay],
        ['Required notice (days)', r.noticePeriodDaysRequired],
        ['Notice served (days)', r.noticePeriodDaysServed],
        ['Reason', r.reason],
        ['Employee comments', r.employeeComments],
        ['Rejection reason', r.rejectedReason],
        ['Withdrawal requested', r.withdrawalRequestedAt && stamp(r.withdrawalRequestedAt)],
        ['Withdrawal reason', r.withdrawalReason],
        ['Withdrawal rejection reason', r.withdrawalRejectedReason],
      ];
      break;
    }
  }
  return (
    <dl className="grid grid-cols-1 gap-4 whitespace-pre-wrap sm:grid-cols-2">
      {fields
        .filter(([, value]) => value != null && value !== '')
        .map(([label, value]) => (
          <DetailField key={label} label={label}>
            {value}
          </DetailField>
        ))}
      {proof}
    </dl>
  );
}
