import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { getErrorStatus } from '@/lib/errorUtils';
import { getErrorMessage } from '@/lib/errorUtils';
import { usePermissions } from '@/hooks/usePermissions';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { PermissionButton } from '@/components/auth/PermissionButton';
import React, { useState, useEffect } from 'react';
import {
  Layers,
  Loader2,
  Save,
  AlertCircle,
  Building2,
  AlertTriangle,
} from '@/components/ui/icons';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogDescription,
  DialogFooter,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { SearchSelect } from '@/components/common/SearchSelect';
import {
  useSeyalFeaturesCoreHRDepartmentsCreateDepartmentEndpoint,
  useSeyalFeaturesCoreHRDepartmentsUpdateDepartmentEndpoint,
} from '@/api/endpoints/core-hr/core-hr';
import { SeyalFeaturesCoreHRDepartmentsDepartmentResponse } from '@/api/models';
import { setConcurrencyToken } from '@/api/axios-client';

const { loadBranchOptions } = createLookupLoaders(LookupContext.DepartmentTarget);

export interface DepartmentModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  department: SeyalFeaturesCoreHRDepartmentsDepartmentResponse | null;
  existingDepartments?: SeyalFeaturesCoreHRDepartmentsDepartmentResponse[];
  existingNames?: string[];
  defaultBranchId?: string;
  defaultBranchName?: string;
  onSuccess: () => void;
}

export const DepartmentModal: React.FC<DepartmentModalProps> = ({
  open,
  onOpenChange,
  department,
  existingDepartments = [],
  existingNames = [],
  defaultBranchId,
  defaultBranchName,
  onSuccess,
}) => {
  const { check } = usePermissions();
  const isEditing = Boolean(department?.id);
  const [name, setName] = useState('');
  const [branchId, setBranchId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const createMutation = useSeyalFeaturesCoreHRDepartmentsCreateDepartmentEndpoint();
  const updateMutation = useSeyalFeaturesCoreHRDepartmentsUpdateDepartmentEndpoint();

  useEffect(() => {
    if (open) {
      if (department) {
        setName(department.name || '');
        setBranchId(department.branchId || defaultBranchId || null);
      } else {
        setName('');
        setBranchId(defaultBranchId || null);
      }
      setError(null);
    }
  }, [department, defaultBranchId, open]);

  const isBranchChanged =
    isEditing && Boolean(department?.branchId) && department?.branchId !== branchId;

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (
      !check('departments.manage', {
        branchId: department?.branchId ?? branchId,
        departmentId: department?.id,
      }).allowed
    )
      return;
    const trimmed = name.trim();
    if (!trimmed) {
      setError('Department name is required.');
      return;
    }

    if (!branchId) {
      setError('Please select an office branch for this department.');
      return;
    }

    const isDup =
      existingDepartments.length > 0
        ? existingDepartments.some(
            (d) =>
              d.branchId === branchId &&
              d.id !== department?.id &&
              d.name?.toLowerCase() === trimmed.toLowerCase(),
          )
        : existingNames.some(
            (n) =>
              n.toLowerCase() === trimmed.toLowerCase() &&
              n.toLowerCase() !== department?.name?.toLowerCase(),
          );

    if (isDup) {
      setError(`A department named "${trimmed}" already exists in the selected branch.`);
      return;
    }

    setError(null);

    try {
      if (isEditing && department?.id) {
        if (department.concurrencyToken) {
          setConcurrencyToken(department.id, department.concurrencyToken);
        }
        await updateMutation.mutateAsync({
          id: department.id,
          data: {
            name: trimmed,
            branchId,
          },
        });
      } else {
        await createMutation.mutateAsync({
          data: {
            name: trimmed,
            branchId,
          },
        });
      }

      onSuccess();
      onOpenChange(false);
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412) {
        setError('Conflict: Department was modified by another administrator. Please refresh.');
      } else if (getErrorStatus(err) === 409) {
        setError(
          getErrorMessage(
            err,
            'Cannot change branch: Active employees are currently assigned to this department. Reassign them first.',
          ),
        );
      } else {
        setError(getErrorMessage(err, 'Failed to save department.'));
      }
    }
  };

  const isSaving = createMutation.isPending || updateMutation.isPending;

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      name !== (department?.name || '') ||
      branchId !== (department?.branchId || defaultBranchId || null),
    disabled: isSaving,
    onClose: () => onOpenChange(false),
    active: open,
  });
  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader icon={<Layers />}>
          <DialogTitle>{isEditing ? 'Edit Department' : 'Create New Department'}</DialogTitle>
          <DialogDescription>
            {isEditing
              ? 'Update operational division title and branch placement.'
              : 'Add an organizational division scoped to a specific branch.'}
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={handleSubmit} className="dialog-form py-2">
          <DialogBody>
            {error && (
              <Alert variant="destructive">
                <AlertCircle className="size-4" />
                <AlertDescription>{error}</AlertDescription>
              </Alert>
            )}

            {/* SearchSelect for Branch */}
            <div className="space-y-1.5">
              <Label
                htmlFor="modal-dept-branch"
                className="flex items-center gap-1.5 text-xs font-semibold"
              >
                <Building2 className="h-3.5 w-3.5 text-primary" />
                <span>Assigned Branch *</span>
              </Label>
              <SearchSelect
                id="modal-dept-branch"
                value={branchId}
                onValueChange={setBranchId}
                loadOptions={loadBranchOptions}
                initialOption={
                  branchId
                    ? {
                        value: branchId,
                        label: department?.branchName || defaultBranchName || 'Selected Branch',
                      }
                    : null
                }
                placeholder="Select office branch..."
                searchPlaceholder="Search branch by name or code..."
                emptyText="No branch locations found."
                icon={Building2}
                clearable={false}
                className="h-9 w-full text-xs"
              />
              {isBranchChanged && (
                <div className="mt-1.5 flex items-start gap-1.5 rounded-lg border border-warning/20 bg-warning-soft p-2 text-[11px] text-warning">
                  <AlertTriangle className="mt-0.5 h-3.5 w-3.5 shrink-0" />
                  <span>
                    Moving this department to another branch will fail if active employees are
                    currently assigned to it.
                  </span>
                </div>
              )}
            </div>

            <div className="space-y-1.5">
              <Label htmlFor="modal-dept-name" className="text-xs font-semibold">
                Department Name *
              </Label>
              <Input
                id="modal-dept-name"
                placeholder="e.g. Engineering, People Operations, Sales"
                value={name}
                onChange={(e) => setName(e.target.value)}
                required
                className="h-9 text-xs"
              />
            </div>
          </DialogBody>

          <DialogFooter className="pt-2">
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={requestClose}
              className="cursor-pointer text-xs"
            >
              Cancel
            </Button>
            <PermissionButton
              permission="departments.manage"
              target={{ branchId: department?.branchId ?? branchId, departmentId: department?.id }}
              type="submit"
              size="sm"
              disabled={isSaving || !name.trim() || !branchId}
              className="cursor-pointer gap-1.5 text-xs font-semibold shadow-xs"
            >
              {isSaving ? (
                <>
                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  <span>Saving...</span>
                </>
              ) : (
                <>
                  <Save className="h-3.5 w-3.5" />
                  <span>{isEditing ? 'Save Changes' : 'Create Department'}</span>
                </>
              )}
            </PermissionButton>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
};
