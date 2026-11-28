import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { getErrorMessage } from '@/lib/errorUtils';
import React, { useState, useEffect } from 'react';
import { GitFork, Loader2, AlertCircle, Building2, Layers, ArrowDown } from '@/components/ui/icons';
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
import { Badge } from '@/components/ui/badge';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { useSeyalFeaturesCoreHRDesignationsCreateDesignationEndpoint } from '@/api/endpoints/core-hr/core-hr';
import { SeyalFeaturesCoreHRDesignationsDesignationResponse } from '@/api/models';

interface AddSubordinateModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  parentDesignation: SeyalFeaturesCoreHRDesignationsDesignationResponse | null;
  branchName?: string;
  departmentName?: string;
  onSuccess: () => void;
}

export const AddSubordinateModal: React.FC<AddSubordinateModalProps> = ({
  open,
  onOpenChange,
  parentDesignation,
  branchName,
  departmentName,
  onSuccess,
}) => {
  const [title, setTitle] = useState('');
  const [error, setError] = useState<string | null>(null);

  const createMutation = useSeyalFeaturesCoreHRDesignationsCreateDesignationEndpoint();

  useEffect(() => {
    if (open) {
      setTitle('');
      setError(null);
    }
  }, [open, parentDesignation]);

  const parentTitle = parentDesignation?.title || 'Parent title missing';
  const parentLevel = parentDesignation?.level || 1;
  const childLevel = parentLevel + 1;

  const resolvedBranchName = branchName || parentDesignation?.branchName || 'Assigned Branch';
  const resolvedDeptName =
    departmentName || parentDesignation?.departmentName || 'Assigned Department';

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    const trimmedTitle = title.trim();
    if (!trimmedTitle) {
      setError('Designation title is required.');
      return;
    }

    if (
      !parentDesignation?.branchId ||
      !parentDesignation?.departmentId ||
      !parentDesignation?.id
    ) {
      setError('Missing parent designation context. Please select a valid parent.');
      return;
    }

    setError(null);

    try {
      await createMutation.mutateAsync({
        data: {
          title: trimmedTitle,
          departmentId: parentDesignation.departmentId,
          parentDesignationId: parentDesignation.id,
        },
      });

      onSuccess();
      onOpenChange(false);
    } catch (err: unknown) {
      setError(getErrorMessage(err, 'Failed to add subordinate designation.'));
    }
  };

  const isSaving = createMutation.isPending;

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: Boolean(title.trim()),
    disabled: isSaving,
    onClose: () => onOpenChange(false),
    active: open,
  });
  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent layout="one-column">
        <DialogHeader icon={<GitFork />}>
          <DialogTitle>Add Subordinate Role</DialogTitle>
          <DialogDescription>
            Create a direct report designation under{' '}
            <strong className="text-foreground">{parentTitle}</strong>.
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

            {/* Context Hierarchy Preview Card */}
            <div className="space-y-2.5 rounded-xl border border-border bg-muted/40 p-3.5">
              <div className="flex items-center justify-between text-xs">
                <div className="flex items-center gap-1.5 truncate font-bold text-foreground">
                  <span className="truncate">{parentTitle}</span>
                  <Badge
                    variant="outline"
                    className="shrink-0 bg-background px-1.5 py-0 text-[10px] font-bold"
                  >
                    Level {parentLevel}
                  </Badge>
                </div>
                <span className="shrink-0 text-[10px] font-medium tracking-wider text-muted-foreground uppercase">
                  Reporting To
                </span>
              </div>

              <div className="flex items-center gap-2 border-t border-border/60 pt-1 text-[11px] text-muted-foreground">
                <div className="flex items-center gap-1 truncate">
                  <Layers className="h-3 w-3 shrink-0 text-primary" />
                  <span className="truncate font-medium text-foreground">{resolvedDeptName}</span>
                </div>
                <span>•</span>
                <div className="flex items-center gap-1 truncate">
                  <Building2 className="h-3 w-3 shrink-0 text-muted-foreground" />
                  <span className="truncate">{resolvedBranchName}</span>
                </div>
              </div>

              <div className="flex items-center justify-between border-t border-border/60 pt-1 text-xs">
                <span className="flex items-center gap-1 text-[11px] text-muted-foreground">
                  <ArrowDown className="h-3.5 w-3.5 text-primary" />
                  <span>New Subordinate Placement:</span>
                </span>
                <Badge
                  variant="secondary"
                  className="border-primary/20 bg-primary/10 text-xs font-bold text-primary"
                >
                  Level {childLevel}
                </Badge>
              </div>
            </div>

            {/* Single input: Designation Title */}
            <div className="space-y-1.5">
              <Label htmlFor="subordinate-title" className="text-xs font-semibold">
                Subordinate Designation Title *
              </Label>
              <Input
                id="subordinate-title"
                placeholder="e.g. Senior Software Engineer, Associate Lead"
                value={title}
                onChange={(e) => setTitle(e.target.value)}
                required
                autoFocus
                className="h-9 text-xs"
              />
              <p className="text-[11px] text-muted-foreground">
                Inherits the department ({resolvedDeptName}) and branch of its parent role.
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
            <Button
              type="submit"
              size="sm"
              disabled={isSaving || !title.trim()}
              className="cursor-pointer gap-1.5 text-xs font-semibold shadow-xs"
            >
              {isSaving ? (
                <>
                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  <span>Adding Subordinate...</span>
                </>
              ) : (
                <>
                  <GitFork className="h-3.5 w-3.5" />
                  <span>Create Subordinate</span>
                </>
              )}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
};
