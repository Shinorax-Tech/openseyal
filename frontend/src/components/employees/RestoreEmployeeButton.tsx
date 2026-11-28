import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type { SeyalFeaturesCoreHREmployeesEmployeeResponse as Employee } from '@/api/models';
import { seyalFeaturesCoreHREmployeesRestoreEmployeeEndpoint } from '@/api/endpoints/core-hr/core-hr';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { Button } from '@/components/ui/button';
import { toast } from '@/components/ui/toast';
import { ifMatch } from '@/lib/batchEditor';
import { getErrorMessage } from '@/lib/errorUtils';

export function RestoreEmployeeButton({
  employee,
  onSaved,
}: {
  employee: Employee;
  onSaved: () => Promise<unknown>;
}) {
  const [target, setTarget] = useState<Employee | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const client = useQueryClient();
  if (employee.status !== 'Separated') return null;
  return (
    <div className="space-y-2">
      <Button
        variant="outline"
        size="sm"
        disabled={busy || !employee.concurrencyToken}
        onClick={() => setTarget(employee)}
      >
        Restore employee
      </Button>
      {error && (
        <p role="alert" className="text-sm text-destructive">
          {error}
        </p>
      )}
      <ConfirmDialog
        open={target !== null}
        onOpenChange={(open) => {
          if (!open) setTarget(null);
        }}
        title="Restore employee?"
        description="This reinstates the employee, clears their exit date, and removes the latest active separation record. Employee code rules still apply."
        confirmLabel="Restore employee"
        isLoading={busy}
        onConfirm={async () => {
          if (!target) return;
          setBusy(true);
          setError('');
          try {
            await seyalFeaturesCoreHREmployeesRestoreEmployeeEndpoint(target.id!, {
              headers: { 'If-Match': ifMatch(target.concurrencyToken) },
            });
            await Promise.all([
              client.invalidateQueries({ queryKey: ['/api/v1/employees'] }),
              client.invalidateQueries({ queryKey: ['/api/v1/separations'] }),
              onSaved(),
            ]);
            toast.add({ title: 'Employee restored', type: 'success' });
          } catch (err) {
            setError(getErrorMessage(err));
          } finally {
            setBusy(false);
          }
        }}
      />
    </div>
  );
}
