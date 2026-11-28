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
import { Label } from '@/components/ui/label';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { Switch } from '@/components/ui/switch';
import type { SeyalFeaturesAttendancePoliciesAttendancePolicyResponse } from '@/api/models';

type Option = { value: string; label: string };
interface AttendancePolicyDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onClearEditing: (policy: null) => void;
  editingPolicy: SeyalFeaturesAttendancePoliciesAttendancePolicyResponse | null;
  branchId: string;
  onBranchChange: (value: string) => void;
  fullDayHours: number;
  onFullDayHoursChange: (value: number) => void;
  halfDayHours: number;
  onHalfDayHoursChange: (value: number) => void;
  trackingMode: string;
  onTrackingModeChange: (value: string) => void;
  pingInterval: string;
  onPingIntervalChange: (value: string) => void;
  autoCheckout: boolean;
  onAutoCheckoutChange: (value: boolean) => void;
  error: string | null;
  trackingModeOptions: Option[];
  pingIntervalOptions: Option[];
  creating: boolean;
  updating: boolean;
  onSubmit: (event: React.SyntheticEvent<HTMLFormElement>) => void;
}

export function AttendancePolicyDialog(props: AttendancePolicyDialogProps) {
  const {
    open,
    onOpenChange,
    onClearEditing,
    editingPolicy,
    branchId,
    onBranchChange,
    fullDayHours,
    onFullDayHoursChange,
    halfDayHours,
    onHalfDayHoursChange,
    trackingMode,
    onTrackingModeChange,
    pingInterval,
    onPingIntervalChange,
    autoCheckout,
    onAutoCheckoutChange,
    error,
    trackingModeOptions,
    pingIntervalOptions,
    creating,
    updating,
    onSubmit,
  } = props;
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      branchId !== (editingPolicy?.branchId || '') ||
      fullDayHours !== (editingPolicy?.fullDayHours ?? 8) ||
      halfDayHours !== (editingPolicy?.halfDayHours ?? 4) ||
      trackingMode !== (editingPolicy?.trackingMode || trackingModeOptions[0]?.value || 'None') ||
      pingInterval !==
        (editingPolicy?.pingInterval || pingIntervalOptions[2]?.value || 'FifteenMinutes') ||
      autoCheckout !== (editingPolicy?.autoCheckoutOnMissingPings ?? false),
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
            {editingPolicy ? 'Edit Attendance Policy' : 'Create Attendance Policy'}
          </DialogTitle>
        </DialogHeader>

        <form onSubmit={onSubmit} className="dialog-form mt-2">
          <DialogBody>
            {error && (
              <Alert className="border border-destructive/30 bg-destructive-soft px-3 py-2 text-xs text-destructive">
                <AlertDescription>{error}</AlertDescription>
              </Alert>
            )}

            <div className="space-y-1.5">
              <Label className="text-xs text-foreground">Policy Scope</Label>
              <SearchSelect
                value={branchId || null}
                onValueChange={(val) => onBranchChange(val || '')}
                disabled={Boolean(
                  editingPolicy && (!editingPolicy.branchId || editingPolicy.isDefault),
                )}
                defaultOption={{ value: null, label: 'Organization-Wide Default (All Branches)' }}
                loadOptions={
                  createLookupLoaders(LookupContext.AttendancePolicyTarget).loadBranchOptions
                }
                initialOption={
                  branchId
                    ? {
                        value: branchId,
                        label: editingPolicy?.branchName || 'Selected branch',
                      }
                    : null
                }
                placeholder="Select policy scope..."
                className="h-9 w-full"
              />
            </div>

            <DialogGrid columns={2} className="gap-3">
              <div className="space-y-1.5">
                <Label className="text-xs text-foreground">Full Day Hours</Label>
                <NumberInput
                  min="1"
                  max="24"
                  value={fullDayHours}
                  onChange={(e) => onFullDayHoursChange(Number(e.target.value))}
                  className="border-border bg-background text-xs"
                />
              </div>
              <div className="space-y-1.5">
                <Label className="text-xs text-foreground">Half Day Hours</Label>
                <NumberInput
                  min="1"
                  max="24"
                  value={halfDayHours}
                  onChange={(e) => onHalfDayHoursChange(Number(e.target.value))}
                  className="border-border bg-background text-xs"
                />
              </div>
            </DialogGrid>

            <div className="space-y-1.5">
              <Label className="text-xs text-foreground">Location Tracking Mode</Label>
              <Select
                value={trackingMode}
                onValueChange={(val) => val && onTrackingModeChange(val)}
              >
                <SelectTrigger className="h-9 w-full border-border bg-background text-xs">
                  <SelectValue placeholder="Select tracking mode">
                    {trackingModeOptions.find((opt) => opt.value === trackingMode)?.label ||
                      'Select tracking mode'}
                  </SelectValue>
                </SelectTrigger>
                <SelectContent>
                  {trackingModeOptions.map((opt) => (
                    <SelectItem key={opt.value} value={opt.value} className="text-xs">
                      {opt.label}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>

            {trackingMode === 'Continuous' && (
              <div className="space-y-3 rounded-xl border border-border bg-secondary/50 p-3">
                <div className="space-y-1.5">
                  <Label className="text-xs text-foreground">Location Update Frequency</Label>
                  <Select
                    value={pingInterval}
                    onValueChange={(val) => val && onPingIntervalChange(val)}
                  >
                    <SelectTrigger className="h-9 w-full border-border bg-background text-xs">
                      <SelectValue placeholder="Select update frequency">
                        {pingIntervalOptions.find((opt) => opt.value === pingInterval)?.label ||
                          'Select update frequency'}
                      </SelectValue>
                    </SelectTrigger>
                    <SelectContent>
                      {pingIntervalOptions.map((opt) => (
                        <SelectItem key={opt.value} value={opt.value} className="text-xs">
                          {opt.label}
                        </SelectItem>
                      ))}
                    </SelectContent>
                  </Select>
                </div>

                <div className="flex items-center justify-between border-t border-border pt-2">
                  <div className="space-y-0.5">
                    <Label className="text-xs font-medium text-foreground">
                      Auto Clock-Out on Inactivity
                    </Label>
                    <p className="text-[11px] text-muted-foreground">
                      Automatically clock out if location updates cease
                    </p>
                  </div>
                  <Switch checked={autoCheckout} onCheckedChange={onAutoCheckoutChange} />
                </div>
              </div>
            )}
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
              {creating || updating ? 'Saving...' : editingPolicy ? 'Update Policy' : 'Save Policy'}
            </PermissionButton>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
