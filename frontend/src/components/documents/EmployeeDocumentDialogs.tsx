import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useEffect, useState } from 'react';
import { format } from 'date-fns';
import { Download } from '@/components/ui/icons';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { Textarea } from '@/components/ui/textarea';
import { SearchSelect } from '@/components/common/SearchSelect';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { useQueryClient } from '@tanstack/react-query';
import {
  seyalFeaturesFilesAttachmentsVerifyDocumentEndpoint,
  useSeyalFeaturesFilesAttachmentsGetFileDownloadUrlEndpoint,
  useSeyalFeaturesFilesAttachmentsUploadFileEndpoint,
} from '@/api/endpoints/file-management/file-management';
import type { SeyalFeaturesFilesAttachmentsFileResponse } from '@/api/models/seyalFeaturesFilesAttachmentsFileResponse';
import { SeyalDomainEnumsFilePurpose } from '@/api/models/seyalDomainEnumsFilePurpose';
import type { SeyalDomainEnumsVerificationStatus } from '@/api/models/seyalDomainEnumsVerificationStatus';
import { getEnumLabel, getFieldOptions } from '@/schema';
import { capability } from '@/lib/access/permissions';
import { toast } from '@/components/ui/toast';
import { DeleteAttachmentAction } from './DeleteAttachmentAction';
import type { SeyalFeaturesFilesAttachmentsEmployeeDocumentChecklistItem as ChecklistItem } from '@/api/models';
import { getErrorMessage } from '@/lib/errorUtils';
import { invalidateDocuments, useDocumentChecklist } from './documentQueries';

const MAX_FILE_SIZE = 20 * 1024 * 1024;
const employeeDocumentPurposes = new Set<string>([
  'Contract',
  'IdProof',
  'Document',
  'AddressProof',
  'EducationalCertificate',
  'ExperienceLetter',
  'OfferLetter',
  'Other',
]);
export const purposeOptions = getFieldOptions('Files', 'purpose').filter((option) =>
  employeeDocumentPurposes.has(option.value),
);
export function StatusBadge({ status }: { status?: string }) {
  const variant =
    status === 'Rejected' ? 'destructive' : status === 'Verified' ? 'default' : 'secondary';
  return (
    <Badge variant={variant}>
      {status ? getEnumLabel('Files', 'verificationStatus', status) : 'Unverified'}
    </Badge>
  );
}

async function prepareUploadFile(file: File): Promise<File> {
  const supported =
    file.type.startsWith('image/') ||
    file.type.startsWith('video/') ||
    file.type.startsWith('audio/') ||
    file.type === 'application/pdf';
  if (!supported) throw new Error('Choose an image, PDF, video, or audio file.');
  let prepared = file;
  if (file.type.startsWith('image/')) {
    const bitmap = await createImageBitmap(file);
    const scale = Math.min(1, 3072 / Math.max(bitmap.width, bitmap.height));
    const canvas = document.createElement('canvas');
    canvas.width = Math.max(1, Math.round(bitmap.width * scale));
    canvas.height = Math.max(1, Math.round(bitmap.height * scale));
    const context = canvas.getContext('2d');
    if (!context) throw new Error('This image could not be prepared for upload.');
    context.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
    bitmap.close();
    const blob = await new Promise<Blob>((resolve, reject) =>
      canvas.toBlob(
        (value) => (value ? resolve(value) : reject(new Error('Image conversion failed.'))),
        'image/webp',
        0.9,
      ),
    );
    prepared = new File([blob], `${file.name.replace(/\.[^.]+$/, '')}.webp`, {
      type: 'image/webp',
    });
  }
  if (prepared.size > MAX_FILE_SIZE)
    throw new Error('Files must be 20 MB or smaller after image conversion.');
  return prepared;
}

interface UploadDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  employeeId?: string;
  employeeName?: string;
  allowEmployeeSelection?: boolean;
  selfService?: boolean;
  checklistItem?: ChecklistItem;
  onUploaded: () => void;
}

