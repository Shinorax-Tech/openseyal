import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import type { SeyalFeaturesCoreHREmployeesRoleAssignmentResponse as RoleGrantResponse } from '@/api/models';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { usePermissions } from '@/hooks/usePermissions';
import { capability, employeeTarget } from '@/lib/access/permissions';
import { useEffect, useRef, useState } from 'react';
import { Plus, Trash2, AlertCircle } from '@/components/ui/icons';
import { useQueryClient } from '@tanstack/react-query';
import {
  DialogGrid,
  DialogBody,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import { SearchSelect } from '@/components/common/SearchSelect';
import { loadRoleOptions } from '@/api/searchLoaders';
import { setConcurrencyToken } from '@/api/axios-client';
import { useSeyalFeaturesCoreHREmployeesUpdateEmployeeRolesEndpoint } from '@/api/endpoints/core-hr/core-hr';
import type { SeyalFeaturesCoreHREmployeesEmployeeResponse } from '@/api/models/seyalFeaturesCoreHREmployeesEmployeeResponse';
import { getErrorMessage } from '@/lib/errorUtils';

const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
  LookupContext.RoleAssignmentTarget,
);

type GrantScope = 'Global' | 'Branch' | 'Department' | 'DirectReports';
interface RoleAssignmentDraft extends Pick<
  RoleGrantResponse,
  'canEdit' | 'canDelete' | 'editDenialReason' | 'deleteDenialReason'
> {
  id: string;
  scope: GrantScope;
  branchId: string;
  branchName: string | null;
  departmentId: string;
  departmentName: string | null;
  roleId: string;
  roleName: string;
}
interface EmployeeBranchAccessModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  employee: SeyalFeaturesCoreHREmployeesEmployeeResponse | null;
  onSuccess?: () => void;
}

