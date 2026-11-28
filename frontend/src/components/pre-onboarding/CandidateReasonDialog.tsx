import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState } from 'react';
import type { SeyalFeaturesCoreHRPreOnboardingCandidateDetailResponse as Candidate } from '@/api/models';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { getErrorMessage } from '@/lib/errorUtils';
import * as api from './api';
import { match, useAction } from './shared';

export function CandidateReasonDialog({
  candidate,
  documentId,
  onClose,
}: {
  candidate: Candidate;
  documentId?: string;
  onClose: () => void;
}) {
  const [reason, setReason] = useState('');
  const action = useAction();
  const rejecting = Boolean(documentId);
  const title = rejecting ? 'Reject document' : 'Revoke offer';
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: Boolean(reason.trim()),
    disabled: action.isPending,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="one-column">
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
        </DialogHeader>
        <form
          className="dialog-form"
          onSubmit={async (event) => {
            event.preventDefault();
            if (action.isPending || !reason.trim()) return;
            try {
              await action.mutateAsync(() =>
                documentId
                  ? api.ReviewCandidateDocumentEndpoint(
                      candidate.id!,
                      documentId,
                      { status: 'Rejected', note: reason.trim() },
                      match(candidate.concurrencyToken),
                    )
                  : api.RevokeCandidateOfferEndpoint(
                      candidate.id!,
                      { reason: reason.trim() },
                      match(candidate.concurrencyToken),
                    ),
              );
              onClose();
            } catch {
              /* Keep the reason available for retry. */
            }
          }}
        >
          <DialogBody>
            <div className="space-y-2">
              <Label htmlFor="candidate-action-reason">
                {rejecting ? 'Rejection reason' : 'Revocation reason'}
              </Label>
              <Textarea
                id="candidate-action-reason"
                autoFocus
                required
                maxLength={1024}
                value={reason}
                onChange={(event) => setReason(event.target.value)}
                disabled={action.isPending}
                placeholder={
                  rejecting
                    ? 'Explain what needs to be corrected.'
                    : 'Why is this offer being revoked?'
                }
              />
            </div>
            {action.isError && (
              <Alert variant="destructive">
                <AlertDescription>
                  {getErrorMessage(action.error, 'Could not complete this action.')}
                </AlertDescription>
              </Alert>
            )}
          </DialogBody>
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              disabled={action.isPending}
              onClick={requestClose}
            >
              Cancel
            </Button>
            <Button
              type="submit"
              variant="destructive"
              disabled={action.isPending || !reason.trim()}
            >
              {action.isPending ? 'Saving…' : title}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
