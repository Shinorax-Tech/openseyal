import { useTabState } from '@/hooks/useTabState';
import { DatePicker } from '@/components/common/DatePicker';
import { PageHeader } from '@/components/common/PageHeader';
import { Label } from '@/components/ui/label';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { RadioGroup, RadioGroupItem } from '@/components/ui/radio-group';
import { Badge } from '@/components/ui/badge';
import { Spinner } from '@/components/ui/spinner';
import { Empty, EmptyHeader, EmptyTitle, EmptyDescription } from '@/components/ui/empty';
import { toast } from '@/components/ui/toast';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { SalaryBreakdown } from '@/components/pre-onboarding/SalaryBreakdown';
import { getErrorMessage } from '@/lib/errorUtils';
import { PageTabs } from '@/components/common/PageTabs';
import { seyalFeaturesCoreHRPreOnboardingGetPortalDocumentDownloadEndpoint as downloadDocument } from '@/api/endpoints/core-hr/core-hr';
import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useSearchParams } from 'react-router-dom';
import { isAxiosError } from 'axios';
import {
  seyalFeaturesCoreHRPreOnboardingGetCandidatePortalEndpoint as getPortal,
  seyalFeaturesCoreHRPreOnboardingUpdateCandidateDetailsEndpoint as updateDetails,
  seyalFeaturesCoreHRPreOnboardingUploadCandidateDocumentEndpoint as uploadDocument,
  seyalFeaturesCoreHRPreOnboardingSubmitCandidatePortalEndpoint as submitPortal,
} from '@/api/endpoints/core-hr/core-hr';
import type { SeyalDomainEntitiesOnboardingCandidateDetails as Details } from '@/api/models';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { FileText, Upload, Eye } from '@/components/ui/icons';

// These fields are free text in the backend schema, rather than schema enums.
const genderOptions = ['Male', 'Female', 'Other', 'Prefer not to say'];
const maritalStatusOptions = ['Single', 'Married', 'Divorced', 'Widowed'];

const fields: { key: keyof Details; label: string; type?: string }[] = [
  { key: 'dateOfBirth', label: 'Date of birth', type: 'date' },
  { key: 'gender', label: 'Gender' },
  { key: 'maritalStatus', label: 'Marital status' },
  { key: 'emergencyContactName', label: 'Emergency contact name' },
  { key: 'emergencyContactPhone', label: 'Emergency contact phone', type: 'tel' },
  { key: 'street', label: 'Street address' },
  { key: 'city', label: 'City' },
  { key: 'state', label: 'State' },
  { key: 'postalCode', label: 'Postal code' },
  { key: 'country', label: 'Country' },
  { key: 'bankName', label: 'Bank name' },
  { key: 'accountNumber', label: 'Account number' },
  { key: 'bankRoutingCode', label: 'Routing / IFSC code' },
  { key: 'nationalTaxId', label: 'National tax ID' },
];

