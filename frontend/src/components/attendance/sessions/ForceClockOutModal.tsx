import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { getErrorStatus } from '@/lib/errorUtils';
import { capability } from '@/lib/access/permissions';
import { LogOut } from '@/components/ui/icons';
import React, { useEffect, useState } from 'react';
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
import { DatePicker } from '@/components/common/DatePicker';
import { toast } from '@/components/ui/toast';
import {
  useSeyalFeaturesAttendanceSessionsManagerClockOutEndpoint,
  getSeyalFeaturesAttendanceSessionsGetSessionsEndpointQueryKey,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { setConcurrencyToken } from '@/api/axios-client';
import { useQueryClient } from '@tanstack/react-query';
import { getErrorMessage } from '@/lib/errorUtils';
import type { SeyalFeaturesAttendanceSessionsSessionResponse } from '@/api/models';

export const ForceClockOutModal: React.FC<{
  open: boolean;
  onOpenChange: (open: boolean) => void;
  session: SeyalFeaturesAttendanceSessionsSessionResponse | null;
  onSaved: () => void;
}> = ({ open, onOpenChange, session, onSaved }) => {
  const client = useQueryClient();
  const clockOut = useSeyalFeaturesAttendanceSessionsManagerClockOutEndpoint();
  const [initialClockOut, setInitialClockOut] = useState({ date: '', time: '' });
  const [date, setDate] = useState('');
  const [time, setTime] = useState('');
  const [reason, setReason] = useState('');
  const [error, setError] = useState('');
  useEffect(() => {
    if (open && session?.checkIn) {
      const d = new Date();
      const date = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
      const time = `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`;
      setInitialClockOut({ date, time });
      setDate(date);
      setTime(time);
      setReason('');
      setError('');
    }
  }, [open, session]);
  const save = async (e: React.SyntheticEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (!session?.canEdit || !session.id) return;
    const trimmedReason = reason.trim();
    if (!trimmedReason) {
      setError('Reason is required.');
      return;
    }
    const checkOut = new Date(`${date}T${time}:00`);
    if (!date || !time || checkOut <= new Date(session.checkIn || 0)) {
      setError('Clock-out must be after clock-in.');
      return;
    }
    try {
      if (session.concurrencyToken) setConcurrencyToken(session.id, session.concurrencyToken);
      await clockOut.mutateAsync({
        id: session.id,
        data: {
          reason: trimmedReason,
          checkOutDate: date,
          checkOutTime: time.length === 5 ? `${time}:00` : time,
        },
      });
      await client.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceSessionsGetSessionsEndpointQueryKey(),
      });
      toast.add({ title: 'Session closed', type: 'success' });
      onSaved();
      onOpenChange(false);
    } catch (err) {
      setError(getErrorMessage(err, 'Could not close this session.'));
      if (getErrorStatus(err) === 412) {
        await client.invalidateQueries({
          queryKey: getSeyalFeaturesAttendanceSessionsGetSessionsEndpointQueryKey(),
        });
        setError('Another administrator updated this session. Refresh and retry.');
      }
    }
  };
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      Boolean(reason.trim()) || date !== initialClockOut.date || time !== initialClockOut.time,
    disabled: clockOut.isPending,
    onClose: () => onOpenChange(false),
    active: open,
  });
  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent layout="one-column">
        <DialogHeader icon={<LogOut />}>
          <DialogTitle>Force Clock-Out</DialogTitle>
          <DialogDescription>
            Close the active session for {session?.employeeName || 'this employee'}.
          </DialogDescription>
        </DialogHeader>
        <form onSubmit={save} className="dialog-form">
          <DialogBody>
            <DialogGrid columns={2} className="gap-3">
              <div className="space-y-1.5">
                <Label htmlFor="force-clock-out-date">Clock-out date</Label>
                <DatePicker
                  id="force-clock-out-date"
                  value={date}
                  onChange={(value) => setDate(value || '')}
                  clearable={false}
                  disabled={clockOut.isPending}
                />
              </div>
              <div className="space-y-1.5">
                <Label htmlFor="force-clock-out-time">Clock-out time</Label>
                <Input
                  id="force-clock-out-time"
                  type="time"
                  value={time}
                  onChange={(e) => setTime(e.target.value)}
                  disabled={clockOut.isPending}
                  required
                />
              </div>
            </DialogGrid>
            <div className="space-y-1.5">
              <Label htmlFor="force-clock-out-reason">Reason</Label>
              <Textarea
                id="force-clock-out-reason"
                value={reason}
                onChange={(e) => setReason(e.target.value)}
                placeholder="Reason for force clock-out"
                maxLength={2000}
                disabled={clockOut.isPending}
                required
              />
            </div>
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
              disabled={clockOut.isPending}
            >
              Cancel
            </Button>
            <Button
              access={capability(session?.canEdit, session?.editDenialReason)}
              type="submit"
              disabled={clockOut.isPending}
            >
              {clockOut.isPending ? 'Closing…' : 'Close Session'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
};
