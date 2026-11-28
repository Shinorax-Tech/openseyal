import React from 'react';
import {
  AlertCircle,
  AlertTriangle,
  CalendarPlus,
  CheckCircle2,
  Loader2,
  RotateCcw,
} from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { DatePicker } from '@/components/common/DatePicker';
import { Badge } from '@/components/ui/badge';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import {
  Sheet,
  SheetContent,
  SheetBody,
  SheetFooter,
  SheetHeader,
  SheetTitle,
} from '@/components/ui/sheet';

interface TimesheetDialogsProps {
  editor: { stale: boolean; busy: boolean; draft: { employeeName: string } };
  onCancelEdit: () => void;
  onReloadEdit: () => void;
  multiStatusOpen: boolean;
  onMultiStatusOpenChange: (open: boolean) => void;
  multiStatusResult: {
    successful: number;
    failedItems: Array<{ id?: string; error?: string; reason?: string }>;
  } | null;
  onAcknowledgeResults: () => void;
  generateOpen: boolean;
  onGenerateOpenChange: (open: boolean) => void;
  generateSuccess: string | null;
  generateDate: string;
  onGenerateDateChange: (value: string) => void;
  generatePending: boolean;
  onGenerate: () => void;
}

export const TimesheetDialogs: React.FC<TimesheetDialogsProps> = (props) => {
  const {
    editor,
    onCancelEdit,
    onReloadEdit,
    multiStatusOpen,
    onMultiStatusOpenChange,
    multiStatusResult,
    onAcknowledgeResults,
    generateOpen,
    onGenerateOpenChange,
    generateSuccess,
    generateDate,
    onGenerateDateChange,
    generatePending,
    onGenerate,
  } = props;
  return (
    <>
      {/* Concurrency 412 Conflict Resolution Dialog */}
      <Dialog open={editor.stale} onOpenChange={(open) => !open && !editor.busy && onCancelEdit()}>
        <DialogContent layout="one-column">
          <DialogHeader className="space-y-2">
            <div className="flex items-center gap-3">
              <div className="flex h-10 w-10 items-center justify-center rounded-xl border border-warning/30 bg-warning-soft text-warning">
                <AlertTriangle className="h-5 w-5" />
              </div>
              <div>
                <DialogTitle className="font-serif text-lg font-semibold text-foreground">
                  Record Modified by Another User
                </DialogTitle>
                <DialogDescription className="text-xs text-muted-foreground">
                  The record was updated while you were editing.
                </DialogDescription>
              </div>
            </div>
          </DialogHeader>

          <DialogBody>
            <p className="py-2 text-xs leading-relaxed text-muted-foreground">
              The timesheet record for{' '}
              <span className="font-semibold text-foreground">{editor.draft.employeeName}</span> was
              updated by another supervisor or automated scheduler while you were editing. To
              prevent overwriting changes, please reload the latest record.
            </p>
          </DialogBody>

          <DialogFooter className="mt-4 flex items-center justify-end gap-2">
            <Button
              variant="outline"
              disabled={editor.busy}
              onClick={onCancelEdit}
              className="cursor-pointer border-border bg-card text-xs text-muted-foreground"
            >
              Dismiss
            </Button>
            <Button
              disabled={editor.busy}
              onClick={() => void onReloadEdit()}
              className="flex cursor-pointer items-center gap-1.5 bg-primary text-xs text-primary-foreground hover:bg-primary-hover"
            >
              <RotateCcw className="h-3.5 w-3.5" />
              Reload Latest Data
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* 207 Multi-Status Result Summary Drawer */}
      <Sheet open={multiStatusOpen} onOpenChange={onMultiStatusOpenChange}>
        <SheetContent className="border-l border-border bg-card text-foreground">
          <SheetHeader className="space-y-1">
            <SheetTitle className="flex items-center gap-2 font-serif text-lg font-semibold text-foreground">
              <AlertCircle className="h-5 w-5 text-warning" />
              Batch Update Results
            </SheetTitle>
          </SheetHeader>
          <SheetBody>
            <div className="mt-6 space-y-4">
              <div className="grid grid-cols-2 gap-3 rounded-xl border border-border bg-secondary/50 p-4">
                <div>
                  <p className="text-xs text-muted-foreground">Successful Updates</p>
                  <p className="font-mono text-xl font-bold text-success">
                    {multiStatusResult?.successful ?? 0}
                  </p>
                </div>
                <div>
                  <p className="text-xs text-muted-foreground">Conflicts / Failed</p>
                  <p className="font-mono text-xl font-bold text-destructive">
                    {multiStatusResult?.failedItems?.length ?? 0}
                  </p>
                </div>
              </div>

              <div className="space-y-2">
                <p className="text-xs font-semibold text-foreground">Failed Records</p>
                <div className="max-h-72 space-y-2 overflow-y-auto pr-1">
                  {multiStatusResult?.failedItems?.map((item, idx) => (
                    <div
                      key={idx}
                      className="space-y-1 rounded-xl border border-destructive/30 bg-secondary/60 p-3 text-xs"
                    >
                      <div className="flex items-center justify-between">
                        <span className="font-mono text-[11px] text-muted-foreground">
                          ID: {item.id?.slice(0, 8)}...
                        </span>
                        <Badge className="bg-destructive-soft text-[10px] text-destructive">
                          Conflict
                        </Badge>
                      </div>
                      <p className="text-[11px] text-destructive">{item.error}</p>
                    </div>
                  ))}
                </div>
              </div>
            </div>
          </SheetBody>
          <SheetFooter>
            <Button
              className="h-10 cursor-pointer rounded-xl bg-primary text-xs text-primary-foreground hover:bg-primary-hover"
              onClick={() => {
                onAcknowledgeResults();
              }}
            >
              Acknowledge & Refresh Grid
            </Button>
          </SheetFooter>
        </SheetContent>
      </Sheet>

      {/* Bulk Generate Timesheets Dialog */}
      <Dialog open={generateOpen} onOpenChange={onGenerateOpenChange}>
        <DialogContent layout="one-column">
          <DialogHeader className="space-y-2">
            <div className="flex items-center gap-3">
              <div className="flex h-10 w-10 items-center justify-center rounded-xl border border-primary/20 bg-primary-soft text-primary">
                <CalendarPlus className="h-5 w-5" />
              </div>
              <div>
                <DialogTitle className="font-serif text-lg font-semibold text-foreground">
                  Bulk Generate Daily Timesheets
                </DialogTitle>
                <DialogDescription className="text-xs text-muted-foreground">
                  Scans all active employees and generates missing Absent, RestDay, or Holiday
                  records.
                </DialogDescription>
              </div>
            </div>
          </DialogHeader>

          <DialogBody>
            <div className="mt-2 space-y-4">
              {generateSuccess && (
                <Alert className="flex items-center gap-2 rounded-xl border border-success/30 bg-success-soft px-3 py-2.5 text-xs text-success">
                  <CheckCircle2 className="h-4 w-4 shrink-0 text-success" />
                  <AlertDescription>{generateSuccess}</AlertDescription>
                </Alert>
              )}

              <div className="space-y-1.5">
                <label className="text-xs font-medium text-foreground">
                  Target Generation Date
                </label>
                <DatePicker
                  value={generateDate}
                  onChange={(value) => value && onGenerateDateChange(value)}
                  clearable={false}
                  className="border-border bg-card text-sm text-foreground focus:border-primary"
                />
              </div>
              <p className="text-[11px] text-muted-foreground">
                Pure domain evaluation will check holiday exemptions and work-week profiles for all
                staff without punches on this date.
              </p>
            </div>
          </DialogBody>

          <DialogFooter className="mt-4 flex items-center justify-end gap-2">
            <Button
              variant="outline"
              onClick={() => onGenerateOpenChange(false)}
              className="cursor-pointer border-border bg-card text-xs text-muted-foreground"
            >
              Cancel
            </Button>
            <Button
              disabled={generatePending}
              onClick={onGenerate}
              className="flex cursor-pointer items-center gap-1.5 bg-primary text-xs text-primary-foreground hover:bg-primary-hover"
            >
              {generatePending ? (
                <>
                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  Generating...
                </>
              ) : (
                'Run Bulk Generation'
              )}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
};
