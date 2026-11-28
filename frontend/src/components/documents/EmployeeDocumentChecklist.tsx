import { Upload } from '@/components/ui/icons';
import { TableActionButton } from '@/components/common/TableActionButton';
import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type {
  SeyalFeaturesFilesAttachmentsEmployeeDocumentChecklistItem as ChecklistItem,
  SeyalFeaturesFilesAttachmentsFileResponse as Document,
} from '@/api/models';

import { Badge } from '@/components/ui/badge';
import { Card, CardHeader, CardTitle, CardContent } from '@/components/ui/card';
import {
  Table,
  TableHeader,
  TableBody,
  TableRow,
  TableHead,
  TableCell,
} from '@/components/ui/table';
import { Spinner } from '@/components/ui/spinner';
import { Empty, EmptyDescription } from '@/components/ui/empty';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { getEnumLabel } from '@/schema';
import {
  DocumentPreviewDialog,
  DocumentUploadDialog,
  StatusBadge,
} from './EmployeeDocumentDialogs';
import { invalidateDocuments, useDocumentChecklist } from './documentQueries';

export function EmployeeDocumentChecklist({
  employeeId,
  employeeName,
  selfService = false,
}: {
  employeeId: string;
  employeeName?: string;
  selfService?: boolean;
}) {
  const query = useDocumentChecklist(employeeId, selfService);
  const client = useQueryClient();
  const [upload, setUpload] = useState<ChecklistItem | null>(null);
  const [preview, setPreview] = useState<Document | null>(null);
  const refresh = () => void invalidateDocuments(client);
  return (
    <>
      <Card className="gap-3">
        <CardHeader>
          <CardTitle className="text-sm">Document requirements</CardTitle>
        </CardHeader>
        <CardContent className="p-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Document</TableHead>
                <TableHead>Required</TableHead>
                <TableHead>Status</TableHead>
                <TableHead className="text-right">Actions</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {query.isPending || query.isError || !query.data?.length ? (
                <TableRow>
                  <TableCell colSpan={4}>
                    {query.isPending ? (
                      <div role="status" className="flex items-center justify-center gap-2 p-6">
                        <Spinner />
                        Loading requirements…
                      </div>
                    ) : query.isError ? (
                      <Alert variant="destructive">
                        <AlertDescription>Could not load document requirements.</AlertDescription>
                      </Alert>
                    ) : (
                      <Empty>
                        <EmptyDescription>No document requirements configured.</EmptyDescription>
                      </Empty>
                    )}
                  </TableCell>
                </TableRow>
              ) : (
                query.data.map((item) => (
                  <TableRow
                    key={item.requirement.id}
                    onActivate={
                      item.currentUpload ? () => setPreview(item.currentUpload) : undefined
                    }
                  >
                    <TableCell className="min-w-48 whitespace-normal">
                      <p className="font-medium">{item.requirement.name}</p>
                      {item.requirement.description && (
                        <p className="mt-1 text-xs text-muted-foreground">
                          {item.requirement.description}
                        </p>
                      )}
                      <p className="mt-1 text-xs text-muted-foreground">
                        {item.requirement.allowedFileTypes
                          ?.split(',')
                          .map((value) =>
                            getEnumLabel(
                              'BranchDocumentRequirements',
                              'allowedFileTypes',
                              value.trim(),
                            ),
                          )
                          .join(', ')}{' '}
                        · Up to {item.requirement.maxFileSizeMb} MB
                      </p>
                    </TableCell>
                    <TableCell>
                      <Badge variant="outline">
                        {item.requirement.isMandatory ? 'Required' : 'Optional'}
                      </Badge>
                    </TableCell>
                    <TableCell className="min-w-36 whitespace-normal">
                      {item.currentUpload ? (
                        <StatusBadge status={item.currentUpload.verificationStatus} />
                      ) : (
                        <Badge variant="secondary">Not uploaded</Badge>
                      )}
                      {item.currentUpload && !item.meetsCurrentConstraints && (
                        <p className="mt-1 text-xs text-destructive">
                          Does not meet current requirements.
                        </p>
                      )}
                      {item.currentUpload?.verificationNotes && (
                        <p className="mt-1 text-xs text-muted-foreground">
                          {item.currentUpload.verificationNotes}
                        </p>
                      )}
                      {item.currentUpload?.verifiedByName && (
                        <p className="mt-1 text-xs text-muted-foreground">
                          Reviewed by {item.currentUpload.verifiedByName}
                        </p>
                      )}
                    </TableCell>
                    <TableCell>
                      <div className="flex justify-end gap-1">
                        {item.canUpload && (
                          <TableActionButton
                            disabled={Boolean(
                              item.currentUpload && !item.currentUpload.concurrencyToken,
                            )}
                            onClick={() => setUpload(item)}
                            label={item.currentUpload ? 'Replace document' : 'Upload document'}
                          >
                            <Upload aria-hidden="true" />
                          </TableActionButton>
                        )}
                      </div>
                    </TableCell>
                  </TableRow>
                ))
              )}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      {upload && (
        <DocumentUploadDialog
          open
          onOpenChange={(open) => !open && setUpload(null)}
          employeeId={employeeId}
          employeeName={employeeName}
          selfService={selfService}
          checklistItem={upload}
          onUploaded={refresh}
        />
      )}
      <DocumentPreviewDialog
        file={preview}
        onOpenChange={(open) => !open && setPreview(null)}
        canReview={!selfService}
        onReviewed={refresh}
        onDeleted={() => {
          setPreview(null);
          refresh();
        }}
      />
    </>
  );
}
