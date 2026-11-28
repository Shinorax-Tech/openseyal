import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  seyalFeaturesPayrollReimbursementClaimsDeleteMyReimbursementClaimEndpoint as deleteClaim,
  useSeyalFeaturesPayrollReimbursementClaimsGetReimbursementClaimEndpoint as useClaim,
} from '@/api/endpoints/reimbursement-claims/reimbursement-claims';
import {
  SeyalDomainEntitiesApprovalsApprovalRequestType as ApprovalRequestType,
  SeyalDomainEnumsRequestStatus as Status,
  type SeyalFeaturesPayrollReimbursementClaimsReimbursementClaimResponse as Claim,
} from '@/api/models';
import { ApprovalProof } from '@/components/approvals/ApprovalEvidence';
import { ApprovalHistoryDisclosure } from '@/components/approvals/ApprovalHistoryDisclosure';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { Facts } from '@/components/leaves/earned/EarnedTable';
import { formatSalaryAmount } from '@/components/salaries/SalaryDetails';
import { Button } from '@/components/ui/button';
import {
  Sheet,
  SheetBody,
  SheetContent,
  SheetFooter,
  SheetHeader,
  SheetTitle,
} from '@/components/ui/sheet';
import { toast } from '@/components/ui/toast';
import { invalidateApprovalDecision } from '@/lib/approvalQueries';
import { getErrorMessage } from '@/lib/errorUtils';
import { getEnumLabel } from '@/schema';

export function ReimbursementClaimSheet({
  id,
  ownerId,
  onClose,
  onEdit,
}: {
  id: string;
  ownerId?: string | null;
  onClose: () => void;
  onEdit: (claim: Claim) => void;
}) {
  const client = useQueryClient();
  const query = useClaim(id, { query: { retry: false } });
  const claim = query.data;
  const [target, setTarget] = useState<Claim | null>(null);
  const canChange =
    ownerId &&
    claim?.employeeId === ownerId &&
    claim.status === Status.Pending &&
    claim.concurrencyToken;

  async function remove() {
    if (!target?.concurrencyToken) return false;
    try {
      await deleteClaim(id, { headers: { 'If-Match': target.concurrencyToken } });
      onClose();
      toast.add({ title: 'Claim deleted', type: 'success' });
    } catch (error) {
      toast.add({
        title: 'Could not delete claim',
        description: getErrorMessage(error),
        type: 'error',
      });
    }
    await invalidateApprovalDecision(client, ApprovalRequestType.ReimbursementClaim);
    return true;
  }

  return (
    <Sheet
      open
      onOpenChange={(open) => {
        if (!open) onClose();
      }}
    >
      <SheetContent aria-describedby={undefined}>
        <SheetHeader>
          <SheetTitle>Reimbursement claim</SheetTitle>
        </SheetHeader>
        <SheetBody className="space-y-5">
          {query.isPending ? (
            <p className="text-sm text-muted-foreground">Loading claim…</p>
          ) : query.isError ? (
            <p role="alert" className="text-sm text-destructive">
              {getErrorMessage(query.error, 'Could not load claim.')}
            </p>
          ) : (
            claim && (
              <>
                <Facts
                  items={[
                    ['Claim number', claim.claimNumber || '—'],
                    [
                      'Employee',
                      <EntityLink
                        type="employee"
                        id={claim.employeeId}
                        label={claim.employeeName || 'Employee'}
                      />,
                    ],
                    ['Branch', claim.branchName],
                    ['Department', claim.departmentName],
                    ['Reimbursement type', claim.reimbursementComponentName],
                    ['Claim date', claim.claimDate],
                    ['Claimed amount', formatSalaryAmount(claim.claimedAmount, claim.currency)],
                    [
                      'Approved amount',
                      claim.status === Status.Approved
                        ? formatSalaryAmount(claim.approvedAmount, claim.currency)
                        : '—',
                    ],
                    [
                      'Status',
                      getEnumLabel('ReimbursementClaims', 'status', claim.status ?? '') || '—',
                    ],
                  ]}
                />
                {claim.description && (
                  <div className="space-y-1">
                    <h3 className="text-sm font-medium">Description</h3>
                    <p className="text-sm wrap-break-word whitespace-pre-wrap">
                      {claim.description}
                    </p>
                  </div>
                )}
                {claim.rejectedReason && (
                  <div className="space-y-1">
                    <h3 className="text-sm font-medium">Rejection reason</h3>
                    <p className="text-sm wrap-break-word whitespace-pre-wrap">
                      {claim.rejectedReason}
                    </p>
                  </div>
                )}
                {claim.proofFileId && (
                  <ApprovalProof id={claim.proofFileId} name={claim.proofFileName} />
                )}
                <ApprovalHistoryDisclosure
                  rounds={claim.approvalRounds}
                  steps={claim.approvalSteps}
                  currency={claim.currency}
                />
              </>
            )
          )}
        </SheetBody>
        {claim && canChange && !query.isError && (
          <SheetFooter>
            <Button variant="outline" disabled={query.isFetching} onClick={() => setTarget(claim)}>
              Delete
            </Button>
            <Button disabled={query.isFetching} onClick={() => onEdit(claim)}>
              Edit
            </Button>
          </SheetFooter>
        )}
        {target && (
          <ConfirmDialog
            open
            title="Delete reimbursement claim?"
            confirmLabel="Delete"
            description={[target.claimNumber, target.reimbursementComponentName]
              .filter(Boolean)
              .join(' · ')}
            onOpenChange={(open) => {
              if (!open) setTarget(null);
            }}
            onConfirm={remove}
          />
        )}
      </SheetContent>
    </Sheet>
  );
}
