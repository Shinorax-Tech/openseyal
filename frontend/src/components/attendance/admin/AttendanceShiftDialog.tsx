import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { NumberInput } from '@/components/common/NumberInput';
import React from 'react';
import { PermissionButton } from '@/components/auth/PermissionButton';
import { SearchSelect } from '@/components/common/SearchSelect';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import {
  DialogGrid,
  DialogBody,
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Switch } from '@/components/ui/switch';
import type { SeyalFeaturesAttendanceShiftsShiftResponse } from '@/api/models';

interface AttendanceShiftDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onClearEditing: (shift: null) => void;
  editingShift: SeyalFeaturesAttendanceShiftsShiftResponse | null;
  shifts: SeyalFeaturesAttendanceShiftsShiftResponse[];
  name: string;
  onNameChange: (value: string) => void;
  branchId: string;
  onBranchChange: (value: string) => void;
  start: string;
  onStartChange: (value: string) => void;
  end: string;
  onEndChange: (value: string) => void;
  grace: number;
  onGraceChange: (value: number) => void;
  flexible: boolean;
  onFlexibleChange: (value: boolean) => void;
  remote: boolean;
  onRemoteChange: (value: boolean) => void;
  error: string | null;
  creating: boolean;
  updating: boolean;
  onSubmit: (event: React.SyntheticEvent<HTMLFormElement>) => void;
}

export function AttendanceShiftDialog(props: AttendanceShiftDialogProps) {
  const {
    open,
    onOpenChange,
    onClearEditing,
    editingShift,
    shifts,
    name,
    onNameChange,
    branchId,
    onBranchChange,
    start,
    onStartChange,
    end,
    onEndChange,
    grace,
    onGraceChange,
    flexible,
    onFlexibleChange,
    remote,
    onRemoteChange,
    error,
    creating,
    updating,
    onSubmit,
  } = props;
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      name !== (editingShift?.name || '') ||
      branchId !== (editingShift?.branchId || '') ||
      start !== (editingShift?.startTime || '09:00:00') ||
      end !== (editingShift?.endTime || '18:00:00') ||
      grace !== (editingShift?.gracePeriodMinutes ?? 15) ||
      flexible !== Boolean(editingShift?.isFlexibleHours) ||
      remote !== Boolean(editingShift?.isRemoteAllowed),
    disabled: creating || updating,
    onClose: () => {
      onOpenChange(false);
      onClearEditing(null);
    },
    active: open,
  });
  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader>
          <DialogTitle className="font-serif text-lg font-semibold text-foreground">
            {editingShift ? 'Edit Shift' : 'Create New Shift'}
          </DialogTitle>
        </DialogHeader>

        <form onSubmit={onSubmit} className="dialog-form mt-2">
          <DialogBody>
            {error && (
              <Alert className="border border-destructive/30 bg-destructive-soft px-3 py-2 text-xs text-destructive">
                <AlertDescription>{error}</AlertDescription>
              </Alert>
            )}
            {(editingShift?.employeeCount ?? 0) > 0 && (
              <Alert>
                <AlertDescription>
                  Updating timings will affect {editingShift?.employeeCount} active employee
                  schedules starting from their next calendar shift.
                </AlertDescription>
              </Alert>
            )}

            <div className="space-y-1.5">
              <Label className="text-xs text-foreground">Shift Name</Label>
              <Input
                placeholder="e.g., Morning Core Shift"
                value={name}
                onChange={(e) => onNameChange(e.target.value)}
                className="border-border bg-background text-xs"
                required
              />
            </div>

            <div className="space-y-1.5">
              <Label className="text-xs text-foreground">Branch</Label>
              <SearchSelect
                value={branchId || null}
                onValueChange={(value) => onBranchChange(value || '')}
                defaultOption={{ value: null, label: 'Organization-wide' }}
                loadOptions={
                  createLookupLoaders(LookupContext.AttendancePolicyTarget).loadBranchOptions
                }
                initialOption={
                  branchId
                    ? {
                        value: branchId,
                        label:
                          editingShift?.branchName ||
                          shifts.find((shift) => shift.branchId === branchId)?.branchName ||
                          'Selected branch',
                      }
                    : null
                }
                placeholder="Select a branch"
                className="w-full"
              />
            </div>

            <DialogGrid columns={2} className="gap-3">
              <div className="space-y-1.5">
                <Label className="text-xs text-foreground">Start Time</Label>
                <Input
                  type="time"
                  step="1"
                  value={start}
                  onChange={(e) => onStartChange(e.target.value)}
                  className="border-border bg-background text-xs"
                  required
                />
              </div>

              <div className="space-y-1.5">
                <Label className="text-xs text-foreground">End Time</Label>
                <Input
                  type="time"
                  step="1"
                  value={end}
                  onChange={(e) => onEndChange(e.target.value)}
                  className="border-border bg-background text-xs"
                  required
                />
              </div>
            </DialogGrid>

            <div className="space-y-1.5">
              <Label className="text-xs text-foreground">Grace Period (Minutes)</Label>
              <NumberInput
                min="0"
                max="120"
                value={grace}
                onChange={(e) => onGraceChange(Number(e.target.value))}
                className="border-border bg-background text-xs"
              />
            </div>

            <div className="space-y-2 border-t border-border pt-2">
              <div className="flex items-center justify-between">
                <Label className="text-xs text-foreground">Flexible Work Hours</Label>
                <Switch checked={flexible} onCheckedChange={onFlexibleChange} />
              </div>
              <div className="flex items-center justify-between">
                <Label className="text-xs text-foreground">Remote Check-In Allowed</Label>
                <Switch checked={remote} onCheckedChange={onRemoteChange} />
              </div>
            </div>
          </DialogBody>

          <DialogFooter className="pt-2">
            <Button
              type="button"
              variant="outline"
              onClick={requestClose}
              className="cursor-pointer border-border bg-card text-xs text-muted-foreground"
            >
              Cancel
            </Button>
            <PermissionButton
              permission="attendance.manage"
              type="submit"
              disabled={creating || updating}
              className="cursor-pointer bg-primary text-xs text-primary-foreground hover:bg-primary-hover"
            >
              {creating || updating ? 'Saving...' : editingShift ? 'Update Shift' : 'Create Shift'}
            </PermissionButton>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
