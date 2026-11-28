import type {
  SeyalFeaturesApprovalsApprovalRoundResponse,
  SeyalFeaturesApprovalsApprovalStepResponse,
} from '@/api/models';
import { ApprovalHistory } from '@/components/approvals/ApprovalHistory';

interface ApprovalHistoryDisclosureProps {
  rounds?: SeyalFeaturesApprovalsApprovalRoundResponse[];
  steps?: SeyalFeaturesApprovalsApprovalStepResponse[];
  currency?: string;
}

export function ApprovalHistoryDisclosure({
  rounds = [],
  steps = [],
  currency,
}: ApprovalHistoryDisclosureProps) {
  if (!rounds.length && !steps.length) return null;

  return (
    <details className="mt-1 text-xs">
      <summary className="cursor-pointer text-primary">Approval progress</summary>
      <div className="mt-2">
        <ApprovalHistory rounds={rounds} steps={steps} currency={currency} />
      </div>
    </details>
  );
}
