import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { refreshLeave } from '@/lib/leaveQueries';
import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { useSeyalFeaturesLeaveManagementLeavePoliciesProtectRefusedEarnedLeaveEndpoint as useProtect } from '@/api/endpoints/leave-policies/leave-policies';
import type { SeyalFeaturesLeaveManagementEmployeeLeaveRequestResponse as Request } from '@/api/models';
import { Button } from '@/components/ui/button';
import {
  Dialog,
  DialogBody,
  DialogContent,
  DialogFooter,
  DialogGrid,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { getErrorStatus } from '@/lib/errorUtils';
import { DaysField, FormError, TextField } from './EarnedFields';
import { Facts } from './EarnedTable';
import { toast } from '@/components/ui/toast';

export function StatutoryRefusal({
  id,
  request,
  reload,
  refreshing,
}: {
  id: string;
  request: Request;
  reload: () => void;
  refreshing: boolean;
}) {
  const [open, setOpen] = useState(false);
  const [days, setDays] = useState<number>();
  const [reference, setReference] = useState('');
  const client = useQueryClient();
  const determination = useProtect({
    request: { headers: { 'If-Match': request.concurrencyToken } },
    mutation: {
      onSuccess: (data) => {
        setOpen(false);
        toast.add({ type: 'success', title: `${data.protectedDays} days protected` });
        void refreshLeave(client);
      },
      onError: (error) => {
        if (getErrorStatus(error) === 412) reload();
      },
    },
  });
  const valid = !!(
    days &&
    days > 0 &&
    days <= (request.totalDays ?? 0) &&
    reference.trim() &&
    request.concurrencyToken
  );
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: days !== undefined || Boolean(reference.trim()),
    disabled: determination.isPending,
    onClose: () => setOpen(false),
    active: open,
  });
  return (
    <>
      <Button
        type="button"
        size="sm"
        variant="outline"
        onClick={() => {
          determination.reset();
          setDays(undefined);
          setReference('');
          setOpen(true);
        }}
      >
        Review statutory refusal
      </Button>
      <Dialog open={open} onOpenChange={handleOpenChange}>
        <DialogContent layout="two-column">
          <DialogHeader>
            <DialogTitle>Review statutory refusal</DialogTitle>
          </DialogHeader>
          <form
            className="dialog-form"
            onSubmit={(event) => {
              event.preventDefault();
              if (valid && !refreshing && !determination.isPending)
                determination.mutate({
                  data: { requestId: id, days, reviewReference: reference.trim() },
                });
            }}
          >
            <DialogBody className="space-y-4">
              <Facts
                items={[
                  ['From', request.startDate],
                  ['To', request.endDate],
                  ['Charged days', request.totalDays],
                ]}
              />
              <p className="text-sm text-muted-foreground">
                Record the OSH days that qualify for protected carry-forward after reviewing the
                refusal.
              </p>
              <DialogGrid>
                <DaysField
                  label="Qualifying days"
                  value={days}
                  onChange={setDays}
                  max={request.totalDays}
                />
                <TextField
                  label="Review reference"
                  value={reference}
                  onChange={setReference}
                  maxLength={200}
                  required
                />
              </DialogGrid>
              <FormError error={determination.error} />
            </DialogBody>
            <DialogFooter>
              <Button
                type="button"
                variant="outline"
                onClick={requestClose}
                disabled={determination.isPending}
              >
                Cancel
              </Button>
              <Button type="submit" disabled={!valid || refreshing || determination.isPending}>
                Record determination
              </Button>
            </DialogFooter>
          </form>
          {discardDialog}
        </DialogContent>
      </Dialog>
    </>
  );
}
