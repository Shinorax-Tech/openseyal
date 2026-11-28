import { TableActionButton } from '@/components/common/TableActionButton';
import { capability } from '@/lib/access/permissions';
import { useState } from 'react';
import { isAxiosError } from 'axios';
import { useQueryClient } from '@tanstack/react-query';
import { Trash2 } from '@/components/ui/icons';
import {
  getSeyalFeaturesFilesAttachmentsGetFileDownloadUrlEndpointQueryKey,
  useSeyalFeaturesFilesAttachmentsDeleteFileEndpoint,
} from '@/api/endpoints/file-management/file-management';
import type {
  FastEndpointsProblemDetails,
  SeyalFeaturesFilesAttachmentsFileResponse as Attachment,
} from '@/api/models';
import { Button } from '@/components/ui/button';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { toast } from '@/components/ui/toast';
import { ifMatch } from '@/lib/batchEditor';
import { invalidateDocuments } from './documentQueries';
import { getErrorMessage } from '@/lib/errorUtils';

export function DeleteAttachmentAction({
  file,
  onDeleted,
  onReloadRequired,
}: {
  file: Attachment;
  onDeleted: (id: string) => void;
  onReloadRequired?: () => void;
}) {
  const client = useQueryClient();
  const [target, setTarget] = useState<Attachment | null>(null);
  const [error, setError] = useState<string | null>(null);
  const mutation = useSeyalFeaturesFilesAttachmentsDeleteFileEndpoint({
    request: { headers: { 'If-Match': ifMatch(target?.concurrencyToken) } },
  });
  if (!file.id || file.deletedAt) return null;

  const refresh = () => invalidateDocuments(client);
  const remove = async () => {
    if (
      !file.canDelete ||
      !target?.canDelete ||
      !target.id ||
      !target.concurrencyToken ||
      mutation.isPending
    )
      return;
    try {
      await mutation.mutateAsync({ id: target.id });
      client.removeQueries({
        queryKey: getSeyalFeaturesFilesAttachmentsGetFileDownloadUrlEndpointQueryKey(target.id),
      });
      void refresh();
      toast.add({ title: 'Document deleted', type: 'success' });
      setTarget(null);
      onDeleted(target.id);
    } catch (failure) {
      const response = isAxiosError<FastEndpointsProblemDetails>(failure)
        ? failure.response
        : undefined;
      if (response?.status === 412 || response?.status === 404) {
        void refresh();
        toast.add({
          title: 'Document not deleted',
          description:
            response.status === 412
              ? 'This document changed elsewhere. Review the refreshed document before deleting it.'
              : 'This document is no longer available.',
          type: 'error',
        });
        setTarget(null);
        onReloadRequired?.();
      } else {
        const reasons = response?.data?.errors
          ?.map((item) => item.reason)
          .filter(Boolean)
          .join(' ');
        setError(
          response?.status === 403
            ? 'You do not have permission to delete this document.'
            : reasons || getErrorMessage(failure, 'Could not delete this document.'),
        );
      }
    }
  };
  return (
    <>
      <TableActionButton
        access={capability(file.canDelete, file.deleteDenialReason)}
        disabled={!file.concurrencyToken}
        onClick={() => {
          setTarget(file);
          setError(null);
        }}
        label={`Delete ${file.name || 'document'}`}
        tone="destructive"
      >
        <Trash2 aria-hidden="true" />
      </TableActionButton>
      <Dialog
        open={Boolean(target)}
        onOpenChange={(open) => {
          if (!open && !mutation.isPending) setTarget(null);
        }}
      >
        <DialogContent layout="one-column">
          <DialogHeader>
            <DialogTitle>Delete document?</DialogTitle>
            <DialogDescription>
              Remove {target?.name || 'this document'}? Files linked to processed requests may not
              be deleted.
            </DialogDescription>
          </DialogHeader>
          <DialogBody>
            {error && (
              <p role="alert" className="text-sm text-destructive">
                {error}
              </p>
            )}
          </DialogBody>
          <DialogFooter>
            <Button variant="outline" disabled={mutation.isPending} onClick={() => setTarget(null)}>
              Cancel
            </Button>
            <Button
              variant="destructive"
              access={capability(file.canDelete, file.deleteDenialReason)}
              disabled={mutation.isPending || !target?.concurrencyToken}
              onClick={() => void remove()}
            >
              {mutation.isPending ? 'Deleting…' : 'Delete document'}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
