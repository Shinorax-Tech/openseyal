import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  seyalFeaturesPayrollAdjustmentsDeletePayrollAdjustmentEndpoint as deleteAdjustment,
  useSeyalFeaturesPayrollAdjustmentsGetPayrollAdjustmentEndpoint as useAdjustment,
} from '@/api/endpoints/payroll-adjustments/payroll-adjustments';
import type { SeyalFeaturesPayrollAdjustmentsPayrollAdjustmentResponse as Adjustment } from '@/api/models';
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
import { getErrorMessage } from '@/lib/errorUtils';
import { getEnumLabel } from '@/schema';
import { refreshAdjustments, useAdjustmentAccess } from './adjustmentQueries';

export function PayrollAdjustmentSheet({
  id,
  includeDeleted,
  onClose,
  onEdit,
}: {
  id: string;
  includeDeleted: boolean;
  onClose: () => void;
  onEdit: (row: Adjustment) => void;
}) {
  const client = useQueryClient();
  const { canChange } = useAdjustmentAccess();
  const query = useAdjustment(id, { includeDeleted }, { query: { retry: false } });
  const [deleteTarget, setDeleteTarget] = useState<Adjustment | null>(null);
  const row = query.data;

  async function remove() {
    if (!deleteTarget?.concurrencyToken) return false;
    try {
      await deleteAdjustment(id, { headers: { 'If-Match': deleteTarget.concurrencyToken } });
      if (!includeDeleted) onClose();
      toast.add({ title: 'Adjustment deleted', type: 'success' });
    } catch (error) {
      toast.add({
        title: 'Could not delete adjustment',
        description: getErrorMessage(error),
        type: 'error',
      });
    }
    await refreshAdjustments(client, [id]);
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
          <SheetTitle>Payroll adjustment details</SheetTitle>
        </SheetHeader>
        <SheetBody>
          {query.isPending ? (
            <p className="text-sm text-muted-foreground">Loading adjustment…</p>
          ) : query.isError ? (
            <p role="alert" className="text-sm text-destructive">
              {getErrorMessage(query.error, 'Could not load adjustment.')}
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
                    [
                      'Type',
                      getEnumLabel(
                        'PayrollAdjustments',
                        'adjustmentType',
                        row.adjustmentType ?? '',
                      ) || '—',
                    ],
                    ['Component', row.componentName || '—'],
                    ['Amount', formatSalaryAmount(row.amount, row.currency)],
                    ['Attribution date', row.attributionDate],
                    ['Pay period start', row.payPeriodStart],
                    ['Pay period end', row.payPeriodEnd],
                    [
                      'Status',
                      [row.deletedAt && 'Deleted', row.isLocked && 'Locked']
                        .filter(Boolean)
                        .join(' · ') || 'Unlocked',
                    ],
                  ]}
                />
                <div className="space-y-1">
                  <h3 className="text-sm font-medium">Reason</h3>
                  <p className="text-sm wrap-break-word whitespace-pre-wrap">{row.reason || '—'}</p>
                </div>
              </div>
            )
          )}
        </SheetBody>
        {row && !query.isError && canChange(row) && (
          <SheetFooter>
            <Button
              variant="outline"
              disabled={query.isFetching}
              onClick={() => setDeleteTarget(row)}
            >
              Delete
            </Button>
            <Button disabled={query.isFetching} onClick={() => onEdit(row)}>
              Edit
            </Button>
          </SheetFooter>
        )}
        {deleteTarget && (
          <ConfirmDialog
            open
            title="Delete payroll adjustment?"
            confirmLabel="Delete"
            description={[
              deleteTarget.employeeName,
              deleteTarget.componentName,
              deleteTarget.attributionDate,
            ]
              .filter(Boolean)
              .join(' · ')}
            onOpenChange={(open) => {
              if (!open) setDeleteTarget(null);
            }}
            onConfirm={remove}
          />
        )}
      </SheetContent>
    </Sheet>
  );
}