export function DocumentUploadDialog({
  open,
  onOpenChange,
  employeeId,
  employeeName,
  allowEmployeeSelection = false,
  selfService = false,
  checklistItem,
  onUploaded,
}: UploadDialogProps) {
  const [purpose, setPurpose] = useState('');
  const [targetEmployeeId, setTargetEmployeeId] = useState(employeeId || '');
  const [file, setFile] = useState<File | null>(null);
  const [expiryDate, setExpiryDate] = useState('');
  const [error, setError] = useState('');
  const [requirementId, setRequirementId] = useState(checklistItem?.requirement.id ?? '');
  const client = useQueryClient();
  const checklist = useDocumentChecklist(targetEmployeeId, selfService, open);
  const selectedRequirement = checklist.data?.find((item) => item.requirement.id === requirementId);
  const requirement = selectedRequirement?.requirement;
  const replacing = selectedRequirement?.currentUpload;
  const mutation = useSeyalFeaturesFilesAttachmentsUploadFileEndpoint({
    request: replacing?.concurrencyToken
      ? { headers: { 'If-Match': replacing.concurrencyToken } }
      : undefined,
  });

  useEffect(() => {
    if (open) {
      setTargetEmployeeId(employeeId || '');
      setPurpose('');
      setFile(null);
      setExpiryDate('');
      setError('');
      setRequirementId(checklistItem?.requirement.id ?? '');
    }
  }, [open, employeeId, checklistItem]);

  const upload = async () => {
    if ((!requirementId && !purpose) || !file || (!selfService && !targetEmployeeId)) {
      setError('Choose an employee, document category, and file.');
      return;
    }
    if (
      requirementId &&
      (!selectedRequirement?.canUpload || (replacing && !replacing.concurrencyToken))
    ) {
      setError('Refresh the requirements before uploading this document.');
      return;
    }
    try {
      if (requirement?.maxFileSizeMb && file.size > requirement.maxFileSizeMb * 1024 * 1024)
        throw new Error(`Choose a file no larger than ${requirement.maxFileSizeMb} MB.`);
      const prepared = requirementId ? file : await prepareUploadFile(file);
      await mutation.mutateAsync({
        data: {
          employeeId: selfService ? undefined : targetEmployeeId,
          requirementId: requirementId || undefined,
          purpose: requirementId
            ? SeyalDomainEnumsFilePurpose.Document
            : (purpose as SeyalDomainEnumsFilePurpose),
          expiryDate: expiryDate || undefined,
          file: prepared,
        },
      });
      await invalidateDocuments(client);
      toast.add({ title: 'Document uploaded', type: 'success' });
      onUploaded();
      onOpenChange(false);
    } catch (cause) {
      setError(getErrorMessage(cause, 'Could not upload this document.'));
      await invalidateDocuments(client);
    }
  };

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      Boolean(file || purpose || expiryDate) ||
      targetEmployeeId !== (employeeId || '') ||
      requirementId !== (checklistItem?.requirement.id ?? ''),
    disabled: mutation.isPending,
    onClose: () => onOpenChange(false),
    active: open,
  });
  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader>
          <DialogTitle>Upload document</DialogTitle>
        </DialogHeader>
        <DialogBody>
          <div className="space-y-4">
            {allowEmployeeSelection ? (
              <div className="space-y-1.5">
                <Label>Employee</Label>
                <SearchSelect
                  value={targetEmployeeId || null}
                  onValueChange={(value) => {
                    setTargetEmployeeId(value || '');
                    setRequirementId('');
                    setFile(null);
                  }}
                  loadOptions={
                    createLookupLoaders(LookupContext.EmployeeTarget).loadEmployeeOptions
                  }
                  placeholder="Select employee"
                  searchPlaceholder="Search employees..."
                />
              </div>
            ) : employeeName ? (
              <p className="text-sm text-muted-foreground">For {employeeName}</p>
            ) : null}
            {(selfService || targetEmployeeId) && (
              <div className="space-y-1.5">
                <Label>Document requirement</Label>
                {checklist.isPending ? (
                  <p className="text-sm">Loading requirements…</p>
                ) : checklist.isError ? (
                  <p role="alert" className="text-sm text-destructive">
                    Could not load requirements.{' '}
                    <Button variant="link" onClick={() => void checklist.refetch()}>
                      Retry
                    </Button>
                  </p>
                ) : (
                  <Select
                    value={requirementId || 'other'}
                    disabled={Boolean(checklistItem)}
                    onValueChange={(value) => {
                      setRequirementId(value === 'other' ? '' : value || '');
                      setFile(null);
                    }}
                  >
                    <SelectTrigger>
                      <SelectValue>
                        {requirement?.name ?? checklistItem?.requirement.name ?? 'Other document'}
                      </SelectValue>
                    </SelectTrigger>
                    <SelectContent>
                      <SelectItem value="other">Other document</SelectItem>
                      {checklist.data?.map(
                        (item) =>
                          item.requirement.id && (
                            <SelectItem
                              key={item.requirement.id}
                              value={item.requirement.id}
                              disabled={!item.canUpload}
                            >
                              {item.requirement.name}
                            </SelectItem>
                          ),
                      )}
                    </SelectContent>
                  </Select>
                )}
                {requirement && (
                  <p className="text-xs text-muted-foreground">
                    {requirement.description}{' '}
                    {requirement.allowedFileTypes
                      ?.split(',')
                      .map((value) =>
                        getEnumLabel(
                          'BranchDocumentRequirements',
                          'allowedFileTypes',
                          value.trim(),
                        ),
                      )
                      .join(', ')}{' '}
                    · Up to {requirement.maxFileSizeMb} MB
                  </p>
                )}
              </div>
            )}
            {!requirementId && (
              <div className="space-y-1.5">
                <Label>Document category</Label>
                <Select value={purpose} onValueChange={(value) => setPurpose(value || '')}>
                  <SelectTrigger>
                    <SelectValue placeholder="Select category">
                      {purposeOptions.find((option) => option.value === purpose)?.label}
                    </SelectValue>
                  </SelectTrigger>
                  <SelectContent>
                    {purposeOptions.map((option) => (
                      <SelectItem key={option.value} value={option.value}>
                        {option.label}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              </div>
            )}
            <div className="space-y-1.5">
              <Label htmlFor="document-file">File</Label>
              <Input
                id="document-file"
                type="file"
                accept={
                  requirementId
                    ? requirement?.allowedFileTypes
                        ?.split(',')
                        .map((value) => (value.trim() === 'Image' ? 'image/*' : '.pdf'))
                        .join(',')
                    : 'image/*,.pdf,video/*,audio/*'
                }
                onChange={(event) => setFile(event.currentTarget.files?.[0] || null)}
              />
              {file && (
                <p className="text-xs">
                  {file.name} · {(file.size / (1024 * 1024)).toFixed(1)} MB
                </p>
              )}
            </div>
            <div className="space-y-1.5">
              <Label htmlFor="document-expiry">
                Expiry date <span className="text-muted-foreground">(optional)</span>
              </Label>
              <Input
                id="document-expiry"
                type="date"
                value={expiryDate}
                onChange={(event) => setExpiryDate(event.target.value)}
              />
            </div>
            {error && (
              <p role="alert" className="text-sm text-destructive">
                {error}
              </p>
            )}
          </div>
        </DialogBody>
        <DialogFooter>
          <Button variant="outline" onClick={requestClose}>
            Cancel
          </Button>
          <Button
            disabled={
              mutation.isPending ||
              checklist.isError ||
              checklist.isFetching ||
              Boolean(requirementId && !selectedRequirement?.canUpload)
            }
            onClick={() => void upload()}
          >
            {mutation.isPending ? 'Uploading…' : 'Upload document'}
          </Button>
        </DialogFooter>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}

interface PreviewDialogProps {
  file: SeyalFeaturesFilesAttachmentsFileResponse | null;
  onOpenChange: (open: boolean) => void;
  canReview: boolean;
  onReviewed: () => void;
  onDeleted: (id: string) => void;
}

export function DocumentPreviewDialog({
  file,
  onOpenChange,
  canReview,
  onReviewed,
  onDeleted,
}: PreviewDialogProps) {
  const queryClient = useQueryClient();
  const [notes, setNotes] = useState('');
  const [error, setError] = useState('');
  const [reviewing, setReviewing] = useState(false);
  useEffect(() => {
    setNotes('');
    setError('');
  }, [file?.id]);
  const urlQuery = useSeyalFeaturesFilesAttachmentsGetFileDownloadUrlEndpoint(file?.id || '', {
    query: { enabled: Boolean(file?.id), staleTime: 0, refetchOnMount: 'always' },
  });
  const review = async (status: 'Verified' | 'Rejected') => {
    if (
      reviewing ||
      !file?.id ||
      !file.concurrencyToken ||
      (status === 'Verified' ? !file.canVerify : !file.canReject)
    )
      return;
    if (status === 'Rejected' && !notes.trim()) {
      setError('Add a note explaining why this document was rejected.');
      return;
    }
    setReviewing(true);
    try {
      await seyalFeaturesFilesAttachmentsVerifyDocumentEndpoint(
        file.id,
        {
          status: status as SeyalDomainEnumsVerificationStatus,
          verificationNotes: status === 'Rejected' ? notes.trim() : undefined,
        },
        { headers: { 'If-Match': file.concurrencyToken } },
      );
      toast.add({
        title: status === 'Verified' ? 'Document verified' : 'Document rejected',
        type: 'success',
      });
      await invalidateDocuments(queryClient);
      onReviewed();
      onOpenChange(false);
    } catch (cause) {
      const statusCode = (cause as { response?: { status?: number } })?.response?.status;
      setError(
        statusCode === 412
          ? 'This document changed while you were reviewing it. The list has been refreshed.'
          : 'Could not update this document.',
      );
      await invalidateDocuments(queryClient);
    } finally {
      setReviewing(false);
    }
  };
  const url = urlQuery.data?.url;
  const image = file?.contentType?.startsWith('image/');
  const pdf = file?.contentType === 'application/pdf';

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: Boolean(notes.trim()),
    disabled: reviewing,
    onClose: () => onOpenChange(false),
    active: Boolean(file),
  });
  return (
    <Dialog open={Boolean(file)} onOpenChange={handleOpenChange}>
      <DialogContent layout="wide">
        <DialogHeader>
          <DialogTitle>{file?.name || 'Document'}</DialogTitle>
        </DialogHeader>
        <DialogBody>
          {file && (
            <div className="grid gap-4 lg:grid-cols-[minmax(0,1fr)_260px]">
              <div className="flex min-h-64 items-center justify-center overflow-hidden rounded-lg bg-muted p-2">
                {urlQuery.isLoading ? (
                  <p className="text-sm text-muted-foreground">Loading preview…</p>
                ) : image && url ? (
                  <img
                    src={url}
                    alt={file.name}
                    className="max-h-[65vh] max-w-full object-contain"
                  />
                ) : pdf && url ? (
                  <iframe title={file.name} src={url} className="h-[65vh] w-full rounded-md" />
                ) : (
                  <p className="text-sm text-muted-foreground">
                    Preview is unavailable for this file type.
                  </p>
                )}
              </div>
              <aside className="space-y-3 text-sm">
                <StatusBadge status={file.verificationStatus} />
                {file.requirementName && (
                  <p>
                    <span className="text-muted-foreground">Requirement</span>
                    <br />
                    {file.requirementName}
                  </p>
                )}
                <p>
                  <span className="text-muted-foreground">Employee</span>
                  <br />
                  {file.employeeName || '-'} {file.employeeCode ? `(${file.employeeCode})` : ''}
                </p>
                <p>
                  <span className="text-muted-foreground">Category</span>
                  <br />
                  {file.purpose ? getEnumLabel('Files', 'purpose', file.purpose) : '-'}
                </p>
                <p>
                  <span className="text-muted-foreground">Uploaded</span>
                  <br />
                  {file.createdAt ? format(new Date(file.createdAt), 'PPp') : '-'}
                </p>
                <p>
                  <span className="text-muted-foreground">Expiry date</span>
                  <br />
                  {file.expiryDate || '-'}
                </p>
                {file.verificationNotes && (
                  <p>
                    <span className="text-muted-foreground">Review note</span>
                    <br />
                    {file.verificationNotes}
                  </p>
                )}
                {url && (
                  <a
                    href={url}
                    download={file.name}
                    target="_blank"
                    rel="noreferrer"
                    className="inline-flex items-center gap-2 text-primary hover:underline"
                  >
                    <Download className="size-4" />
                    Download
                  </a>
                )}
              </aside>
            </div>
          )}
          {canReview && file?.verificationStatus !== 'Verified' && (
            <div className="space-y-2">
              <Label htmlFor="verification-notes">
                Review note <span className="text-muted-foreground">(required to reject)</span>
              </Label>
              <Textarea
                id="verification-notes"
                value={notes}
                onChange={(event) => setNotes(event.target.value)}
                maxLength={1024}
              />
            </div>
          )}
          {error && (
            <p role="alert" className="text-sm text-destructive">
              {error}
            </p>
          )}
        </DialogBody>
        <DialogFooter>
          {canReview && file?.verificationStatus !== 'Verified' && (
            <>
              <Button
                variant="outline"
                disabled={reviewing || !file?.concurrencyToken}
                access={capability(file?.canReject, file?.rejectDenialReason)}
                onClick={() => void review('Rejected')}
              >
                Reject
              </Button>
              <Button
                disabled={reviewing || !file?.concurrencyToken}
                access={capability(file?.canVerify, file?.verifyDenialReason)}
                onClick={() => void review('Verified')}
              >
                Verify
              </Button>
            </>
          )}
          {file && (
            <DeleteAttachmentAction
              file={file}
              onDeleted={onDeleted}
              onReloadRequired={() => onOpenChange(false)}
            />
          )}
          <Button variant="ghost" disabled={reviewing} onClick={requestClose}>
            Close
          </Button>
        </DialogFooter>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
