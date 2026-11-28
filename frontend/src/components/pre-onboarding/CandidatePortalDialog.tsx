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
import { NumberInput } from '@/components/common/NumberInput';
import { Label } from '@/components/ui/label';
import * as api from './api';
import { match, useAction } from './shared';
import { Input } from '@/components/ui/input';
import { toast } from '@/components/ui/toast';
export function CandidatePortalDialog({
  candidate: c,
  onClose,
}: {
  candidate: Candidate;
  onClose: () => void;
}) {
  const id = c.id!;
  const [days, setDays] = useState(7);
  const [link, setLink] = useState('');
  const action = useAction();
  const request = () => match(c.concurrencyToken);
  const run = (fn: () => Promise<unknown>) => action.mutate(fn);
  return (
    <Dialog
      open
      onOpenChange={(open) => {
        if (!open && !action.isPending) onClose();
      }}
    >
      <DialogContent layout="two-column">
        <DialogHeader>
          <DialogTitle>Manage portal access</DialogTitle>
        </DialogHeader>
        <DialogBody>
          <div className="space-y-4">
            <dl data-columns="2" className="dialog-grid gap-4 border-b pb-5">
              <div>
                <dt className="text-xs text-muted-foreground">Link expires</dt>
                <dd className="mt-1 text-sm font-medium">
                  {c.tokenExpiresAt
                    ? new Date(c.tokenExpiresAt).toLocaleString()
                    : 'Link not issued'}
                </dd>
              </div>
              <div>
                <dt className="text-xs text-muted-foreground">Last accessed</dt>
                <dd className="mt-1 text-sm font-medium">
                  {c.lastAccessedAt ? new Date(c.lastAccessedAt).toLocaleString() : 'Never'}
                </dd>
              </div>
            </dl>
            <div className="max-w-48 space-y-2">
              <Label htmlFor="candidate-link-validity">Link validity (days)</Label>
              <NumberInput
                id="candidate-link-validity"
                disabled={action.isPending}
                min={1}
                max={30}
                value={days}
                onChange={(e) => setDays(Number(e.target.value))}
              />
            </div>
            {c.status !== 'Draft' && (
              <div className="divide-y">
                <div className="flex flex-col gap-3 py-4 sm:flex-row sm:items-center sm:justify-between">
                  <div>
                    <h4 className="text-sm font-medium">Extend access</h4>
                    <p className="mt-1 text-xs text-muted-foreground">
                      Update the expiry of the current link.
                    </p>
                  </div>
                  <Button
                    disabled={action.isPending || days < 1 || days > 30}
                    variant="outline"
                    onClick={() =>
                      run(() =>
                        api.ExtendCandidatePortalLinkEndpoint(
                          id,
                          { validityDays: days },
                          request(),
                        ),
                      )
                    }
                  >
                    Extend link
                  </Button>
                </div>
                <div className="flex flex-col gap-3 py-4 sm:flex-row sm:items-center sm:justify-between">
                  <div>
                    <h4 className="text-sm font-medium">Resend invitation</h4>
                    <p className="mt-1 text-xs text-muted-foreground">
                      Replace the current link and email the candidate.
                    </p>
                  </div>
                  <Button
                    disabled={action.isPending || days < 1 || days > 30}
                    variant="outline"
                    onClick={() =>
                      run(async () => {
                        const r = await api.RefreshCandidatePortalLinkEndpoint(
                          id,
                          { validityDays: days, sendEmail: true },
                          request(),
                        );
                        setLink(r.url);
                      })
                    }
                  >
                    Regenerate & resend
                  </Button>
                </div>
                <div className="flex flex-col gap-3 py-4 sm:flex-row sm:items-center sm:justify-between">
                  <div>
                    <h4 className="text-sm font-medium">Share a new link</h4>
                    <p className="mt-1 text-xs text-muted-foreground">
                      Generate a link to copy without sending an email.
                    </p>
                  </div>
                  <Button
                    variant="outline"
                    disabled={action.isPending || days < 1 || days > 30}
                    onClick={() =>
                      run(async () => {
                        const result = await api.CreateCandidatePortalLinkEndpoint(
                          id,
                          { validityDays: days, sendEmail: false },
                          request(),
                        );
                        setLink(result.url);
                      })
                    }
                  >
                    Generate link
                  </Button>
                </div>
              </div>
            )}
            {link && (
              <div className="flex gap-2">
                <Input aria-label="New portal link" readOnly value={link} />
                <Button
                  variant="outline"
                  onClick={() =>
                    run(async () => {
                      await navigator.clipboard.writeText(link);
                      toast.add({ title: 'Link copied.', type: 'success' });
                    })
                  }
                >
                  Copy link
                </Button>
              </div>
            )}
          </div>
        </DialogBody>
        <DialogFooter>
          <Button variant="outline" disabled={action.isPending} onClick={onClose}>
            Close
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
