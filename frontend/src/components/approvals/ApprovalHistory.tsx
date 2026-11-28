import { getEnumLabel } from '@/schema';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { formatCurrency } from '@/lib/formatCurrency';
import type {
  SeyalFeaturesApprovalsApprovalRoundResponse,
  SeyalFeaturesApprovalsApprovalStepResponse,
} from '@/api/models';

interface ApprovalHistoryProps {
  rounds?: SeyalFeaturesApprovalsApprovalRoundResponse[];
  steps?: SeyalFeaturesApprovalsApprovalStepResponse[];
  currency?: string;
}

export function ApprovalHistory({ rounds = [], steps = [], currency }: ApprovalHistoryProps) {
  if (!rounds.length && !steps.length)
    return <p className="text-sm text-muted-foreground">No approval history.</p>;
  return (
    <div className="space-y-3">
      {rounds.map((round) => (
        <section key={round.id} className="rounded-md border p-3">
          <div className="flex items-center justify-between gap-2 text-sm">
            <strong>
              Round {round.number} · {getEnumLabel('Approvals', 'purpose', round.purpose)}
            </strong>
            <span>
              {getEnumLabel('Approvals', 'roundStatus', round.status)}
              {round.isCurrent ? ' · Current' : ''}
            </span>
          </div>
          {round.termsFixed ? (
            <p className="mt-1 text-xs text-muted-foreground">
              Agreed terms
              {round.approvedAmount != null
                ? ` · Approved amount ${formatCurrency(round.approvedAmount, currency)}`
                : ''}
              {round.approvedLastWorkingDay
                ? ` · Last day ${round.approvedLastWorkingDay} · Notice shortfall waived: ${round.waiveNoticeShortfall ? 'Yes' : 'No'}`
                : ''}
            </p>
          ) : null}
          {round.overrideReason || round.overrideActorName || round.overrideActorEmployeeId ? (
            <p className="mt-1 text-xs">
              Override
              {round.overrideActorName || round.overrideActorEmployeeId ? (
                <>
                  {' by '}
                  <EntityLink
                    type="employee"
                    id={round.overrideActorEmployeeId}
                    label={round.overrideActorName ?? 'Employee'}
                  />
                </>
              ) : null}
              {round.overrideReason ? `: ${round.overrideReason}` : null}
            </p>
          ) : null}
          {round.completedAt && (
            <p className="mt-1 text-xs text-muted-foreground">
              Completed {new Date(round.completedAt).toLocaleString()}
            </p>
          )}
          <ul className="mt-2 space-y-1 text-xs">
            {steps
              .filter((step) => step.roundNumber === round.number && step.purpose === round.purpose)
              .map((step) => (
                <li key={step.id} className="flex flex-wrap items-center gap-x-2">
                  <EntityLink
                    type="employee"
                    id={step.approverEmployeeId}
                    label={step.approverName}
                  />
                  {step.designationTitle ? (
                    <span className="text-muted-foreground">{step.designationTitle}</span>
                  ) : null}
                  <span>{getEnumLabel('Approvals', 'myApprovalStepStatus', step.status)}</span>
                  {step.decisionActorName || step.decisionActorEmployeeId ? (
                    <span>
                      Decision by{' '}
                      <EntityLink
                        type="employee"
                        id={step.decisionActorEmployeeId}
                        label={step.decisionActorName ?? 'Employee'}
                      />
                    </span>
                  ) : null}
                  {step.decisionAt ? (
                    <time className="text-muted-foreground">
                      {new Date(step.decisionAt).toLocaleString()}
                    </time>
                  ) : null}
                  {step.comments ? <span>{step.comments}</span> : null}
                </li>
              ))}
          </ul>
        </section>
      ))}
    </div>
  );
}
