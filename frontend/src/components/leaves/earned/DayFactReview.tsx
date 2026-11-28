import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState } from 'react';
import {
  useSeyalFeaturesLeaveManagementLeavePoliciesGetEarnedLeaveDayEndpoint as useDay,
  useSeyalFeaturesLeaveManagementLeavePoliciesReviewEarnedLeaveDayEndpoint as useSaveDay,
} from '@/api/endpoints/leave-policies/leave-policies';
import {
  SeyalDomainEntitiesLeaveOshEarnedLeaveDayKind as Kind,
  type SeyalFeaturesLeaveManagementLeavePoliciesEarnedLeaveDayResponse as Day,
  type SeyalFeaturesLeaveManagementLeavePoliciesOshDayReviewEvidence as Evidence,
} from '@/api/models';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { Button } from '@/components/ui/button';
import {
  Sheet,
  SheetBody,
  SheetContent,
  SheetFooter,
  SheetHeader,
  SheetTitle,
} from '@/components/ui/sheet';
import { getErrorStatus } from '@/lib/errorUtils';
import { Choice, enumLabel, enumOptions, FormError, readOptions, TextField } from './EarnedFields';
import { Facts } from './EarnedTable';

export function ApprovedLeaveEvidence({ evidence }: { evidence?: Evidence }) {
  return evidence?.approvedEarnedLeaveRequestIds.length ? (
    <span className="flex flex-wrap gap-2">
      {evidence.approvedEarnedLeaveRequestIds.map((id, index) => (
        <EntityLink key={id} type="leaveRequest" id={id} label={`Approved request ${index + 1}`} />
      ))}
    </span>
  ) : (
    '-'
  );
}

export function DayFactReview({
  employeeId,
  date,
  evidence,
  onClose,
  onSaved,
}: {
  employeeId: string;
  date: string;
  evidence?: Evidence;
  onClose: () => void;
  onSaved: () => void;
}) {
  const day = useDay<Day, unknown>(employeeId, date, readOptions);
  const [kind, setKind] = useState<Kind>();
  const [notes, setNotes] = useState<string>();
  const save = useSaveDay({
    request: { skipCachedConcurrency: true },
    mutation: {
      onSuccess: () => {
        setKind(undefined);
        setNotes(undefined);
        void day.refetch();
        onSaved();
      },
      onError: (error) => {
        if (getErrorStatus(error) === 412) void day.refetch();
      },
    },
  });
  const selectedKind = kind ?? day.data?.kind;
  const selectedEvidence = notes ?? day.data?.evidence ?? '';
  const error = getErrorStatus(day.error) === 404 ? null : day.error;
  const ready = !day.isPending && !day.isFetching && !error;
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: selectedKind !== day.data?.kind || selectedEvidence !== (day.data?.evidence ?? ''),
    disabled: save.isPending,
    onClose: onClose,
  });
  return (
    <Sheet open onOpenChange={handleOpenChange}>
      <SheetContent>
        <SheetHeader>
          <SheetTitle>Review {date}</SheetTitle>
        </SheetHeader>
        <SheetBody className="space-y-5">
          <Facts
            items={[
              ['Timesheet status', enumLabel(evidence?.attendanceStatus)],
              ['Hours worked', evidence?.hoursWorked],
              ['Approved Earned Leave', <ApprovedLeaveEvidence evidence={evidence} />],
              ['Latest revision', day.data?.revision ?? (day.isPending ? 'Loading…' : 'None')],
              ['Current classification', day.data ? enumLabel(day.data.kind) : '-'],
              ['Current evidence', day.data?.evidence],
            ]}
          />
          <FormError error={error} />
          {ready && (
            <>
              <p className="text-sm text-muted-foreground">
                Use attendance and approved leave as evidence for your classification.
              </p>
              <Choice
                label="Reviewed classification"
                value={selectedKind}
                options={enumOptions(Kind)}
                onChange={setKind}
              />
              <TextField
                label="Evidence or review reference"
                value={selectedEvidence}
                onChange={setNotes}
                maxLength={500}
              />
            </>
          )}
          <FormError error={save.error} />
        </SheetBody>
        <SheetFooter>
          <Button type="button" variant="outline" onClick={requestClose} disabled={save.isPending}>
            Cancel
          </Button>
          <Button
            type="button"
            disabled={!ready || !selectedKind || !selectedEvidence.trim() || save.isPending}
            onClick={() =>
              save.mutate({
                data: {
                  employeeId,
                  date,
                  kind: selectedKind,
                  evidence: selectedEvidence.trim(),
                  ifMatch: day.data?.concurrencyToken,
                },
              })
            }
          >
            {day.data ? 'Save revision' : 'Record classification'}
          </Button>
        </SheetFooter>
        {discardDialog}
      </SheetContent>
    </Sheet>
  );
}
