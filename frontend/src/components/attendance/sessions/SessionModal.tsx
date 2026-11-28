import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { usePermissions } from '@/hooks/usePermissions';
import { Clock } from '@/components/ui/icons';
import React, { useEffect, useMemo, useState } from 'react';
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
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { SearchSelect } from '@/components/common/SearchSelect';
import { DatePicker } from '@/components/common/DatePicker';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import {
  useSeyalFeaturesAttendanceSessionsCreateSessionEndpoint,
  getSeyalFeaturesAttendanceSessionsGetSessionsEndpointQueryKey,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { useQueryClient } from '@tanstack/react-query';
import { getErrorMessage } from '@/lib/errorUtils';
import { toast } from '@/components/ui/toast';

export const SessionModal: React.FC<{
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onSaved: () => void;
}> = ({ open, onOpenChange, onSaved }) => {
  const client = useQueryClient();
  const { check } = usePermissions();
  const create = useSeyalFeaturesAttendanceSessionsCreateSessionEndpoint();
  const [employeeId, setEmployeeId] = useState<string | null>(null);
  const [initialDate, setInitialDate] = useState('');
  const [date, setDate] = useState('');
  const [outDate, setOutDate] = useState('');
  const [inTime, setInTime] = useState('09:00');
  const [outTime, setOutTime] = useState('');
  const [reason, setReason] = useState('');
  const [error, setError] = useState('');

  const loadEmployeeOptions = React.useCallback(
    (search: string, signal?: AbortSignal) =>
      createLookupLoaders(LookupContext.SessionTarget, { date }).loadEmployeeOptions(
        search,
        signal,
      ),
    [date],
  );

  useEffect(() => {
    if (!open) return;
    const today = new Date();
    const todayLocal = `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, '0')}-${String(today.getDate()).padStart(2, '0')}`;
    setEmployeeId(null);
    setInitialDate(todayLocal);
    setDate(todayLocal);
    setOutDate(todayLocal);
    setInTime('09:00');
    setOutTime('');
    setReason('');
    setError('');
  }, [open]);

  const duration = useMemo(() => {
    if (!date || !inTime || !outTime) return null;
    const mins = Math.round(
      (new Date(`${outDate}T${outTime}:00`).getTime() -
        new Date(`${date}T${inTime}:00`).getTime()) /
        60000,
    );
    return mins > 0 ? mins : null;
  }, [date, outDate, inTime, outTime]);

  const submit = async (event: React.SyntheticEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!check('attendance.manage').allowed) return;
    setError('');
    if (!date || !inTime || !employeeId) {
      setError('Choose an employee, date, and check-in time.');
      return;
    }
    const trimmedReason = reason.trim();
    if (!trimmedReason) {
      setError('Enter a reason for this manual punch.');
      return;
    }
    if (outTime) {
      const checkInStamp = new Date(`${date}T${inTime}:00`);
      const checkOutStamp = new Date(`${outDate}T${outTime}:00`);
      if (checkOutStamp <= checkInStamp) {
        setError('Check-out must be after check-in.');
        return;
      }
    }
    try {
      await create.mutateAsync({
        data: {
          employeeId,
          date,
          checkInTime: inTime.length === 5 ? `${inTime}:00` : inTime,
          checkOutTime: outTime ? (outTime.length === 5 ? `${outTime}:00` : outTime) : null,
          checkOutDate: outTime ? outDate : null,
          reason: trimmedReason,
        },
      });
      await client.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceSessionsGetSessionsEndpointQueryKey(),
      });
      toast.add({ title: 'Session created', type: 'success' });
      onSaved();
      onOpenChange(false);
    } catch (e) {
      setError(getErrorMessage(e, 'Could not create the session.'));
    }
  };

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      Boolean(reason.trim() || employeeId || outTime) ||
      date !== initialDate ||
      outDate !== initialDate ||
      inTime !== '09:00',
    disabled: create.isPending,
    onClose: () => onOpenChange(false),
    active: open,
  });
  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader icon={<Clock />}>
          <DialogTitle>Add Punch Session</DialogTitle>
          <DialogDescription>Insert a manual attendance session.</DialogDescription>
        </DialogHeader>
        <form className="dialog-form" onSubmit={submit}>
          <DialogBody>
            <div className="space-y-1.5">
              <Label>Employee</Label>
              <SearchSelect
                value={employeeId}
                onValueChange={setEmployeeId}
                loadOptions={loadEmployeeOptions}
                placeholder="Select employee"
                searchPlaceholder="Search employees..."
                disabled={create.isPending}
              />
            </div>
            <DialogGrid columns={2} className="gap-3">
              <div className="space-y-1.5">
                <Label htmlFor="session-date">Check-in date</Label>
                <DatePicker
                  id="session-date"
                  value={date}
                  onChange={(v) => {
                    if (v) {
                      setDate(v);
                      if (v !== date) setEmployeeId(null);
                      if (!outTime) setOutDate(v);
                    }
                  }}
                  clearable={false}
                  disabled={create.isPending}
                />
              </div>
              <div className="space-y-1.5">
                <Label htmlFor="session-in-time">Check-in time</Label>
                <Input
                  id="session-in-time"
                  type="time"
                  value={inTime}
                  onChange={(e) => setInTime(e.target.value)}
                  disabled={create.isPending}
                  required
                />
              </div>
            </DialogGrid>
            <div className="space-y-1.5">
              <Label htmlFor="session-reason">Reason</Label>
              <Textarea
                id="session-reason"
                value={reason}
                onChange={(event) => setReason(event.target.value)}
                maxLength={2000}
                disabled={create.isPending}
                required
              />
            </div>
            <DialogGrid columns={2} className="gap-3">
              <div className="space-y-1.5">
                <Label htmlFor="session-out-date">Check-out date (optional)</Label>
                <DatePicker
                  id="session-out-date"
                  value={outDate}
                  onChange={(v) => v && setOutDate(v)}
                  clearable={false}
                  disabled={create.isPending}
                />
              </div>
              <div className="space-y-1.5">
                <Label htmlFor="session-out-time">Check-out time (optional)</Label>
                <Input
                  id="session-out-time"
                  type="time"
                  value={outTime}
                  onChange={(e) => setOutTime(e.target.value)}
                  disabled={create.isPending}
                />
              </div>
            </DialogGrid>
            {outTime && (
              <p className="text-xs text-muted-foreground">
                {duration
                  ? `Duration: ${Math.floor(duration / 60)}h ${duration % 60}m`
                  : 'Check-out must be later than check-in.'}
              </p>
            )}
            {error && (
              <p role="alert" className="text-sm text-destructive">
                {error}
              </p>
            )}
          </DialogBody>
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              onClick={requestClose}
              disabled={create.isPending}
            >
              Cancel
            </Button>
            <Button access={check('attendance.manage')} type="submit" disabled={create.isPending}>
              {create.isPending ? 'Creating…' : 'Create Session'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
};
