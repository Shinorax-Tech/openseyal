import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { getErrorStatus } from '@/lib/errorUtils';
import { getErrorMessage } from '@/lib/errorUtils';
import { usePermissions } from '@/hooks/usePermissions';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { PermissionButton } from '@/components/auth/PermissionButton';
import React, { useState, useEffect, useMemo, useCallback } from 'react';
import {
  Network,
  Loader2,
  Save,
  AlertCircle,
  Building2,
  Layers,
  GitFork,
} from '@/components/ui/icons';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { SearchSelect } from '@/components/common/SearchSelect';
import {
  useSeyalFeaturesCoreHRDesignationsCreateDesignationEndpoint,
  useSeyalFeaturesCoreHRDesignationsUpdateDesignationEndpoint,
} from '@/api/endpoints/core-hr/core-hr';
import { SeyalFeaturesCoreHRDesignationsDesignationResponse } from '@/api/models';
import { wouldCreateCycle } from '@/lib/hierarchyCycleDetection';
import { setConcurrencyToken } from '@/api/axios-client';
import { loadDesignationOptions } from '@/api/searchLoaders';

const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
  LookupContext.DesignationTarget,
);

interface DesignationModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  designation: SeyalFeaturesCoreHRDesignationsDesignationResponse | null;
  defaultParentId?: string | null;
  defaultDepartmentId?: string | null;
  allDesignations: SeyalFeaturesCoreHRDesignationsDesignationResponse[];
  defaultBranchId?: string;
  defaultBranchName?: string;
  onSuccess: () => void;
}

