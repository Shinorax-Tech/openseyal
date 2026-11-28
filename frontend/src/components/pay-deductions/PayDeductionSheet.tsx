import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  getSeyalFeaturesPayrollPayDeductionsGetPayDeductionEndpointQueryKey as detailKey,
  seyalFeaturesPayrollPayDeductionsDeletePayDeductionEndpoint as deleteDeduction,
  useSeyalFeaturesPayrollPayDeductionsGetPayDeductionEndpoint as useDeduction,
} from '@/api/endpoints/pay-deductions-lop/pay-deductions-lop';
import type { SeyalFeaturesPayrollPayDeductionsPayDeductionResponse as Deduction } from '@/api/models';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { Facts } from '@/components/leaves/earned/EarnedTable';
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
import { getErrorMessage } from '@/lib/errorUtils';
import { RevokePayDeductionDialog } from './PayDeductionDialogs';
import { refreshPayDeductions, usePayDeductionAccess } from './payDeductionQueries';

export function PayDeductionSheet({
  id,
  includeDeleted,
  onClose,
}: {
  id: string;
  includeDeleted: boolean;
  onClose: () => void;
}) {
  const client = useQueryClient();
  const { canChange } = usePayDeductionAccess();
  const query = useDeduction(id, { includeDeleted }, { query: { retry: false } });
  const [deleteTarget, setDeleteTarget] = useState<Deduction | null>(null);
  const [revokeTarget, setRevokeTarget] = useState<Deduction | null>(null);
  const row = query.data;
  const revocationFacts: [string, string | null | undefined][] = row?.isRevoked
    ? [
        ['Revoked by', row.revokedByName],
        ['Revoked at', row.revokedAt ? new Date(row.revokedAt).toLocaleString() : undefined],
      ]
    : [];

  async function remove() {
    if (!deleteTarget?.concurrencyToken) return false;
    try {
      await deleteDeduction(id, { headers: { 'If-Match': deleteTarget.concurrencyToken } });
      if (!includeDeleted) onClose();
      toast.add({ title: 'Pay deduction deleted', type: 'success' });
    } catch (error) {
      toast.add({
        title: 'Could not delete pay deduction',
        description: getErrorMessage(error),
        type: 'error',
      });
    }
    await refreshPayDeductions(client, [id]);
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
          <SheetTitle>Pay deduction details</SheetTitle>
        </SheetHeader>
        <SheetBody>
          {query.isPending ? (
            <p className="text-sm text-muted-foreground">Loading deduction…</p>
          ) : query.isError ? (
            <p role="alert" className="text-sm text-destructive">
              {getErrorMessage(query.error, 'Could not load pay deduction.')}
            </p>
          ) : (
            row && (
              <div className="space-y-5">
                <Facts
                  items={[
                    [
                      'Employee',
                      <EntityLink
                        type="employee"
                        id={row.employeeId}
                        label={row.employeeName || 'Employee'}
                      />,
                    ],
                    ['Employee code', row.employeeCode],
                    ['Branch', row.branchName],
                    ['Department', row.departmentName],
                    ['Date', row.date],
                    ['Days', row.days],
                    [
                      'Status',
                      row.deletedAt
                        ? row.isRevoked
                          ? 'Deleted · Revoked'
                          : 'Deleted'
                        : row.isRevoked
                          ? 'Revoked'
                          : 'Active',
                    ],
                    ...revocationFacts,
                  ]}
                />
                <div className="space-y-1">
                  <h3 className="text-sm font-medium">Reason</h3>
                  <p className="text-sm wrap-break-word whitespace-pre-wrap">{row.reason || '—'}</p>
                </div>
                {row.isRevoked && (
                  <div className="space-y-1">
                    <h3 className="text-sm font-medium">Revocation reason</h3>
                    <p className="text-sm wrap-break-word whitespace-pre-wrap">
                      {row.revocationReason || '—'}
                    </p>
                  </div>
                )}
              </div>
            )
          )}
        </SheetBody>
        {row && !query.isError && !row.deletedAt && canChange(row) && (
          <SheetFooter>
            <Button variant="outline" onClick={() => setDeleteTarget(row)}>
              Delete
            </Button>
            {!row.isRevoked && (
              <Button variant="outline" onClick={() => setRevokeTarget(row)}>
                Revoke
              </Button>
            )}
          </SheetFooter>
        )}
        {deleteTarget && (
          <ConfirmDialog
            open
            onOpenChange={(open) => {
              if (!open) setDeleteTarget(null);
            }}
            title="Delete pay deduction?"
            description={[deleteTarget.employeeName, deleteTarget.date].filter(Boolean).join(' · ')}
            confirmLabel="Delete"
            onConfirm={remove}
          />
        )}
        {revokeTarget && (
          <RevokePayDeductionDialog
            deduction={revokeTarget}
            onClose={() => setRevokeTarget(null)}
            onSaved={(updated) => {
              client.setQueryData(detailKey(id, { includeDeleted }), updated);
              setRevokeTarget(null);
              void refreshPayDeductions(client, [id]);
            }}
          />
        )}
      </SheetContent>
    </Sheet>
  );
}
