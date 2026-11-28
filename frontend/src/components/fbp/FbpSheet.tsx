import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { getSeyalFeaturesPayrollFbpDeclarationsGetFbpDeclarationEndpointQueryOptions as detailOptions } from '@/api/endpoints/fbp-declarations/fbp-declarations';
import { SeyalDomainEnumsFbpDeclarationStatus as Status } from '@/api/models';
import { FormError } from '@/components/leaves/earned/EarnedFields';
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
import { usePermissions } from '@/hooks/usePermissions';
import { FbpDecisionDialog } from './FbpDecisionDialog';
import { statusLabel, useFbpReview, type Declaration } from './fbpQueries';

export function FbpSheet({
  id,
  review,
  onClose,
  onEdit,
}: {
  id: string;
  review: boolean;
  onClose: () => void;
  onEdit?: (declaration: Declaration) => void;
}) {
  const { profile } = usePermissions();
  const access = useFbpReview();
  const [decision, setDecision] = useState<{
    action: 'approve' | 'reject';
    row: Declaration;
  } | null>(null);
  const query = useQuery(detailOptions(id, { query: { retry: false } }));
  const row =
    query.data && !query.error && (review || query.data.employeeId === profile?.employeeId)
      ? query.data
      : undefined;
  const canEdit =
    !review &&
    row &&
    onEdit &&
    row.employeeId === profile?.employeeId &&
    !row.deletedAt &&
    row.concurrencyToken &&
    (row.status === Status.Draft || row.status === Status.Rejected);
  const canApprove = review && row && access.canApprove(row);
  const canReject = review && row && access.canReject(row);
  const showApproved = row?.status === Status.Approved;
  const allocations = row?.allocations ?? [];

  return (
    <Sheet
      open
      onOpenChange={(open) => {
        if (!open) onClose();
      }}
    >
      <SheetContent aria-describedby={undefined}>
        <SheetHeader>
          <SheetTitle>FBP declaration</SheetTitle>
        </SheetHeader>
        <SheetBody className="space-y-6">
          <FormError error={query.error} fallback="Could not load the declaration." />
          {query.isPending && <p className="text-sm text-muted-foreground">Loading…</p>}
          {query.isSuccess && !row && (
            <p className="text-sm text-muted-foreground">Declaration not found.</p>
          )}
          {row && (
            <>
              <Facts
                items={[
                  ...(review
                    ? ([
                        ['Employee', row.employeeName],
                        ['Employee code', row.employeeCode],
                        ['Branch', row.branchName],
                        ['Department', row.departmentName],
                      ] as [string, string | null | undefined][])
                    : []),
                  ['Fiscal year', row.fiscalYear],
                  ['Status', statusLabel(row.status)],
                  ['FBP pool', formatSalaryAmount(row.totalFbpPool)],
                  ['Declared total', formatSalaryAmount(row.totalAllocated)],
                  ...(showApproved
                    ? [
                        [
                          'Approved total',
                          formatSalaryAmount(
                            allocations.reduce((sum, item) => sum + (item.approvedAmount ?? 0), 0),
                          ),
                        ] as [string, string],
                      ]
                    : []),
                ]}
              />
              {row.rejectionReason && (
                <section className="space-y-2">
                  <h3 className="text-sm font-medium">Rejection reason</h3>
                  <p className="text-sm wrap-break-word whitespace-pre-wrap">
                    {row.rejectionReason}
                  </p>
                </section>
              )}
              <section className="space-y-2">
                <h3 className="text-sm font-medium">Allocations</h3>
                {allocations.length ? (
                  <Table>
                    <TableHeader>
                      <TableRow>
                        <TableHead>Component</TableHead>
                        <TableHead className="text-right">Declared</TableHead>
                        {showApproved && <TableHead className="text-right">Approved</TableHead>}
                      </TableRow>
                    </TableHeader>
                    <TableBody>
                      {allocations.map((item, index) => (
                        <TableRow key={index}>
                          <TableCell className="whitespace-normal">
                            {item.reimbursementComponentName || 'Reimbursement component'}
                          </TableCell>
                          <TableCell className="text-right">
                            {formatSalaryAmount(item.declaredAmount)}
                          </TableCell>
                          {showApproved && (
                            <TableCell className="text-right">
                              {formatSalaryAmount(item.approvedAmount)}
                            </TableCell>
                          )}
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                ) : (
                  <p className="text-sm text-muted-foreground">No allocations.</p>
                )}
              </section>
            </>
          )}
        </SheetBody>
        {row && (canEdit || canApprove || canReject) && (
          <SheetFooter>
            {canEdit && <Button onClick={() => onEdit(row)}>Edit</Button>}
            {canReject && (
              <Button variant="outline" onClick={() => setDecision({ action: 'reject', row })}>
                Reject
              </Button>
            )}
            {canApprove && (
              <Button onClick={() => setDecision({ action: 'approve', row })}>Approve</Button>
            )}
          </SheetFooter>
        )}
      </SheetContent>
      {decision && (
        <FbpDecisionDialog
          action={decision.action}
          declaration={decision.row}
          onClose={() => setDecision(null)}
        />
      )}
    </Sheet>
  );
}