export const DesignationModal: React.FC<DesignationModalProps> = ({
  open,
  onOpenChange,
  designation,
  defaultParentId,
  defaultDepartmentId,
  allDesignations,
  defaultBranchId,
  defaultBranchName,
  onSuccess,
}) => {
  const { check } = usePermissions();
  const isEditing = Boolean(designation?.id);
  const [title, setTitle] = useState('');
  const [branchId, setBranchId] = useState<string | null>(null);
  const [departmentId, setDepartmentId] = useState<string | null>(null);
  const [parentDesignationId, setParentDesignationId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const createMutation = useSeyalFeaturesCoreHRDesignationsCreateDesignationEndpoint();
  const updateMutation = useSeyalFeaturesCoreHRDesignationsUpdateDesignationEndpoint();

  useEffect(() => {
    if (open) {
      if (designation) {
        setTitle(designation.title || '');
        setBranchId(designation.branchId || defaultBranchId || null);
        setDepartmentId(designation.departmentId || defaultDepartmentId || null);
        setParentDesignationId(designation.parentDesignationId || null);
      } else {
        setTitle('');
        const resolvedBranchId = defaultBranchId || null;
        setBranchId(resolvedBranchId);
        setDepartmentId(defaultDepartmentId || null);
        setParentDesignationId(defaultParentId || null);
      }
      setError(null);
    }
  }, [designation, defaultParentId, defaultDepartmentId, defaultBranchId, open]);

  const handleBranchChange = (newBranchId: string | null) => {
    setBranchId(newBranchId);
    setDepartmentId(null);
    setParentDesignationId(null);
  };

  const handleDepartmentChange = (newDeptId: string | null) => {
    setDepartmentId(newDeptId);
    setParentDesignationId(null);
  };

  const loadParents = useCallback(
    async (query: string, signal?: AbortSignal) => {
      if (!departmentId) return [];
      const options = await loadDesignationOptions(query, signal, departmentId);
      return options.filter((option) => {
        if (designation?.id && option.value === designation.id) return false;
        return !(
          isEditing &&
          designation?.id &&
          wouldCreateCycle(designation.id, option.value, allDesignations)
        );
      });
    },
    [allDesignations, departmentId, designation, isEditing],
  );

  const parentInitialOption = useMemo(() => {
    if (!parentDesignationId) return null;
    const parent = allDesignations.find((item) => item.id === parentDesignationId);
    return { value: parentDesignationId, label: parent?.title || 'Existing designation' };
  }, [allDesignations, parentDesignationId]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!check('designations.manage', { branchId, departmentId }).allowed) return;
    const trimmedTitle = title.trim();
    if (!trimmedTitle) {
      setError('Designation title is required.');
      return;
    }

    if (!branchId) {
      setError('Please select an office branch for this designation.');
      return;
    }

    if (!departmentId) {
      setError('Please select a department for this designation.');
      return;
    }

    // Client-side cycle detection if editing
    if (isEditing && designation?.id && parentDesignationId) {
      if (wouldCreateCycle(designation.id, parentDesignationId, allDesignations)) {
        setError(
          'Cannot assign parent: A designation cannot report to itself or to any of its own subordinate roles.',
        );
        return;
      }
    }

    setError(null);

    try {
      if (isEditing && designation?.id) {
        if (designation.concurrencyToken) {
          setConcurrencyToken(designation.id, designation.concurrencyToken);
        }
        await updateMutation.mutateAsync({
          id: designation.id,
          data: {
            title: trimmedTitle,
            parentDesignationId,
          },
        });
      } else {
        await createMutation.mutateAsync({
          data: {
            departmentId,
            title: trimmedTitle,
            parentDesignationId,
          },
        });
      }

      onSuccess();
      onOpenChange(false);
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412) {
        setError('Conflict: Designation was modified by another administrator. Please refresh.');
      } else if (getErrorStatus(err) === 409) {
        setError(
          getErrorMessage(
            err,
            'Circular dependency detected: Target designation cannot be placed under its descendant.',
          ),
        );
      } else {
        setError(getErrorMessage(err, 'Failed to save designation.'));
      }
    }
  };

  const isSaving = createMutation.isPending || updateMutation.isPending;

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      title !== (designation?.title || '') ||
      branchId !== (designation?.branchId || defaultBranchId || null) ||
      departmentId !== (designation?.departmentId || defaultDepartmentId || null) ||
      parentDesignationId !==
        (designation ? designation.parentDesignationId || null : defaultParentId || null),
    disabled: isSaving,
    onClose: () => onOpenChange(false),
    active: open,
  });
  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader icon={<Network />}>
          <DialogTitle>
            {isEditing ? 'Edit Designation Role' : 'Create Job Designation'}
          </DialogTitle>
        </DialogHeader>

        <form onSubmit={handleSubmit} className="dialog-form py-2">
          <DialogBody>
            {error && (
              <Alert variant="destructive">
                <AlertCircle className="size-4" />
                <AlertDescription>{error}</AlertDescription>
              </Alert>
            )}

            {/* Branch SearchSelect */}
            <div className="space-y-1.5">
              <Label
                htmlFor="desig-branch-select"
                className="flex items-center gap-1.5 text-xs font-semibold"
              >
                <Building2 className="h-3.5 w-3.5 text-primary" />
                <span>Assigned Branch *</span>
              </Label>
              <SearchSelect
                id="desig-branch-select"
                value={branchId}
                onValueChange={handleBranchChange}
                loadOptions={loadBranchOptions}
                initialOption={
                  branchId
                    ? {
                        value: branchId,
                        label: designation?.branchName || defaultBranchName || 'Selected branch',
                      }
                    : null
                }
                disabled={isEditing}
                placeholder="Select office branch..."
                searchPlaceholder="Search branch by name or code..."
                emptyText="No branch locations found."
                icon={Building2}
                clearable={false}
                className="h-9 w-full text-xs"
              />
              {isEditing && (
                <p className="text-[11px] text-muted-foreground">
                  Branch assignment is fixed for existing designations.
                </p>
              )}
            </div>

            {/* Department SearchSelect */}
            <div className="space-y-1.5">
              <Label
                htmlFor="desig-dept-select"
                className="flex items-center gap-1.5 text-xs font-semibold"
              >
                <Layers className="h-3.5 w-3.5 text-primary" />
                <span>Department *</span>
              </Label>
              <SearchSelect
                id="desig-dept-select"
                value={departmentId}
                onValueChange={handleDepartmentChange}
                loadOptions={(query, signal) => loadDepartmentOptions(query, signal, branchId)}
                initialOption={
                  departmentId
                    ? {
                        value: departmentId,
                        label: designation?.departmentName || 'Selected department',
                      }
                    : null
                }
                disabled={!branchId || isEditing}
                placeholder={branchId ? 'Select department...' : 'Select branch first'}
                searchPlaceholder="Search departments in this branch..."
                emptyText={
                  branchId ? 'No departments found in this branch.' : 'Select a branch first.'
                }
                icon={Layers}
                clearable={false}
                className="h-9 w-full text-xs"
              />
              {isEditing && (
                <p className="text-[11px] text-muted-foreground">
                  Department assignment is fixed for existing designations.
                </p>
              )}
            </div>

            {/* Designation Title */}
            <div className="space-y-1.5">
              <Label htmlFor="desig-title" className="text-xs font-semibold">
                Designation Title *
              </Label>
              <Input
                id="desig-title"
                placeholder="e.g. Lead Architect, Senior Backend Engineer"
                value={title}
                onChange={(e) => setTitle(e.target.value)}
                required
                className="h-9 text-xs"
              />
            </div>

            {/* Reports To (Parent Designation) SearchSelect */}
            <div className="space-y-1.5">
              <Label
                htmlFor="desig-parent-select"
                className="flex items-center gap-1.5 text-xs font-semibold"
              >
                <GitFork className="h-3.5 w-3.5 text-primary" />
                <span>Reports To (Same Department Ladder)</span>
              </Label>
              <SearchSelect
                id="desig-parent-select"
                value={parentDesignationId}
                onValueChange={setParentDesignationId}
                loadOptions={loadParents}
                initialOption={parentInitialOption}
                disabled={!departmentId}
                placeholder={
                  departmentId ? 'None (Department Root / Head)' : 'Select department first'
                }
                defaultOption={{ value: null, label: 'None (Department Root / Head)' }}
                searchPlaceholder="Search parent role within department..."
                emptyText={
                  departmentId
                    ? 'No parent roles available in this department.'
                    : 'Select a department first.'
                }
                icon={Network}
                className="h-9 w-full text-xs"
              />
              <p className="text-[11px] text-muted-foreground">
                Designation hierarchies are strictly internal to their department.
              </p>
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
              permission="designations.manage"
              target={{ branchId, departmentId }}
              type="submit"
              size="sm"
              disabled={isSaving || !title.trim() || !branchId || !departmentId}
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
                  <span>{isEditing ? 'Save Changes' : 'Create Role'}</span>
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
