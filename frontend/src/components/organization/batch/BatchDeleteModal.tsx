import { getErrorMessage } from '@/lib/errorUtils';
import React, { useState } from 'react';
import {
  Trash2,
  Loader2,
  CheckCircle,
  XCircle,
  AlertTriangle,
  Copy,
  Check,
  RotateCw,
} from '@/components/ui/icons';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogDescription,
  DialogFooter,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { parseBatchOperationResult, BatchItemSummary } from '@/lib/batchOperations';
import { SeyalFeaturesCommonBatchOperationResponse } from '@/api/models';

export interface BatchDeleteItem {
  id: string;
  name: string;
  concurrencyToken?: string;
}

interface BatchDeleteModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  entityTypeLabel: string;
  items: BatchDeleteItem[];
  onExecuteBatchDelete: (
    items: Array<{ id: string; ifMatch?: string }>,
  ) => Promise<SeyalFeaturesCommonBatchOperationResponse | void>;
  onSuccess: () => void;
}

export const BatchDeleteModal: React.FC<BatchDeleteModalProps> = ({
  open,
  onOpenChange,
  entityTypeLabel,
  items,
  onExecuteBatchDelete,
  onSuccess,
}) => {
  const [isDeleting, setIsDeleting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [resultSummary, setResultSummary] = useState<{
    totalProcessed: number;
    successCount: number;
    failureCount: number;
    items: BatchItemSummary[];
  } | null>(null);
  const [copied, setCopied] = useState(false);

  const handleConfirmDelete = async () => {
    setIsDeleting(true);
    setError(null);
    setResultSummary(null);

    try {
      const payload = items.map((i) => ({
        id: i.id,
        ifMatch: i.concurrencyToken ? `"${i.concurrencyToken.replace(/^"|"$/g, '')}"` : undefined,
      }));

      const res = await onExecuteBatchDelete(payload);

      if (res && (res.successful || res.failed)) {
        // Parse 207 Multi-Status
        const parsed = parseBatchOperationResult(res, items);
        setResultSummary(parsed);
        if (parsed.successCount > 0) {
          onSuccess();
        }
        if (parsed.failureCount === 0) {
          setTimeout(() => {
            onOpenChange(false);
            setResultSummary(null);
          }, 1200);
        }
      } else {
        // Simple success
        onSuccess();
        onOpenChange(false);
      }
    } catch (err: unknown) {
      setError(getErrorMessage(err, 'Failed to execute batch deletion.'));
    } finally {
      setIsDeleting(false);
    }
  };

  const handleCopyLogs = () => {
    if (!resultSummary) return;
    const text = resultSummary.items
      .map(
        (it) =>
          `[${it.success ? 'SUCCESS' : 'FAILED'}] ${it.name} (${it.id || 'N/A'}) - ${
            it.success ? `Status ${it.status}` : it.errorMessage
          }`,
      )
      .join('\n');
    navigator.clipboard.writeText(text);
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  };

  const handleClose = () => {
    setResultSummary(null);
    setError(null);
    onOpenChange(false);
  };

  return (
    <Dialog open={open} onOpenChange={handleClose}>
      <DialogContent layout="one-column">
        <DialogHeader>
          <div className="flex items-center gap-2 text-destructive">
            <Trash2 className="h-5 w-5" />
            <DialogTitle className="font-serif text-base font-bold text-foreground">
              Delete {items.length} {entityTypeLabel}
            </DialogTitle>
          </div>
          <DialogDescription className="text-xs text-muted-foreground">
            {resultSummary
              ? 'Results'
              : `Are you sure you want to delete ${items.length} ${entityTypeLabel.toLowerCase()}?`}
          </DialogDescription>
        </DialogHeader>

        <DialogBody>
          <div className="space-y-4 py-2">
            {error && (
              <Alert variant="destructive">
                <AlertTriangle className="size-4" />
                <AlertDescription>{error}</AlertDescription>
              </Alert>
            )}

            {/* When Results Are Available */}
            {resultSummary ? (
              <div className="space-y-3">
                {/* Summary Stats Bar */}
                <div className="flex items-center justify-between rounded-lg border border-border bg-muted/40 p-3 text-xs">
                  <div className="flex items-center gap-2">
                    <Badge
                      variant="outline"
                      className="border-success/30 bg-success-soft font-bold text-success"
                    >
                      {resultSummary.successCount} Succeeded
                    </Badge>
                    {resultSummary.failureCount > 0 && (
                      <Badge variant="destructive" className="font-bold">
                        {resultSummary.failureCount} Failed
                      </Badge>
                    )}
                  </div>
                  <Button
                    type="button"
                    variant="ghost"
                    size="xs"
                    onClick={handleCopyLogs}
                    className="h-6 cursor-pointer px-2 text-[11px] text-muted-foreground hover:text-foreground"
                  >
                    {copied ? (
                      <>
                        <Check className="mr-1 h-3.5 w-3.5 text-success" />
                        Copied
                      </>
                    ) : (
                      <>
                        <Copy className="mr-1 h-3.5 w-3.5" />
                        Copy Error Log
                      </>
                    )}
                  </Button>
                </div>

                {/* Item-by-item status listing */}
                <div className="max-h-60 divide-y divide-border overflow-y-auto rounded-lg border border-border bg-card">
                  {resultSummary.items.map((it, idx) => (
                    <div
                      key={it.id || idx}
                      className="flex items-start justify-between gap-3 p-2.5 text-xs"
                    >
                      <div className="flex min-w-0 items-start gap-2">
                        {it.success ? (
                          <CheckCircle className="mt-0.5 h-4 w-4 shrink-0 text-success" />
                        ) : (
                          <XCircle className="mt-0.5 h-4 w-4 shrink-0 text-destructive" />
                        )}
                        <div className="min-w-0">
                          <p className="truncate font-semibold text-foreground">{it.name}</p>
                          {!it.success && (
                            <p className="mt-0.5 text-[11px] leading-relaxed font-medium text-destructive">
                              {it.errorMessage}
                            </p>
                          )}
                        </div>
                      </div>
                      <Badge variant="outline" className="shrink-0 text-[10px]">
                        {it.success ? 'Success' : 'Failed'}
                      </Badge>
                    </div>
                  ))}
                </div>
              </div>
            ) : (
              /* Confirmation Staging List */
              <div className="space-y-3">
                <p className="text-xs leading-relaxed text-muted-foreground">
                  This action will delete the selected records.
                </p>

                <div className="max-h-52 divide-y divide-border overflow-y-auto rounded-lg border border-border bg-card">
                  {items.map((item) => (
                    <div key={item.id} className="flex items-center justify-between p-2.5 text-xs">
                      <span className="truncate font-semibold text-foreground">{item.name}</span>
                    </div>
                  ))}
                </div>
              </div>
            )}
          </div>
        </DialogBody>

        <DialogFooter className="flex items-center justify-between pt-2 sm:justify-between">
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={handleClose}
            className="cursor-pointer text-xs"
          >
            {resultSummary ? 'Close' : 'Cancel'}
          </Button>

          {!resultSummary ? (
            <Button
              type="button"
              variant="destructive"
              size="sm"
              disabled={isDeleting || items.length === 0}
              onClick={handleConfirmDelete}
              className="cursor-pointer gap-1.5 text-xs font-semibold"
            >
              {isDeleting ? (
                <>
                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  <span>Deleting...</span>
                </>
              ) : (
                <>
                  <Trash2 className="h-3.5 w-3.5" />
                  <span>Confirm Delete ({items.length})</span>
                </>
              )}
            </Button>
          ) : (
            resultSummary.failureCount > 0 && (
              <Button
                type="button"
                size="sm"
                onClick={handleConfirmDelete}
                className="cursor-pointer gap-1.5 text-xs font-semibold"
              >
                <RotateCw className="h-3.5 w-3.5" />
                <span>Retry Failed</span>
              </Button>
            )
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
};