export function CandidatePortalPage() {
  const [params, setParams] = useSearchParams();
  const section = useTabState({
    storageKey: 'candidate-portal-section',
    requestedTab: params.get('section'),
    tabs: ['personal', 'address', 'bank'],
    defaultTab: 'personal',
  });
  useEffect(() => {
    const meta = document.createElement('meta');
    meta.name = 'referrer';
    meta.content = 'no-referrer';
    document.head.appendChild(meta);
    return () => meta.remove();
  }, []);
  const token = params.get('token') ?? '';
  const client = useQueryClient();
  const key = ['candidate-portal', token];
  const options = {
    skipClerkAuth: true,
    headers: { 'X-Candidate-Token': token },
  };
  const query = useQuery({
    queryKey: key,
    queryFn: () => getPortal(options),
    enabled: !!token,
    retry: false,
    gcTime: 0,
  });
  const candidate = query.data;
  const [draft, setDraft] = useState<Details | null>(null);
  useEffect(() => {
    setDraft(null);
  }, [token]);
  const mutation = useMutation({
    mutationFn: async (action: () => Promise<unknown>) => action(),
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: key });
    },
    onError: async (error) => {
      if (isAxiosError(error) && [401, 412].includes(error.response?.status ?? 0))
        await client.invalidateQueries({ queryKey: key });
    },
  });
  const request = () => ({
    ...options,
    headers: { ...options.headers, 'If-Match': candidate?.concurrencyToken ?? '' },
  });
  if (query.isLoading)
    return (
      <main role="status" className="flex items-center justify-center gap-2 p-8">
        <Spinner />
        Loading…
      </main>
    );
  if (!candidate)
    return (
      <main className="p-8">
        <Empty>
          <EmptyHeader>
            <EmptyTitle>Invitation unavailable</EmptyTitle>
            <EmptyDescription>Please contact HR for a new link.</EmptyDescription>
          </EmptyHeader>
        </Empty>
      </main>
    );
  const values = draft ?? candidate.details ?? {};
  return (
    <main className="mx-auto flex max-w-4xl flex-col gap-8 px-4 py-8 sm:px-6 sm:py-12">
      <div>
        <PageHeader title={`Welcome, ${candidate.firstName}`} />
        <p className="text-sm text-muted-foreground">
          Candidate onboarding · Review your offer, add your details, and upload your documents.
        </p>
        <p className="text-sm text-muted-foreground">
          {candidate.status === 'DetailsSubmitted' || candidate.status === 'UnderReview'
            ? 'Your details are under review. Replace any rejected documents below.'
            : ''}
        </p>
      </div>
      <section className="space-y-4 border-b pb-8">
        <h2 className="text-lg font-semibold">Your offer</h2>
        <dl className="grid gap-4 text-sm sm:grid-cols-2">
          <div>
            <dt className="text-muted-foreground">Branch</dt>
            <dd className="mt-1 font-medium">{candidate.branchName || '-'}</dd>
          </div>
          <div>
            <dt className="text-muted-foreground">Joining date</dt>
            <dd className="mt-1 font-medium">{candidate.proposedJoiningDate || '-'}</dd>
          </div>
        </dl>
        <SalaryBreakdown value={candidate.salaryBreakdown} annualCtc={candidate.offeredAnnualCtc} />
        {candidate.status === 'OfferSent' && (
          <p className="mt-3">
            Once HR records your acceptance, you can complete your onboarding details here.
          </p>
        )}
      </section>
      {candidate.status !== 'OfferSent' && (
        <>
          <section className="border-b pb-8">
            <form
              onSubmit={(event) => {
                event.preventDefault();
                if (
                  section === 'personal' &&
                  !values.dateOfBirth &&
                  candidate.requiredDetailFields?.some(
                    (field) => field.toLowerCase() === 'dateofbirth',
                  )
                ) {
                  toast.add({ title: 'Enter your date of birth.', type: 'error' });
                  document.getElementById('candidate-dateOfBirth')?.focus();
                  return;
                }
                mutation.mutate(async () => {
                  await updateDetails({ details: values }, request());
                  setDraft(null);
                  toast.add({ title: 'Details saved.', type: 'success' });
                });
              }}
            >
              <h2 className="mb-4 text-lg font-semibold">Your details</h2>
              <PageTabs
                value={section}
                tabs={[
                  { value: 'personal', label: 'Personal' },
                  { value: 'address', label: 'Address' },
                  { value: 'bank', label: 'Bank' },
                ]}
                onValueChange={(v) =>
                  setParams(
                    (p) => {
                      const next = new URLSearchParams(p);
                      next.set('tab', v);
                      return next;
                    },
                    { replace: true },
                  )
                }
              />
              <p className="my-4 text-sm text-muted-foreground">Fields marked * are required.</p>
              <div className="grid gap-5 sm:grid-cols-2">
                {fields
                  .filter((_, i) =>
                    section === 'address' ? i >= 5 && i <= 9 : section === 'bank' ? i >= 10 : i < 5,
                  )
                  .map(({ key: field, label, type }) => (
                    <div key={field} className="flex flex-col gap-1.5">
                      <Label id={`candidate-${field}-label`} htmlFor={`candidate-${field}`}>
                        {label}
                        {candidate.requiredDetailFields?.some(
                          (k) => k.toLowerCase() === field.toLowerCase(),
                        ) && <span aria-hidden="true"> *</span>}
                      </Label>
                      {field === 'gender' ? (
                        <Select
                          value={values.gender ?? null}
                          required={candidate.requiredDetailFields?.some(
                            (k) => k.toLowerCase() === 'gender',
                          )}
                          disabled={!candidate.canEditDetails || mutation.isPending}
                          onValueChange={(value) => setDraft({ ...values, gender: value ?? '' })}
                        >
                          <SelectTrigger id="candidate-gender" className="w-full">
                            <SelectValue placeholder="Select gender">
                              {genderOptions.find((option) => option === values.gender) ??
                                values.gender}
                            </SelectValue>
                          </SelectTrigger>
                          <SelectContent>
                            {genderOptions.map((option) => (
                              <SelectItem key={option} value={option}>
                                {option}
                              </SelectItem>
                            ))}
                          </SelectContent>
                        </Select>
                      ) : field === 'maritalStatus' ? (
                        <RadioGroup
                          aria-labelledby="candidate-maritalStatus-label"
                          name="maritalStatus"
                          value={values.maritalStatus ?? ''}
                          required={candidate.requiredDetailFields?.some(
                            (k) => k.toLowerCase() === 'maritalstatus',
                          )}
                          disabled={!candidate.canEditDetails || mutation.isPending}
                          onValueChange={(value) =>
                            setDraft({ ...values, maritalStatus: String(value) })
                          }
                          className="flex min-h-8 flex-wrap gap-x-5 gap-y-3 py-1"
                        >
                          {maritalStatusOptions.map((option) => (
                            <div key={option} className="flex items-center gap-2">
                              <RadioGroupItem
                                id={`candidate-maritalStatus-${option}`}
                                value={option}
                              />
                              <Label htmlFor={`candidate-maritalStatus-${option}`}>{option}</Label>
                            </div>
                          ))}
                        </RadioGroup>
                      ) : type === 'date' ? (
                        <DatePicker
                          id={`candidate-${field}`}
                          value={values[field] ?? null}
                          maxDate={new Date(Date.now() - 86400000).toISOString().slice(0, 10)}
                          disabled={!candidate.canEditDetails || mutation.isPending}
                          onChange={(date) => setDraft({ ...values, [field]: date ?? '' })}
                        />
                      ) : (
                        <Input
                          id={`candidate-${field}`}
                          type={type ?? 'text'}
                          required={candidate.requiredDetailFields?.some(
                            (k) => k.toLowerCase() === field.toLowerCase(),
                          )}
                          value={values[field] ?? ''}
                          disabled={!candidate.canEditDetails || mutation.isPending}
                          onChange={(event) => setDraft({ ...values, [field]: event.target.value })}
                        />
                      )}
                    </div>
                  ))}
              </div>
              {candidate.canEditDetails && (
                <Button type="submit" className="mt-4" disabled={mutation.isPending}>
                  Save details
                </Button>
              )}
            </form>
          </section>
          <section className="space-y-4 border-b pb-8">
            <h2 className="mb-4 text-lg font-semibold">Documents</h2>
            <div className="space-y-4">
              {candidate.requirements?.map(({ requirement, document, canUpload }) => (
                <div
                  key={requirement.id}
                  className="flex flex-col gap-4 border-b py-5 first:pt-0 last:border-0 last:pb-0 sm:flex-row sm:items-start sm:justify-between"
                >
                  <div className="flex min-w-0 gap-3">
                    <FileText
                      className="mt-0.5 size-5 shrink-0 text-muted-foreground"
                      aria-hidden="true"
                    />
                    <div className="min-w-0 space-y-1.5">
                      <div className="flex flex-wrap items-center gap-2">
                        <h3 className="font-medium">{requirement.name}</h3>
                        <span className="text-xs text-muted-foreground">
                          {requirement.isMandatory ? 'Required' : 'Optional'}
                        </span>
                        <Badge
                          variant={
                            document?.status === 'Rejected'
                              ? 'destructive'
                              : document?.status === 'Verified'
                                ? 'default'
                                : 'secondary'
                          }
                        >
                          {document?.status ?? 'Not uploaded'}
                        </Badge>
                      </div>
                      {requirement.description && (
                        <p className="text-sm text-muted-foreground">{requirement.description}</p>
                      )}
                      <p
                        id={`candidate-document-help-${requirement.id}`}
                        className="text-xs text-muted-foreground"
                      >
                        {String(requirement.allowedFileTypes)
                          .replace(/Pdf/g, 'PDF')
                          .replace(/Image/g, 'Images')}{' '}
                        · Max {requirement.maxFileSizeMb} MB
                      </p>
                      {document?.rejectionReason && (
                        <p className="text-sm text-destructive">{document.rejectionReason}</p>
                      )}
                    </div>
                  </div>
                  <div className="flex shrink-0 flex-wrap items-center gap-2 sm:pt-0.5">
                    {document && (
                      <Button
                        variant="outline"
                        disabled={mutation.isPending}
                        onClick={() =>
                          mutation.mutate(async () => {
                            const result = await downloadDocument(
                              document.id,
                              { id: candidate.id! },
                              options,
                            );
                            if (result.url)
                              window.open(result.url, '_blank', 'noopener,noreferrer');
                          })
                        }
                      >
                        <Eye aria-hidden="true" />
                        View document
                      </Button>
                    )}
                    {canUpload && (
                      <>
                        <Button
                          variant={document ? 'outline' : 'default'}
                          disabled={mutation.isPending}
                          onClick={() =>
                            globalThis.document
                              .getElementById(`candidate-document-${requirement.id}`)
                              ?.click()
                          }
                        >
                          <Upload aria-hidden="true" />
                          {document ? 'Replace document' : 'Upload document'}
                        </Button>
                        <Input
                          id={`candidate-document-${requirement.id}`}
                          aria-label={`Upload ${requirement.name}`}
                          aria-describedby={`candidate-document-help-${requirement.id}`}
                          className="hidden"
                          type="file"
                          accept={
                            String(requirement.allowedFileTypes).includes('Image')
                              ? String(requirement.allowedFileTypes).includes('Pdf')
                                ? '.pdf,.jpg,.jpeg,.png,.gif,.webp'
                                : '.jpg,.jpeg,.png,.gif,.webp'
                              : '.pdf'
                          }
                          disabled={mutation.isPending}
                          onChange={(event) => {
                            const file = event.target.files?.[0];
                            if (
                              file &&
                              file.size > (requirement.maxFileSizeMb ?? 10) * 1024 * 1024
                            ) {
                              toast.add({
                                title: 'This file exceeds the size limit.',
                                type: 'error',
                              });
                              event.target.value = '';
                              return;
                            }
                            event.target.setCustomValidity('');
                            if (file && requirement.id)
                              mutation.mutate(async () => {
                                await uploadDocument(
                                  { requirementId: requirement.id, file },
                                  request(),
                                );
                                toast.add({ title: 'Document uploaded.', type: 'success' });
                              });
                            event.target.value = '';
                          }}
                        />
                      </>
                    )}
                  </div>
                </div>
              ))}
            </div>
          </section>
          {candidate.canEditDetails && (
            <div className="flex flex-col items-start gap-2">
              <Button
                disabled={mutation.isPending || !!draft}
                onClick={() => mutation.mutate(() => submitPortal(request()))}
              >
                Submit onboarding
              </Button>
              {!!draft && (
                <p className="text-sm text-muted-foreground">
                  Save your details before submitting.
                </p>
              )}
            </div>
          )}
          {(candidate.status === 'DocumentsVerified' ||
            candidate.status === 'JoiningLetterSent') && (
            <p>All mandatory documents are verified. We look forward to your start date.</p>
          )}
        </>
      )}
      {mutation.isError && (
        <Alert variant="destructive">
          <AlertDescription>
            {isAxiosError(mutation.error) && mutation.error.response?.status === 412
              ? 'This page was updated. Review the latest information and try again.'
              : getErrorMessage(
                  mutation.error,
                  'Could not complete the action. Please check your details and try again.',
                )}
          </AlertDescription>
        </Alert>
      )}
    </main>
  );
}
