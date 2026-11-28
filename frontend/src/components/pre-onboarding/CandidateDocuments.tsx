import type { SeyalFeaturesCoreHRPreOnboardingCandidateDetailResponse as Candidate } from '@/api/models';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { FileText, Eye } from '@/components/ui/icons';

export function CandidateDocuments({
  candidate: c,
  frozen,
  busy,
  onView,
  onVerify,
  onReject,
}: {
  candidate: Candidate;
  frozen: boolean;
  busy: boolean;
  onView: (documentId: string) => void;
  onVerify: (documentId: string) => void;
  onReject: (documentId: string) => void;
}) {
  return (
    <section className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 className="font-medium">Document verification</h3>
        <span className="text-xs text-muted-foreground">
          {c.requirements?.filter((item) => item.document?.status === 'Verified').length ?? 0} of{' '}
          {c.requirements?.length ?? 0} verified
        </span>
      </div>
      {!c.requirements?.length && (
        <p className="text-sm text-muted-foreground">No documents requested.</p>
      )}
      {c.requirements?.map(({ requirement: r, document: d }) => (
        <div key={r.id} className="space-y-3 border-b py-4 last:border-0">
          <div className="flex items-start gap-3">
            <FileText className="mt-0.5 size-5 shrink-0 text-muted-foreground" aria-hidden="true" />
            <div className="min-w-0 flex-1">
              <div className="flex flex-wrap items-center gap-2">
                <h4 className="text-sm font-medium">{r.name}</h4>
                <span className="text-xs text-muted-foreground">
                  {r.isMandatory ? 'Required' : 'Optional'}
                </span>
              </div>
              <p className="mt-1 text-xs wrap-break-word text-muted-foreground">
                {d?.name ?? 'No file uploaded'}
              </p>
            </div>
            <Badge variant={d?.status === 'Rejected' ? 'destructive' : 'secondary'}>
              {d ? d.status : 'Awaiting upload'}
            </Badge>
          </div>
          {d?.rejectionReason && <p className="text-destructive">{d.rejectionReason}</p>}
          {d && (
            <div className="flex flex-wrap gap-2">
              <Button variant="outline" disabled={busy} onClick={() => onView(d.id)}>
                <Eye aria-hidden="true" /> View document
              </Button>
              {!frozen &&
                !!c.detailsSubmittedAt &&
                [
                  'DetailsSubmitted',
                  'UnderReview',
                  'DocumentsVerified',
                  'JoiningLetterSent',
                ].includes(c.status ?? '') && (
                  <>
                    {d.status !== 'Verified' && (
                      <Button disabled={busy} onClick={() => onVerify(d.id)}>
                        Verify
                      </Button>
                    )}
                    {d.status !== 'Rejected' && (
                      <Button
                        variant="destructive"
                        disabled={busy}
                        onClick={() => {
                          onReject(d.id);
                        }}
                      >
                        Reject
                      </Button>
                    )}
                  </>
                )}
            </div>
          )}
        </div>
      ))}
    </section>
  );
}
