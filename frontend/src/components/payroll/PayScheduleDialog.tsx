import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState } from 'react';
import {
  SeyalDomainEnumsPayDayType as PayDay,
  SeyalDomainEnumsWorkingDaysCalculationType as WorkingDays,
  type SeyalFeaturesPayrollPaySchedulesCreatePayScheduleRequest as Draft,
  type SeyalFeaturesPayrollPaySchedulesPayScheduleResponse as Schedule,
} from '@/api/models';
import {
  seyalFeaturesPayrollPaySchedulesCreatePayScheduleEndpoint as createSchedule,
  seyalFeaturesPayrollPaySchedulesUpdatePayScheduleEndpoint as updateSchedule,
} from '@/api/endpoints/pay-schedules/pay-schedules';
import { NumberInput } from '@/components/common/NumberInput';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import {
  Dialog,
  DialogBody,
  DialogContent,
  DialogFooter,
  DialogGrid,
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
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { getFieldOptions } from '@/schema';

type EnumField =
  'payScheduleType' | 'payDay' | 'workingDaysCalculationType' | 'midMonthJoinBehavior';
export function PayScheduleDialog({
  record,
  readOnly = false,
  onClose,
  refresh,
}: {
  record?: Schedule;
  readOnly?: boolean;
  onClose: () => void;
  refresh: () => Promise<unknown>;
}) {
  const [initialDraft] = useState<Draft>(() => ({
    payScheduleType: record?.payScheduleType,
    payDay: record?.payDay,
    workingDaysCalculationType: record?.workingDaysCalculationType,
    midMonthJoinBehavior: record?.midMonthJoinBehavior,
    includeHolidays: record?.includeHolidays ?? false,
    includeWeekends: record?.includeWeekends ?? false,
  }));
  const [draft, setDraft] = useState<Draft>(initialDraft);
  const [initialPayDay] = useState(record?.customPayDay == null ? '' : String(record.customPayDay));
  const [payDay, setPayDay] = useState(initialPayDay);
  const [initialWorkingDays] = useState(
    record?.fixedWorkingDays == null ? '' : String(record.fixedWorkingDays),
  );
  const [workingDays, setWorkingDays] = useState(initialWorkingDays);
  const [initialCutoff] = useState(
    record?.deferralCutoffDay == null ? '' : String(record.deferralCutoffDay),
  );
  const [cutoff, setCutoff] = useState(initialCutoff);
  const [busy, setBusy] = useState(false);
  const validDay = (value: string) =>
    /^\d+$/.test(value) && Number(value) >= 1 && Number(value) <= 31;
  const invalid =
    !draft.payScheduleType ||
    !draft.payDay ||
    !draft.workingDaysCalculationType ||
    !draft.midMonthJoinBehavior ||
    (draft.payDay === PayDay.CustomDay && !validDay(payDay)) ||
    (draft.workingDaysCalculationType === WorkingDays.FixedWorkingDaysPerMonth &&
      !validDay(workingDays)) ||
    (!!cutoff && !validDay(cutoff)) ||
    (!!record && !record.concurrencyToken);
  const disabled = busy || readOnly;
  const save = async () => {
    if (invalid) return;
    setBusy(true);
    try {
      const data = {
        ...draft,
        customPayDay: draft.payDay === PayDay.CustomDay ? Number(payDay) : null,
        fixedWorkingDays:
          draft.workingDaysCalculationType === WorkingDays.FixedWorkingDaysPerMonth
            ? Number(workingDays)
            : null,
        deferralCutoffDay: cutoff ? Number(cutoff) : null,
      };
      if (record?.id && record.concurrencyToken)
        await updateSchedule(record.id, data, { headers: { 'If-Match': record.concurrencyToken } });
      else if (!record) await createSchedule(data);
      else throw new Error('Schedule version is unavailable.');
      await refresh();
      onClose();
      toast.add({ title: 'Pay schedule saved', type: 'success' });
    } catch (error) {
      toast.add({
        title: 'Could not save schedule',
        description: getErrorMessage(error, 'Please try again.'),
        type: 'error',
      });
    } finally {
      setBusy(false);
    }
  };
  const select = (field: EnumField, label: string) => {
    const options = getFieldOptions('PaySchedules', field);
    return (
      <div className="space-y-2">
        <Label>{label}</Label>
        <Select
          value={draft[field] ?? ''}
          disabled={disabled}
          onValueChange={(value) =>
            setDraft((current) => ({ ...current, [field]: value ?? undefined }))
          }
        >
          <SelectTrigger className="w-full" aria-label={label}>
            <SelectValue placeholder={`Select ${label.toLowerCase()}`}>
              {options.find((option) => option.value === draft[field])?.label}
            </SelectValue>
          </SelectTrigger>
          <SelectContent>
            {options.map((option) => (
              <SelectItem key={option.value} value={option.value}>
                {option.label}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>
    );
  };
  const dayInput = (
    id: string,
    label: string,
    value: string,
    onChange: (value: string) => void,
  ) => (
    <div className="space-y-2">
      <Label htmlFor={id}>{label}</Label>
      <NumberInput
        id={id}
        min={1}
        max={31}
        step={1}
        value={value}
        disabled={disabled}
        onChange={(event) => onChange(event.target.value)}
      />
    </div>
  );
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      !readOnly &&
      (JSON.stringify(draft) !== JSON.stringify(initialDraft) ||
        payDay !== initialPayDay ||
        workingDays !== initialWorkingDays ||
        cutoff !== initialCutoff),
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column" aria-describedby={undefined}>
        <DialogHeader>
          <DialogTitle>
            {readOnly ? 'Pay schedule' : record ? 'Edit pay schedule' : 'Add pay schedule'}
          </DialogTitle>
        </DialogHeader>
        <DialogBody>
          <DialogGrid columns={2}>
            {select('payScheduleType', 'Schedule type')}
            {select('payDay', 'Pay day')}
            {draft.payDay === PayDay.CustomDay &&
              dayInput('schedule-pay-day', 'Day of month', payDay, setPayDay)}
            {select('workingDaysCalculationType', 'Working days calculation')}
            {draft.workingDaysCalculationType === WorkingDays.FixedWorkingDaysPerMonth &&
              dayInput('schedule-working-days', 'Fixed working days', workingDays, setWorkingDays)}
            {select('midMonthJoinBehavior', 'Mid-month joining')}
            {dayInput('schedule-cutoff', 'Deferral cutoff day (optional)', cutoff, setCutoff)}
            <label className="flex items-center gap-2 text-sm">
              <Checkbox
                checked={!!draft.includeHolidays}
                disabled={disabled}
                onCheckedChange={(checked) => setDraft({ ...draft, includeHolidays: checked })}
              />
              Include holidays
            </label>
            <label className="flex items-center gap-2 text-sm">
              <Checkbox
                checked={!!draft.includeWeekends}
                disabled={disabled}
                onCheckedChange={(checked) => setDraft({ ...draft, includeWeekends: checked })}
              />
              Include weekends
            </label>
          </DialogGrid>
        </DialogBody>
        <DialogFooter>
          <Button variant="outline" disabled={busy} onClick={requestClose}>
            {readOnly ? 'Close' : 'Cancel'}
          </Button>
          {!readOnly && (
            <Button disabled={busy || invalid} onClick={() => void save()}>
              {busy ? 'Saving…' : 'Save'}
            </Button>
          )}
        </DialogFooter>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
