import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  seyalFeaturesPayrollSalaryRevisionsApproveSalaryRevisionEndpoint as approveRevision,
  seyalFeaturesPayrollSalaryRevisionsRejectSalaryRevisionEndpoint as rejectRevision,
  seyalFeaturesPayrollSalaryRevisionsDeleteSalaryRevisionEndpoint as deleteRevision,
  useSeyalFeaturesPayrollSalaryRevisionsGetSalaryRevisionEndpoint as useRevision,
} from '@/api/endpoints/salary-revisions/salary-revisions';
import {
  SeyalDomainEnumsComponentValueType as ValueType,
  SeyalDomainEnumsRevisionStatus as Status,
  type SeyalFeaturesPayrollSalaryRevisionsSalaryRevisionResponse as Revision,
} from '@/api/models';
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
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { getEnumLabel } from '@/schema';
import { refreshRevisions, useRevisionAccess } from './revisionAccess';

const actions = {
  Approve: { request: approveRevision, success: 'Revision approved' },
  Reject: { request: rejectRevision, success: 'Revision rejected' },
  Delete: { request: deleteRevision, success: 'Revision deleted' },
};
type Action = keyof typeof actions;

export function SalaryRevisionSheet({
  id,
  includeDeleted,
  onClose,
  onEdit,
}: {
  id: string;
  includeDeleted: boolean;
  onClose: () => void;
  onEdit: (revision: Revision) => void;
}) {
  const client = useQueryClient();
  const access = useRevisionAccess();
  const query = useRevision(id, { includeDeleted }, { query: { retry: false } });
  const revision = query.data;
  const [confirming, setConfirming] = useState<{ action: Action; token: string } | null>(null);
  const canEdit =
    revision && access.canManage(revision) && revision.revisionStatus === Status.Pending;
  const canDelete =
    revision && access.canManage(revision) && revision.revisionStatus !== Status.Approved;
  const canApprove = revision && access.canApprove(revision);
  const canReject = revision && access.canReject(revision);

  const confirm = async () => {
    if (!confirming) return false;
    const { action, token } = confirming;
    try {
      await actions[action].request(id, { headers: { 'If-Match': token } });
      if (action === 'Delete' && !includeDeleted) onClose();
      await refreshRevisions(client, [id], action === 'Approve');
      toast.add({ title: actions[action].success, type: 'success' });
      return true;
    } catch (error) {
      await refreshRevisions(client, [id]);
      toast.add({
        title: `Could not ${action.toLowerCase()} revision`,
        description: getErrorMessage(error, 'Please try again.'),
        type: 'error',
      });
      // Close the confirmation so retrying requires reviewing the current version.
      return true;
    }
  };

  return (
    <Sheet
      open
      onOpenChange={(open) => {
        if (!open) onClose();
      }}
    >
      <SheetContent aria-describedby={undefined}>
        <SheetHeader>
          <SheetTitle>Salary revision details</SheetTitle>
        </SheetHeader>
        <SheetBody>
          {query.isPending ? (
            <p className="text-sm text-muted-foreground">Loading revision…</p>
          ) : query.isError ? (
            <p role="alert" className="text-sm text-destructive">
              {getErrorMessage(query.error, 'Could not load revision.')}
            </p>
          ) : (
            revision && <RevisionDetails revision={revision} />
          )}
        </SheetBody>
        {revision?.concurrencyToken &&
          !query.isError &&
          (canEdit || canDelete || canApprove || canReject) && (
            <SheetFooter>
              {canDelete && (
                <Button
                  variant="outline"
                  onClick={() =>
                    setConfirming({ action: 'Delete', token: revision.concurrencyToken! })
                  }
                >
                  Delete
                </Button>
              )}
              {canEdit && (
                <Button variant="outline" onClick={() => onEdit(revision)}>
                  Edit
                </Button>
              )}
              {canReject && (
                <Button
                  variant="outline"
                  onClick={() =>
                    setConfirming({ action: 'Reject', token: revision.concurrencyToken! })
                  }
                >
                  Reject
                </Button>
              )}
              {canApprove && (
                <Button
                  onClick={() =>
                    setConfirming({ action: 'Approve', token: revision.concurrencyToken! })
                  }
                >
                  Approve
                </Button>
              )}
            </SheetFooter>
          )}
        {confirming && (
          <ConfirmDialog
            open
            onOpenChange={(open) => {
              if (!open) setConfirming(null);
            }}
            title={`${confirming.action} salary revision?`}
            description={revision?.employeeName}
            confirmLabel={confirming.action}
            variant={confirming.action === 'Approve' ? 'default' : 'destructive'}
            onConfirm={confirm}
          />
        )}
      </SheetContent>
    </Sheet>
  );
}

function RevisionDetails({ revision }: { revision: Revision }) {
  return (
    <div className="space-y-6">
      <Facts
        items={[
          [
            'Employee',
            <EntityLink
              type="employee"
              id={revision.employeeId}
              label={revision.employeeName || 'Employee'}
            />,
          ],
          ['Employee code', revision.employeeCode],
          [
            'Status',
            [
              getEnumLabel('SalaryRevisions', 'revisionStatus', revision.revisionStatus ?? ''),
              revision.deletedAt ? 'Deleted' : null,
            ]
              .filter(Boolean)
              .join(' · ') || '-',
          ],
          ['Branch', revision.branchName],
          ['Department', revision.departmentName],
          ['Effective from', revision.effectiveFrom],
          ['Arrears payout month', revision.payoutMonth?.slice(0, 7)],
          ['Previous annual CTC', formatSalaryAmount(revision.previousCtc)],
          ['Revised annual CTC', formatSalaryAmount(revision.revisedCtc)],
          ['Change', revision.changeInPercentage == null ? '-' : `${revision.changeInPercentage}%`],
        ]}
      />
      <section className="space-y-3">
        <h3 className="font-semibold">Salary components</h3>
        <div className="overflow-x-auto rounded-xl border">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Component</TableHead>
                <TableHead>Type</TableHead>
                <TableHead>Calculation</TableHead>
                <TableHead className="text-right">Value</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {revision.components?.length ? (
                revision.components.map((item, index) => (
                  <TableRow key={`${item.componentId}-${index}`}>
                    <TableCell>{item.componentName || 'Unavailable component'}</TableCell>
                    <TableCell>{item.componentType || '-'}</TableCell>
                    <TableCell>
                      {getEnumLabel('EarningComponents', 'valueType', item.calculationType ?? '') ||
                        '-'}
                    </TableCell>
                    <TableCell className="text-right">
                      {item.calculationType === ValueType.Percentage && item.value != null
                        ? `${item.value}%`
                        : formatSalaryAmount(item.value)}
                    </TableCell>
                  </TableRow>
                ))
              ) : (
                <TableRow>
                  <TableCell colSpan={4} className="py-6 text-center text-muted-foreground">
                    No salary components.
                  </TableCell>
                </TableRow>
              )}
            </TableBody>
          </Table>
        </div>
      </section>
    </div>
  );
}
