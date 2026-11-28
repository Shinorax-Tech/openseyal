import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState, type FormEvent } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { format } from 'date-fns';
import {
  seyalFeaturesPayrollReimbursementClaimsCreateMyReimbursementClaimEndpoint as createClaim,
  seyalFeaturesPayrollReimbursementClaimsGetMyReimbursementComponentOptionsEndpoint as getComponentOptions,
  seyalFeaturesPayrollReimbursementClaimsUpdateMyReimbursementClaimEndpoint as updateClaim,
} from '@/api/endpoints/reimbursement-claims/reimbursement-claims';
import {
  SeyalDomainEntitiesApprovalsApprovalRequestType as ApprovalRequestType,
  type SeyalFeaturesPayrollReimbursementClaimsReimbursementClaimResponse as Claim,
} from '@/api/models';
import { ApprovalPreviewPanel } from '@/components/approvals/ApprovalPreviewPanel';
import { DatePicker } from '@/components/common/DatePicker';
import { NumberInput } from '@/components/common/NumberInput';
import { SearchSelect } from '@/components/common/SearchSelect';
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
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { toast } from '@/components/ui/toast';
import { invalidateApprovalDecision } from '@/lib/approvalQueries';
import { getErrorMessage, getErrorStatus } from '@/lib/errorUtils';
import { ConditionalOperator as Operator, GridifyQueryBuilder } from '@/lib/gridify';

async function loadComponents(search: string, signal?: AbortSignal) {
  const builder = new GridifyQueryBuilder().setPageSize(10);
  const name = search.trim();
  if (name) builder.addCondition('name', Operator.Contains, name, false);
  const { data } = await getComponentOptions(builder.build(), undefined, signal);
  return (data ?? []).map((item) => {
    if (!item.id || !item.name) throw new Error('Could not load reimbursement types.');
    return { value: item.id, label: item.name };
  });
}

export function ReimbursementClaimDialog({
  claim,
  onClose,
  onSaved,
}: {
  claim?: Claim;
  onClose: () => void;
  onSaved: () => void;
}) {
  const client = useQueryClient();
  const [initialComponentId] = useState(claim?.reimbursementComponentId ?? null);
  const [componentId, setComponentId] = useState(initialComponentId);
  const [initialDate] = useState<string | null>(
    claim?.claimDate ?? format(new Date(), 'yyyy-MM-dd'),
  );
  const [date, setDate] = useState<string | null>(initialDate);
  const [initialAmount] = useState(String(claim?.claimedAmount ?? ''));
  const [amount, setAmount] = useState(initialAmount);
  const [initialDescription] = useState(claim?.description ?? '');
  const [description, setDescription] = useState(initialDescription);
  const [busy, setBusy] = useState(false);
  const [stale, setStale] = useState(false);
  const [error, setError] = useState('');
  const value = Number(amount);
  const valid = componentId && date && Number.isFinite(value) && value > 0;

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!valid || busy || stale) return;
    const data = {
      reimbursementComponentId: componentId,
      claimDate: date,
      claimedAmount: value,
      description,
    };
    setBusy(true);
    setError('');
    try {
      if (claim) {
        if (!claim.id || !claim.concurrencyToken) throw new Error('Claim version unavailable.');
        await updateClaim(
          claim.id,
          { ...data, proofFileId: claim.proofFileId ?? null },
          { headers: { 'If-Match': claim.concurrencyToken } },
        );
      } else {
        await createClaim(data);
      }
      void invalidateApprovalDecision(client, ApprovalRequestType.ReimbursementClaim);
      toast.add({ title: claim ? 'Claim updated' : 'Claim submitted', type: 'success' });
      onSaved();
    } catch (error) {
      const status = getErrorStatus(error);
      if (claim && (status === 404 || status === 409 || status === 412)) {
        void invalidateApprovalDecision(client, ApprovalRequestType.ReimbursementClaim);
      }
      if (claim && (status === 404 || status === 412)) setStale(true);
      setError(
        status === 412
          ? 'This claim has changed. Close this editor and reopen it.'
          : getErrorMessage(error, 'Could not save claim.'),
      );
    } finally {
      setBusy(false);
    }
  }

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      componentId !== initialComponentId ||
      date !== initialDate ||
      amount !== initialAmount ||
      description !== initialDescription,
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column" aria-describedby={undefined}>
        <DialogHeader>
          <DialogTitle>{claim ? 'Edit claim' : 'Submit claim'}</DialogTitle>
        </DialogHeader>
        <form className="dialog-form" onSubmit={submit}>
          <DialogBody>
            <DialogGrid>
              <div className="space-y-2">
                <Label htmlFor="claim-component">Reimbursement type</Label>
                <SearchSelect
                  id="claim-component"
                  value={componentId}
                  onValueChange={setComponentId}
                  initialOption={
                    claim?.reimbursementComponentId
                      ? {
                          value: claim.reimbursementComponentId,
                          label: claim.reimbursementComponentName || 'Current type',
                        }
                      : null
                  }
                  loadOptions={loadComponents}
                  placeholder="Select type"
                  searchPlaceholder="Search types…"
                  disabled={busy}
                  clearable={false}
                />
              </div>
              <div className="space-y-2">
                <Label htmlFor="claim-date">Claim date</Label>
                <DatePicker id="claim-date" value={date} onChange={setDate} disabled={busy} />
              </div>
              <div className="space-y-2">
                <Label htmlFor="claim-amount">Amount</Label>
                <NumberInput
                  id="claim-amount"
                  value={amount}
                  min={0}
                  step="any"
                  required
                  disabled={busy}
                  onChange={(event) => setAmount(event.target.value)}
                />
              </div>
              <div className="dialog-span-full space-y-2">
                <Label htmlFor="claim-description">Description</Label>
                <Textarea
                  id="claim-description"
                  value={description}
                  maxLength={1024}
                  disabled={busy}
                  onChange={(event) => setDescription(event.target.value)}
                />
              </div>
            </DialogGrid>
            <ApprovalPreviewPanel
              requestType={ApprovalRequestType.ReimbursementClaim}
              date={date ?? undefined}
              enabled={Boolean(componentId && date)}
            />
            {error && (
              <p role="alert" className="text-sm text-destructive">
                {error}
              </p>
            )}
          </DialogBody>
          <DialogFooter>
            <Button type="button" variant="outline" disabled={busy} onClick={requestClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={!valid || busy || stale}>
              {busy ? 'Saving…' : claim ? 'Save changes' : 'Submit claim'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
