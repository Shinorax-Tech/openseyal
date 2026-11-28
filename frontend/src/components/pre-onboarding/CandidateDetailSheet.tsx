import { useTabState } from '@/hooks/useTabState';
import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { useSearchParams } from 'react-router-dom';
import type { SeyalFeaturesCoreHRPreOnboardingCandidateDetailResponse as Candidate } from '@/api/models';
import {
  Sheet,
  SheetContent,
  SheetHeader,
  SheetTitle,
  SheetDescription,
  SheetBody,
  SheetFooter,
} from '@/components/ui/sheet';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { ProfileAvatar } from '@/components/ui/avatar';
import { Spinner } from '@/components/ui/spinner';
import { PageTabs } from '@/components/common/PageTabs';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { DetailField } from '@/components/entity-inspector/InspectorShared';
import { getEnumLabel } from '@/schema';
import * as api from './api';
import { match, useAction } from './shared';
import { SalaryBreakdown } from './SalaryBreakdown';
import { CandidateForm } from './CandidateForm';
import { CandidateDocuments } from './CandidateDocuments';
import { CandidateLettersDialog } from './CandidateLettersDialog';
import { CandidatePortalDialog } from './CandidatePortalDialog';
import { CandidateReasonDialog } from './CandidateReasonDialog';

const date = (value?: string | null) => (value ? new Date(value).toLocaleString() : '-');

export function CandidateDetailSheet({ id, onClose }: { id: string; onClose: () => void }) {
  const query = useQuery({
    queryKey: ['pre-onboarding', 'candidate', id],
    queryFn: () => api.GetCandidateEndpoint(id),
  });
  return (
    <Sheet
      open
      onOpenChange={(open) => {
        if (!open) onClose();
      }}
    >
      <SheetContent>
        {query.data ? (
          <CandidateDetailContent candidate={query.data} onClose={onClose} />
        ) : (
          <>
            <SheetHeader>
              <SheetTitle>Candidate details</SheetTitle>
            </SheetHeader>
            <SheetBody>
              {query.isError ? (
                <NetworkUnavailable
                  title="Could not load candidate"
                  onRetry={() => void query.refetch()}
                />
              ) : (
                <div role="status" className="flex items-center gap-2">
                  <Spinner />
                  Loading candidate…
                </div>
              )}
            </SheetBody>
            <SheetFooter>
              <Button variant="outline" onClick={onClose}>
                Close
              </Button>
            </SheetFooter>
          </>
        )}
      </SheetContent>
    </Sheet>
  );
}

