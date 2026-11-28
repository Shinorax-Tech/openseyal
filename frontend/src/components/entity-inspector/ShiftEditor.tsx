import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { NumberInput } from '@/components/common/NumberInput';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { usePermissions } from '@/hooks/usePermissions';
import { PermissionButton } from '@/components/auth/PermissionButton';
import { useState, type FormEvent } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { Plus, Trash2 } from '@/components/ui/icons';
import { useSeyalFeaturesAttendanceShiftsUpdateShiftEndpoint } from '@/api/endpoints/attendance-shifts/attendance-shifts';
import type {
  SeyalFeaturesAttendanceShiftsShiftResponse as Shift,
  SeyalFeaturesAttendanceShiftsUpdateShiftRequest as ShiftInput,
} from '@/api/models';
import { setConcurrencyToken } from '@/api/axios-client';

import { getErrorMessage } from '@/lib/errorUtils';
import { SearchSelect } from '@/components/common/SearchSelect';
import {
  DialogGrid,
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
import { Switch } from '@/components/ui/switch';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { toast } from '@/components/ui/toast';

const { loadBranchOptions } = createLookupLoaders(LookupContext.AttendancePolicyTarget);

export function ShiftEditor({ shift, onClose }: { shift: Shift; onClose: () => void }) {
  const client = useQueryClient();
  const { check } = usePermissions();
  const mutation = useSeyalFeaturesAttendanceShiftsUpdateShiftEndpoint();
  const [initialDraft] = useState<ShiftInput>({
    name: shift.name ?? '',
    branchId: shift.branchId,
    startTime: shift.startTime,
    endTime: shift.endTime,
    workingPeriods: shift.workingPeriods ?? [],
    expectedMinutes: shift.expectedMinutes,
    checkoutGraceMinutes: shift.checkoutGraceMinutes,
    maximumOpenMinutes: shift.maximumOpenMinutes,
    gracePeriodMinutes: shift.gracePeriodMinutes,
    isFlexibleHours: shift.isFlexibleHours,
    isRemoteAllowed: shift.isRemoteAllowed,
  });
  const [draft, setDraft] = useState<ShiftInput>(initialDraft);
  const [error, setError] = useState<string | null>(null);
  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (
      !check('attendance.manage', { branchId: shift.branchId, global: !shift.branchId }).allowed ||
      !check('attendance.manage', { branchId: draft.branchId, global: !draft.branchId }).allowed
    )
      return;
    if (!shift.id || !draft.name.trim()) return;
    setError(null);
    try {
      setConcurrencyToken(shift.id, shift.concurrencyToken);
      await mutation.mutateAsync({ id: shift.id, data: { ...draft, name: draft.name.trim() } });
      for (const path of ['/api/v1/shifts', `/api/v1/shifts/${shift.id}`, '/api/v1/employees'])
        void client.invalidateQueries({ queryKey: [path] });
      toast.add({ title: 'Shift updated', type: 'success' });
      onClose();
    } catch (error) {
      setError(getErrorMessage(error, 'Could not update shift.'));
    }
  };
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: JSON.stringify(draft) !== JSON.stringify(initialDraft),
    disabled: mutation.isPending,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader>
          <DialogTitle>Edit shift</DialogTitle>
        </DialogHeader>
        <form onSubmit={save} className="dialog-form">
          <DialogBody>
            {error && (
              <Alert variant="destructive">
                <AlertDescription>{error}</AlertDescription>
              </Alert>
            )}
            <div className="space-y-2">
              <Label htmlFor="inspector-shift-name">Name</Label>
              <Input
                id="inspector-shift-name"
                value={draft.name}
                onChange={(event) => setDraft({ ...draft, name: event.target.value })}
                maxLength={256}
                required
              />
            </div>
            <div className="space-y-2">
              <Label>Branch</Label>
              <SearchSelect
                value={draft.branchId ?? null}
                onValueChange={(value) => setDraft({ ...draft, branchId: value })}
                loadOptions={loadBranchOptions}
                defaultOption={{
                  value: null,
                  label: 'Organization-wide',
                  disabled: !check('attendance.manage', { global: true }).allowed,
                }}
                initialOption={
                  draft.branchId === shift.branchId && shift.branchId
                    ? { value: shift.branchId, label: shift.branchName || 'Selected branch' }
                    : null
                }
              />
            </div>
            <div className="flex items-center justify-between">
              <Label htmlFor="inspector-shift-flexible">Flexible hours</Label>
              <Switch
                id="inspector-shift-flexible"
                checked={draft.isFlexibleHours ?? false}
                onCheckedChange={(checked) => setDraft({ ...draft, isFlexibleHours: checked })}
              />
            </div>
            {!draft.isFlexibleHours && (
              <>
                <DialogGrid columns={2} className="gap-3">
                  {(['startTime', 'endTime'] as const).map((field) => (
                    <div key={field} className="space-y-2">
                      <Label htmlFor={`inspector-shift-${field}`}>
                        {field === 'startTime' ? 'Start time' : 'End time'}
                      </Label>
                      <Input
                        id={`inspector-shift-${field}`}
                        type="time"
                        step="1"
                        value={draft[field] ?? ''}
                        onChange={(event) =>
                          setDraft({ ...draft, [field]: event.target.value || undefined })
                        }
                      />
                    </div>
                  ))}
                </DialogGrid>
                <div className="space-y-3">
                  <div className="flex items-center justify-between">
                    <h3 className="text-sm font-medium">Working periods</h3>
                    <PermissionButton
                      permission="attendance.manage"
                      target={{ branchId: draft.branchId, global: !draft.branchId }}
                      type="button"
                      variant="outline"
                      size="sm"
                      onClick={() =>
                        setDraft({
                          ...draft,
                          workingPeriods: [
                            ...draft.workingPeriods,
                            {
                              startTime: draft.startTime ?? '09:00:00',
                              endTime: draft.endTime ?? '17:00:00',
                              startDayOffset: 0,
                              endDayOffset: 0,
                            },
                          ],
                        })
                      }
                    >
                      <Plus />
                      Add period
                    </PermissionButton>
                  </div>
                  {draft.workingPeriods.map((period, index) => (
                    <fieldset key={index} className="space-y-3 rounded-lg border p-3">
                      <legend className="px-1 text-xs">Period {index + 1}</legend>
                      <DialogGrid columns={2} className="gap-3">
                        {(['startTime', 'endTime', 'startDayOffset', 'endDayOffset'] as const).map(
                          (field) => {
                            const PeriodInput = field.endsWith('Time') ? Input : NumberInput;
                            return (
                              <div key={field} className="space-y-2">
                                <Label htmlFor={`period-${index}-${field}`}>
                                  {
                                    {
                                      startTime: 'Start time',
                                      endTime: 'End time',
                                      startDayOffset: 'Start day (0 = shift date)',
                                      endDayOffset: 'End day (0 = shift date)',
                                    }[field]
                                  }
                                </Label>
                                <PeriodInput
                                  id={`period-${index}-${field}`}
                                  {...(field.endsWith('Time') ? { type: 'time' as const } : {})}
                                  step={field.endsWith('Time') ? '1' : 1}
                                  min={field.endsWith('Time') ? undefined : 0}
                                  value={period[field] ?? ''}
                                  required
                                  onChange={(event) =>
                                    setDraft({
                                      ...draft,
                                      workingPeriods: draft.workingPeriods.map(
                                        (value, itemIndex) =>
                                          itemIndex === index
                                            ? {
                                                ...value,
                                                [field]: field.endsWith('Time')
                                                  ? event.target.value
                                                  : Number(event.target.value),
                                              }
                                            : value,
                                      ),
                                    })
                                  }
                                />
                              </div>
                            );
                          },
                        )}
                      </DialogGrid>
                      <Button
                        type="button"
                        variant="ghost"
                        size="sm"
                        onClick={() =>
                          setDraft({
                            ...draft,
                            workingPeriods: draft.workingPeriods.filter(
                              (_, itemIndex) => itemIndex !== index,
                            ),
                          })
                        }
                      >
                        <Trash2 />
                        Remove period
                      </Button>
                    </fieldset>
                  ))}
                </div>
              </>
            )}
            <DialogGrid columns={2} className="gap-3">
              {(
                [
                  ['expectedMinutes', 'Expected duration (minutes)', 1, 1440],
                  ['gracePeriodMinutes', 'Check-in grace (minutes)', 0, undefined],
                  ['checkoutGraceMinutes', 'Check-out grace (minutes)', 0, 1440],
                  ['maximumOpenMinutes', 'Maximum open session (minutes)', 1, 2880],
                ] as const
              ).map(([field, label, min, max]) => (
                <div key={field} className="space-y-2">
                  <Label htmlFor={`inspector-shift-${field}`}>{label}</Label>
                  <NumberInput
                    id={`inspector-shift-${field}`}
                    min={min}
                    max={max}
                    value={draft[field] ?? ''}
                    onChange={(event) =>
                      setDraft({
                        ...draft,
                        [field]:
                          event.target.value === ''
                            ? field === 'expectedMinutes'
                              ? null
                              : undefined
                            : Number(event.target.value),
                      })
                    }
                  />
                </div>
              ))}
            </DialogGrid>
            <div className="flex items-center justify-between">
              <Label htmlFor="inspector-shift-remote">Remote check-in allowed</Label>
              <Switch
                id="inspector-shift-remote"
                checked={draft.isRemoteAllowed ?? false}
                onCheckedChange={(checked) => setDraft({ ...draft, isRemoteAllowed: checked })}
              />
            </div>
          </DialogBody>
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              onClick={requestClose}
              disabled={mutation.isPending}
            >
              Cancel
            </Button>
            <PermissionButton
              permission="attendance.manage"
              target={{ branchId: draft.branchId, global: !draft.branchId }}
              type="submit"
              disabled={mutation.isPending}
            >
              {mutation.isPending ? 'Saving…' : 'Save changes'}
            </PermissionButton>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
