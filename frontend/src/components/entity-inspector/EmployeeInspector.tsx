import { employeeTarget } from '@/lib/access/permissions';
import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { EmployeeInspectorContent } from './EmployeeInspectorContent';
import { EmployeeEditModal } from '@/components/employees/EmployeeEditModal';
import { EmployeeTransferModal } from '@/components/employees/EmployeeTransferModal';
import { EmployeeBranchAccessModal } from '@/components/employees/EmployeeBranchAccessModal';
import type { SeyalFeaturesCoreHREmployeesEmployeeResponse as Employee } from '@/api/models';
import { usePermissions } from '@/hooks/usePermissions';

export function EmployeeInspector({ id }: { id: string }) {
  const { check, scopeFor, profile } = usePermissions();
  const client = useQueryClient();
  const [action, setAction] = useState<'edit' | 'transfer' | 'access' | null>(null);
  const [employee, setEmployee] = useState<Employee | null>(null);
  const start = (next: typeof action) => (value: Employee) => {
    const access =
      next === 'access' && scopeFor('roles.manage')?.isGlobal
        ? check('roles.manage')
        : check(
            next === 'access' ? 'role_assignments.manage' : 'employees.manage',
            employeeTarget(value, profile?.employeeId),
          );
    if (!access.allowed) return;
    setEmployee(value);
    setAction(next);
  };
  const onOpenChange = (open: boolean) => {
    if (!open) setAction(null);
  };
  const refresh = () => {
    void client.invalidateQueries({ queryKey: ['/api/v1/employees'] });
    void client.invalidateQueries({ queryKey: [`/api/v1/employees/${id}`] });
  };
  return (
    <>
      <EmployeeInspectorContent
        employeeId={id}
        onEditEmployee={start('edit')}
        onTransferEmployee={start('transfer')}
        onManageBranchAccess={start('access')}
      />
      {action === 'edit' && (
        <EmployeeEditModal
          open
          onOpenChange={onOpenChange}
          employee={employee}
          onSuccess={refresh}
        />
      )}
      {action === 'transfer' && (
        <EmployeeTransferModal
          open
          onOpenChange={onOpenChange}
          employee={employee}
          onSuccess={refresh}
        />
      )}
      {action === 'access' && (
        <EmployeeBranchAccessModal
          open
          onOpenChange={onOpenChange}
          employee={employee}
          onSuccess={refresh}
        />
      )}
    </>
  );
}