export function EmployeeBranchAccessModal({
  open,
  onOpenChange,
  employee,
  onSuccess,
}: EmployeeBranchAccessModalProps) {
  const permissions = usePermissions();
  const access = permissions.scopeFor('roles.manage')?.isGlobal
    ? permissions.check('roles.manage')
    : employee && employee.id !== permissions.profile?.employeeId
      ? permissions.check(
          'role_assignments.manage',
          employeeTarget(employee, permissions.profile?.employeeId),
        )
      : {
          status: 'denied' as const,
          allowed: false,
          reason: 'You cannot change your own role assignments.',
        };

  const queryClient = useQueryClient();
  const rolesMutation = useSeyalFeaturesCoreHREmployeesUpdateEmployeeRolesEndpoint();
  const [initialAssignments, setInitialAssignments] = useState<RoleAssignmentDraft[]>([]);
  const [assignments, setAssignments] = useState<RoleAssignmentDraft[]>([]);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const nextDraftId = useRef(0);

  useEffect(() => {
    if (!open || !employee) return;
    const initial: RoleAssignmentDraft[] = (employee.roleAssignments ?? []).map((grant) => ({
      ...grant,
      id: grant.id,
      scope: grant.directReportsOnly
        ? 'DirectReports'
        : grant.departmentId
          ? 'Department'
          : grant.branchId
            ? 'Branch'
            : 'Global',
      branchId: grant.branchId ?? '',
      branchName: grant.branchName,
      departmentId: grant.departmentId ?? '',
      departmentName: grant.departmentName ?? null,
      roleId: grant.roleId,
      roleName: grant.roleName,
    }));
    setInitialAssignments(initial);
    setAssignments(initial);
    setErrorMessage(null);
  }, [open, employee]);

  const update = (index: number, patch: Partial<RoleAssignmentDraft>) =>
    setAssignments((items) =>
      items.map((item, i) => (i === index && item.canEdit === true ? { ...item, ...patch } : item)),
    );

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!access.allowed) return;
    if (!employee?.id) return;
    const invalid = assignments.some(
      (item) =>
        !item.roleId ||
        (item.scope === 'Branch' && !item.branchId) ||
        (item.scope === 'Department' && (!item.branchId || !item.departmentId)),
    );
    const keys = assignments.map(
      (item) => `${item.scope}:${item.branchId}:${item.departmentId}:${item.roleId}`,
    );
    if (invalid || new Set(keys).size !== keys.length) {
      setErrorMessage(
        'Complete each role grant and remove duplicates. Department grants need a branch and department.',
      );
      return;
    }
    setErrorMessage(null);
    if (employee.concurrencyToken) setConcurrencyToken(employee.id, employee.concurrencyToken);
    try {
      await rolesMutation.mutateAsync({
        id: employee.id,
        data: {
          assignments: assignments.map(({ scope, branchId, departmentId, roleId }) => ({
            roleId,
            branchId: scope === 'Branch' || scope === 'Department' ? branchId : null,
            departmentId: scope === 'Department' ? departmentId : null,
            directReportsOnly: scope === 'DirectReports',
          })),
        },
      });
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['/api/v1/employees'] }),
        queryClient.invalidateQueries({ queryKey: [`/api/v1/employees/${employee.id}`] }),
      ]);
      onSuccess?.();
      onOpenChange(false);
    } catch (error) {
      setErrorMessage(getErrorMessage(error, 'Failed to update role access.'));
    }
  };

  const fullName =
    [employee?.firstName, employee?.lastName].filter(Boolean).join(' ') || 'Employee';
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      assignments.length !== initialAssignments.length ||
      assignments.some((grant, index) => {
        const initial = initialAssignments[index];
        return (
          grant.id !== initial.id ||
          grant.scope !== initial.scope ||
          grant.branchId !== initial.branchId ||
          grant.departmentId !== initial.departmentId ||
          grant.roleId !== initial.roleId
        );
      }),
    disabled: rolesMutation.isPending,
    onClose: () => onOpenChange(false),
    active: open,
  });
  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader>
          <DialogTitle>Role Access</DialogTitle>
          <DialogDescription>
            Manage global, branch, department, and direct-report access for {fullName}.
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={submit} className="dialog-form">
          <DialogBody>
            {errorMessage && (
              <div className="flex items-start gap-2 rounded-lg border border-destructive/20 bg-destructive/10 p-3 text-xs text-destructive">
                <AlertCircle className="size-4 shrink-0" />
                <span>{errorMessage}</span>
              </div>
            )}

            <div className="flex items-center justify-between">
              <Label className="text-xs font-semibold">Role grants</Label>
              <Button
                access={access}
                type="button"
                variant="outline"
                size="xs"
                onClick={() =>
                  setAssignments((items) => [
                    ...items,
                    {
                      id: `new-${nextDraftId.current++}`,
                      canEdit: true,
                      canDelete: true,
                      scope: permissions.scopeFor('roles.manage')?.isGlobal
                        ? 'Global'
                        : permissions.scopeFor('role_assignments.manage')?.isGlobal ||
                            permissions.scopeFor('role_assignments.manage')?.branchIds?.length
                          ? 'Branch'
                          : 'Department',
                      branchId: '',
                      branchName: null,
                      departmentId: '',
                      departmentName: null,
                      roleId: '',
                      roleName: '',
                    },
                  ])
                }
              >
                <Plus className="mr-1 size-3" /> Add grant
              </Button>
            </div>
            {assignments.map((grant, index) => (
              <DialogGrid columns={3} key={grant.id} className="gap-2 rounded-md border p-3">
                <SearchSelect
                  disabled={grant.canEdit !== true}
                  value={grant.scope}
                  onValueChange={(scope) =>
                    update(index, {
                      scope: scope as GrantScope,
                      branchId: '',
                      branchName: null,
                      departmentId: '',
                      departmentName: null,
                      roleId: '',
                      roleName: '',
                    })
                  }
                  options={[
                    {
                      value: 'Global',
                      label: 'Global',
                      disabled: !permissions.scopeFor('roles.manage')?.isGlobal,
                    },
                    {
                      value: 'Branch',
                      label: 'Branch',
                      disabled:
                        !permissions.scopeFor('roles.manage')?.isGlobal &&
                        !permissions.scopeFor('role_assignments.manage')?.isGlobal &&
                        !permissions.scopeFor('role_assignments.manage')?.branchIds?.length,
                    },
                    { value: 'Department', label: 'Department' },
                    {
                      value: 'DirectReports',
                      label: 'Direct reports',
                      disabled: !permissions.scopeFor('roles.manage')?.isGlobal,
                    },
                  ]}
                  placeholder="Scope"
                  clearable={false}
                />
                {grant.scope === 'Branch' || grant.scope === 'Department' ? (
                  <SearchSelect
                    disabled={grant.canEdit !== true}
                    value={grant.branchId || null}
                    onValueChange={(value) =>
                      update(index, {
                        branchId: value || '',
                        branchName: null,
                        departmentId: '',
                        departmentName: null,
                        roleId: '',
                        roleName: '',
                      })
                    }
                    loadOptions={loadBranchOptions}
                    initialOption={
                      grant.branchId
                        ? { value: grant.branchId, label: grant.branchName || 'Selected branch' }
                        : null
                    }
                    placeholder="Select branch"
                    searchPlaceholder="Search branches..."
                    clearable={false}
                  />
                ) : (
                  <div />
                )}
                {grant.scope === 'Department' ? (
                  <SearchSelect
                    value={grant.departmentId || null}
                    onValueChange={(value) =>
                      update(index, {
                        departmentId: value || '',
                        departmentName: null,
                        roleId: '',
                        roleName: '',
                      })
                    }
                    loadOptions={(query, signal) =>
                      loadDepartmentOptions(query, signal, grant.branchId || null)
                    }
                    initialOption={
                      grant.departmentId
                        ? {
                            value: grant.departmentId,
                            label: grant.departmentName || 'Selected department',
                          }
                        : null
                    }
                    placeholder="Select department"
                    searchPlaceholder="Search departments..."
                    disabled={grant.canEdit !== true || !grant.branchId}
                    clearable={false}
                  />
                ) : (
                  <div />
                )}
                <SearchSelect
                  key={`${grant.scope}:${grant.branchId}:${grant.departmentId}`}
                  value={grant.roleId || null}
                  onValueChange={(roleId) => update(index, { roleId: roleId || '', roleName: '' })}
                  loadOptions={(query, signal) =>
                    loadRoleOptions(
                      query,
                      signal,
                      grant.scope === 'Global'
                        ? null
                        : grant.scope === 'DirectReports'
                          ? employee?.branchId
                          : grant.branchId,
                      grant.scope === 'Department' ? grant.departmentId || null : null,
                      grant.scope === 'DirectReports',
                    )
                  }
                  initialOption={
                    grant.roleId ? { value: grant.roleId, label: grant.roleName } : null
                  }
                  placeholder="Select role"
                  searchPlaceholder="Search assignable roles..."
                  disabled={
                    grant.canEdit !== true ||
                    (grant.scope === 'DirectReports' && !employee?.branchId) ||
                    ((grant.scope === 'Branch' || grant.scope === 'Department') &&
                      !grant.branchId) ||
                    (grant.scope === 'Department' && !grant.departmentId)
                  }
                  clearable={false}
                />
                {grant.canEdit !== true && (
                  <p className="dialog-span-full text-xs text-muted-foreground">
                    {capability(grant.canEdit, grant.editDenialReason).reason}
                  </p>
                )}
                <Button
                  type="button"
                  variant="ghost"
                  size="icon-xs"
                  access={
                    !access.allowed ? access : capability(grant.canDelete, grant.deleteDenialReason)
                  }
                  aria-label="Remove role grant"
                  onClick={() =>
                    setAssignments((items) =>
                      items.filter((item, i) => i !== index || item.canDelete !== true),
                    )
                  }
                >
                  <Trash2 className="size-3.5" />
                </Button>
              </DialogGrid>
            ))}
          </DialogBody>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={requestClose}>
              Cancel
            </Button>
            <Button access={access} type="submit" disabled={rolesMutation.isPending}>
              {rolesMutation.isPending ? 'Saving…' : 'Save Access'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
