import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import React from 'react';
import { PermissionButton } from '@/components/auth/PermissionButton';
import { SearchSelect } from '@/components/common/SearchSelect';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { Button } from '@/components/ui/button';
import { DatePicker } from '@/components/common/DatePicker';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import type { SeyalFeaturesAttendancePublicHolidaysPublicHolidayResponse } from '@/api/models';

type Option = { value: string; label: string };
interface PublicHolidayDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onClearEditing: (holiday: null) => void;
  editingHoliday: SeyalFeaturesAttendancePublicHolidaysPublicHolidayResponse | null;
  onSubmit: (event: React.SyntheticEvent<HTMLFormElement>) => void;
  name: string;
  onNameChange: (value: string) => void;
  date: string;
  defaultDate: string;
  onDateChange: (value: string) => void;
  type: string;
  onTypeChange: (value: string) => void;
  typeOptions: Option[];
  branchId: string;
  onBranchChange: (value: string) => void;
  creating: boolean;
  updating: boolean;
}

export function PublicHolidayDialog(props: PublicHolidayDialogProps) {
  const {
    open,
    onOpenChange,
    onClearEditing,
    editingHoliday,
    onSubmit,
    name,
    onNameChange,
    date,
    defaultDate,
    onDateChange,
    type,
    onTypeChange,
    typeOptions,
    branchId,
    onBranchChange,
    creating,
    updating,
  } = props;
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      name !== (editingHoliday?.name || '') ||
      date !== (editingHoliday ? editingHoliday.date || '' : defaultDate) ||
      type !==
        (editingHoliday?.type || typeOptions[0]?.value || (editingHoliday ? '' : 'Mandatory')) ||
      branchId !== (editingHoliday?.branchId || ''),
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
            {editingHoliday ? 'Edit Public Holiday' : 'Add Public Holiday'}
          </DialogTitle>
        </DialogHeader>

        <form onSubmit={onSubmit} className="dialog-form mt-2">
          <DialogBody>
            <div className="space-y-1.5">
              <Label className="text-xs text-foreground">Holiday Name</Label>
              <Input
                placeholder="e.g., Republic Day"
                value={name}
                onChange={(e) => onNameChange(e.target.value)}
                className="border-border bg-background text-xs"
                required
              />
            </div>

            <div className="space-y-1.5">
              <Label className="text-xs text-foreground">Date</Label>
              <DatePicker
                value={date}
                onChange={(value) => onDateChange(value || '')}
                clearable={false}
                className="border-border bg-background text-xs"
              />
            </div>

            <div className="space-y-1.5">
              <Label className="text-xs text-foreground">Holiday Type</Label>
              <Select value={type} onValueChange={(val) => val && onTypeChange(val)}>
                <SelectTrigger className="h-9 w-full border-border bg-background text-xs">
                  <SelectValue placeholder="Select holiday type">
                    {typeOptions.find((opt) => opt.value === type)?.label || 'Select holiday type'}
                  </SelectValue>
                </SelectTrigger>
                <SelectContent>
                  {typeOptions.map((opt) => (
                    <SelectItem key={opt.value} value={opt.value} className="text-xs">
                      {opt.label}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>

            <div className="space-y-1.5">
              <Label className="text-xs text-foreground">Regional Branch Scope</Label>
              <SearchSelect
                value={branchId || null}
                onValueChange={(val) => onBranchChange(val || '')}
                defaultOption={{ value: null, label: 'All Branches (Nationwide Mandatory)' }}
                loadOptions={
                  createLookupLoaders(LookupContext.PublicHolidayTarget).loadBranchOptions
                }
                initialOption={
                  branchId
                    ? {
                        value: branchId,
                        label: editingHoliday?.branchName || 'Selected branch',
                      }
                    : null
                }
                placeholder="Select branch scope..."
                className="h-9 w-full"
              />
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
              permission="public_holidays.manage"
              type="submit"
              disabled={creating || updating}
              className="cursor-pointer bg-primary text-xs text-primary-foreground hover:bg-primary-hover"
            >
              {creating || updating
                ? 'Saving...'
                : editingHoliday
                  ? 'Update Holiday'
                  : 'Add Holiday'}
            </PermissionButton>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