function CandidateDetailContent({
  candidate: c,
  onClose,
}: {
  candidate: Candidate;
  onClose: () => void;
}) {
  const id = c.id!;
  const [params, setParams] = useSearchParams();
  const tabs = [
    { value: 'overview', label: 'Overview' },
    { value: 'documents', label: 'Documents' },
    { value: 'letters', label: 'Letters' },
    { value: 'portal', label: 'Portal access' },
    { value: 'activity', label: 'Activity' },
  ];
  const section = useTabState({
    storageKey: 'candidate-detail',
    param: 'inspectTab',
    tabs: tabs.map(({ value }) => value),
    defaultTab: 'overview',
    requestedTab: params.get('candidateSection'),
  });
  const [edit, setEdit] = useState(false);
  const [workflow, setWorkflow] = useState<'letters' | 'portal' | 'revoke' | null>(null);
  const [rejectDocument, setRejectDocument] = useState<string | null>(null);
  const [confirm, setConfirm] = useState(false);
  const [deleteConfirm, setDeleteConfirm] = useState(false);
  const action = useAction();
  const request = () => match(c.concurrencyToken);
  const run = (fn: () => Promise<unknown>) => action.mutate(fn);
  const frozen = (c.conversionStatus ?? 'None') !== 'None' || c.status === 'Onboarded';
  return (
    <>
      <SheetHeader className="gap-4">
        <SheetTitle>Candidate details</SheetTitle>
        <div className="flex items-start gap-3">
          <ProfileAvatar fallback="user" className="size-12" />
          <div className="min-w-0 flex-1 space-y-1">
            <h2 className="text-lg font-semibold wrap-break-word">
              {c.firstName} {c.lastName}
            </h2>
            <SheetDescription className="wrap-break-word">
              {c.email || 'No email'}
              {c.phone && ` · ${c.phone}`}
            </SheetDescription>
            <Badge>{getEnumLabel('CandidateOnboardings', 'status', c.status ?? '')}</Badge>
          </div>
        </div>
      </SheetHeader>
      <div className="shrink-0 px-6">
        <PageTabs
          value={section}
          tabs={tabs}
          onValueChange={(value) =>
            setParams(
              (current) => {
                const next = new URLSearchParams(current);
                next.set('inspectTab', value);
                return next;
              },
              { replace: true },
            )
          }
        />
      </div>
      <SheetBody>
        <div className="min-h-64">
          <div hidden={section !== 'overview'} className="space-y-6">
            <dl className="grid grid-cols-2 gap-5 border-b pb-5 text-sm">
              <DetailField label="Branch">{c.branchName || '-'}</DetailField>
              <DetailField label="Joining date">{c.proposedJoiningDate || '-'}</DetailField>
            </dl>

            <section className="space-y-2">
              <h3 className="font-medium">Compensation</h3>
              <SalaryBreakdown value={c.salaryBreakdown} annualCtc={c.offeredAnnualCtc} />
            </section>
            <section className="space-y-3 border-t pt-4">
              <h3 className="font-medium">Submitted details</h3>
              {!Object.keys(c.details ?? {}).length && (
                <p className="text-sm text-muted-foreground">
                  The candidate has not added their details yet.
                </p>
              )}
              <dl className="grid gap-x-6 gap-y-4 sm:grid-cols-2">
                {Object.entries(c.details ?? {}).map(([k, v]) => (
                  <div key={k}>
                    <dt className="text-xs text-muted-foreground">
                      {k.replace(/([A-Z])/g, ' $1').replace(/^./, (letter) => letter.toUpperCase())}
                    </dt>
                    <dd className="mt-1 text-sm wrap-break-word">
                      {v == null || v === '' ? '-' : String(v)}
                    </dd>
                  </div>
                ))}
              </dl>
            </section>
          </div>
          <section hidden={section !== 'letters'} className="space-y-5">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <h3 className="font-medium">Letters</h3>
              <Button variant="outline" onClick={() => setWorkflow('letters')}>
                Prepare letter
              </Button>
            </div>
            <dl className="grid gap-5 sm:grid-cols-2">
              <DetailField label="Offer sent">{date(c.offerSentAt)}</DetailField>
              <DetailField label="Offer accepted">{date(c.offerAcceptedAt)}</DetailField>
              <DetailField label="Joining letter sent">{date(c.joiningLetterSentAt)}</DetailField>
              <DetailField label="Offer revoked">{date(c.offerRevokedAt)}</DetailField>
            </dl>
            {c.revokeReason && (
              <div className="space-y-1">
                <p className="text-xs text-muted-foreground">Revocation reason</p>
                <p className="text-sm wrap-break-word whitespace-pre-wrap">{c.revokeReason}</p>
              </div>
            )}
          </section>
          <section hidden={section !== 'portal'} className="space-y-5">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <h3 className="font-medium">Portal access</h3>
              {!frozen && c.status !== 'Draft' && c.status !== 'OfferRevoked' && (
                <Button variant="outline" onClick={() => setWorkflow('portal')}>
                  Manage access
                </Button>
              )}
            </div>
            <dl className="grid gap-5 sm:grid-cols-2">
              <DetailField label="Link expires">{date(c.tokenExpiresAt)}</DetailField>
              <DetailField label="Last accessed">{date(c.lastAccessedAt)}</DetailField>
              <DetailField label="Details submitted">{date(c.detailsSubmittedAt)}</DetailField>
              <DetailField label="Onboarded">{date(c.onboardedAt)}</DetailField>
            </dl>
          </section>
          {section === 'documents' && (
            <CandidateDocuments
              candidate={c}
              frozen={frozen}
              busy={action.isPending}
              onReject={setRejectDocument}
              onView={(documentId) =>
                run(async () => {
                  const result = await api.GetCandidateDocumentDownloadEndpoint(id, documentId);
                  if (result.url) window.open(result.url, '_blank', 'noopener,noreferrer');
                })
              }
              onVerify={(documentId) =>
                run(() =>
                  api.ReviewCandidateDocumentEndpoint(
                    id,
                    documentId,
                    { status: 'Verified' },
                    request(),
                  ),
                )
              }
            />
          )}
          {section === 'portal' && c.status === 'Draft' && (
            <p className="text-sm text-muted-foreground">Send an offer to enable portal access.</p>
          )}
          {section === 'portal' && (frozen || c.status === 'OfferRevoked') && (
            <p className="text-sm text-muted-foreground">
              Portal access management is unavailable for this candidate’s current status.
            </p>
          )}
          <section hidden={section !== 'activity'} className="space-y-3">
            <div className="flex items-center justify-between gap-3">
              <h3 className="font-medium">Activity</h3>
            </div>
            <p className="text-sm">
              Onboarding:{' '}
              {getEnumLabel(
                'CandidateOnboardings',
                'conversionStatus',
                c.conversionStatus ?? 'None',
              )}
            </p>
            {!c.dispatches?.length && (
              <p className="text-sm text-muted-foreground">No letters or invitations sent yet.</p>
            )}
            {c.dispatches?.map((d, i) => (
              <div key={i} className="border-b pb-3 text-sm">
                <p className="font-medium">{d.kind}</p>
                <p className="mt-1 text-muted-foreground">
                  {d.completedAt ? 'Sent' : d.lastError ? 'Delivery pending retry' : 'Queued'} ·{' '}
                  {d.attempts} attempts
                </p>
                {d.lastError && <p className="mt-1 text-destructive">{d.lastError}</p>}
              </div>
            ))}
          </section>
        </div>
      </SheetBody>
      <SheetFooter>
        <Button variant="outline" onClick={onClose} disabled={action.isPending}>
          Close
        </Button>
        {(c.status === 'OfferSent' ||
          (!frozen && ['DocumentsVerified', 'JoiningLetterSent'].includes(c.status ?? '')) ||
          ['Draft', 'OfferRevoked'].includes(c.status ?? '')) && (
          <>
            {c.status === 'OfferSent' && (
              <Button
                disabled={action.isPending}
                onClick={() => run(() => api.AcceptCandidateOfferEndpoint(id, request()))}
              >
                Record offer acceptance
              </Button>
            )}
            {!frozen && ['DocumentsVerified', 'JoiningLetterSent'].includes(c.status ?? '') && (
              <Button
                disabled={action.isPending || !c.mandatoryDocumentsVerified}
                onClick={() => setConfirm(true)}
              >
                Onboard to portal
              </Button>
            )}
            {['Draft', 'OfferRevoked'].includes(c.status ?? '') && (
              <Button
                variant="destructive"
                disabled={action.isPending}
                onClick={() => setDeleteConfirm(true)}
              >
                Delete candidate
              </Button>
            )}
          </>
        )}

        {c.status === 'Draft' && !frozen && (
          <Button variant="outline" disabled={action.isPending} onClick={() => setEdit(true)}>
            Edit candidate
          </Button>
        )}
        {!frozen && c.status !== 'Draft' && c.status !== 'OfferRevoked' && (
          <Button
            variant="destructive"
            disabled={action.isPending}
            onClick={() => setWorkflow('revoke')}
          >
            Revoke offer
          </Button>
        )}
      </SheetFooter>
      {edit && <CandidateForm candidate={c} onDone={() => setEdit(false)} />}
      {workflow === 'letters' && (
        <CandidateLettersDialog candidate={c} onClose={() => setWorkflow(null)} />
      )}
      {workflow === 'portal' && !frozen && c.status !== 'Draft' && c.status !== 'OfferRevoked' && (
        <CandidatePortalDialog candidate={c} onClose={() => setWorkflow(null)} />
      )}
      {workflow === 'revoke' && !frozen && c.status !== 'Draft' && c.status !== 'OfferRevoked' && (
        <CandidateReasonDialog candidate={c} onClose={() => setWorkflow(null)} />
      )}
      {rejectDocument && !frozen && (
        <CandidateReasonDialog
          candidate={c}
          documentId={rejectDocument}
          onClose={() => setRejectDocument(null)}
        />
      )}
      <ConfirmDialog
        open={deleteConfirm}
        onOpenChange={setDeleteConfirm}
        title="Delete candidate?"
        description="This candidate will be archived."
        confirmLabel="Delete candidate"
        isLoading={action.isPending}
        onConfirm={async () => {
          try {
            await action.mutateAsync(() => api.DeleteCandidateEndpoint(id, request()));
            onClose();
            return true;
          } catch {
            return false;
          }
        }}
      />
      <ConfirmDialog
        open={confirm}
        onOpenChange={setConfirm}
        title="Send workspace invitation?"
        description={`Verified documents and the agreed salary will be reserved for ${c.email}.`}
        confirmLabel="Confirm onboarding"
        variant="default"
        isLoading={action.isPending}
        onConfirm={async () => {
          try {
            await action.mutateAsync(() => api.ConvertCandidateEndpoint(id, request()));
            return true;
          } catch {
            return false;
          }
        }}
      />
    </>
  );
}
