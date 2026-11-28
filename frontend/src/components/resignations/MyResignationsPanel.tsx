import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useResignationWorkflow } from './useResignationWorkflow';
import { SubmitResignationButton } from './SubmitResignationButton';
import { useSearchParams } from 'react-router-dom';
import { ResignationDetailSheet } from './ResignationDetailSheet';
import { useSeyalFeaturesCoreHRResignationsGetMyResignationsEndpoint } from '@/api/endpoints/resignations/resignations';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { getEnumLabel } from '@/schema';
import { ApprovalHistoryDisclosure } from '@/components/approvals/ApprovalHistoryDisclosure';

const statusVariant = (status?: string) => {
  if (status === 'Approved') return 'default';
  if (status === 'Rejected') return 'destructive';
  return 'secondary';
};

export function MyResignationsPanel() {
  const workflow = useResignationWorkflow();
  const [searchParams, setSearchParams] = useSearchParams();
  const setDetail = (id: string | null) =>
    setSearchParams((previous) => {
      const next = new URLSearchParams(previous);
      if (id) next.set('myResignation', id);
      else next.delete('myResignation');
      return next;
    });
  const query = useSeyalFeaturesCoreHRResignationsGetMyResignationsEndpoint({
    page: 1,
    pageSize: 50,
    orderBy: 'createdAt desc',
  });
  const task = workflow.task?.kind === 'withdraw' ? workflow.task : null;
  const withdrawTarget = task?.row;
  const withdrawReason = task?.reason ?? '';
  const withdraw = async () => {
    const result = await workflow.submit();
    if (result.ok)
      toast.add({
        title: 'Withdrawal submitted',
        description: 'Your request has been updated.',
        type: 'success',
      });
    else if (result.error)
      toast.add({
        title: 'Could not withdraw resignation',
        description: getErrorMessage(result.error, 'Please try again.'),
        type: 'error',
      });
  };

  const rows = query.data?.data ?? [];

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: Boolean(task?.reason.trim()),
    disabled: workflow.busy,
    onClose: workflow.close,
    active: Boolean(withdrawTarget),
  });
  return (
    <Card>
      <CardHeader className="flex flex-row items-center justify-between gap-3">
        <CardTitle>My Resignations</CardTitle>
        <SubmitResignationButton size="sm" />
      </CardHeader>
      <CardContent>
        {query.isLoading ? (
          <p className="text-sm text-muted-foreground">Loading requests…</p>
        ) : null}
        {query.isError ? (
          <p role="alert" className="text-sm text-destructive">
            Could not load resignation requests.
          </p>
        ) : null}
        {!query.isLoading && !query.isError && rows.length === 0 ? (
          <p className="text-sm text-muted-foreground">You have no resignation requests.</p>
        ) : null}
        <div className="space-y-3">
          {rows.map((row) => (
            <div
              key={row.id}
              className="flex flex-wrap items-center justify-between gap-3 rounded-lg border p-3"
            >
              <div className="min-w-0 space-y-1">
                <div className="flex flex-wrap items-center gap-2">
                  <Badge variant={statusVariant(row.status)}>
                    {getEnumLabel('Resignations', 'status', row.status || 'Pending')}
                  </Badge>
                  <span className="text-sm font-medium">
                    Requested last day: {row.requestedLastWorkingDay || '-'}
                  </span>
                </div>
                <p className="text-sm text-muted-foreground">{row.reason}</p>
                {row.status === 'Rejected' && row.rejectedReason ? (
                  <p className="text-sm text-destructive">Review note: {row.rejectedReason}</p>
                ) : null}
                {row.status === 'WithdrawalPending' ? (
                  <p className="text-xs text-muted-foreground">
                    Withdrawal request pending HR review.
                  </p>
                ) : null}
                {row.status === 'Approved' ? (
                  <p className="text-xs text-muted-foreground">
                    Approved last day: {row.approvedLastWorkingDay || '-'}
                  </p>
                ) : null}
                <ApprovalHistoryDisclosure rounds={row.approvalRounds} steps={row.approvalSteps} />
              </div>
              <div className="flex flex-wrap gap-2">
                <Button
                  size="sm"
                  variant="ghost"
                  disabled={!row.id}
                  onClick={() => row.id && setDetail(row.id)}
                >
                  View details
                </Button>
                {(row.status === 'Pending' || row.status === 'Approved') && (
                  <Button
                    size="sm"
                    variant="outline"
                    disabled={workflow.busy}
                    onClick={() => workflow.openWithdraw(row)}
                  >
                    {row.status === 'Pending' ? 'Withdraw' : 'Request withdrawal'}
                  </Button>
                )}
              </div>
            </div>
          ))}
        </div>
      </CardContent>

      <ResignationDetailSheet
        resignationId={searchParams.get('myResignation')}
        ownRequest
        onOpenChange={(open) => {
          if (!open) setDetail(null);
        }}
        actionsDisabled={workflow.busy}
        onWithdraw={(request) => {
          setDetail(null);
          workflow.openWithdraw(request);
        }}
      />

      <Dialog open={Boolean(withdrawTarget)} onOpenChange={handleOpenChange}>
        <DialogContent layout="one-column">
          <DialogHeader>
            <DialogTitle>
              {withdrawTarget?.status === 'Pending' ? 'Withdraw resignation' : 'Request withdrawal'}
            </DialogTitle>
            <DialogDescription>
              {withdrawTarget?.status === 'Pending'
                ? 'This will withdraw your pending resignation.'
                : 'HR must review your request to withdraw an approved resignation.'}
            </DialogDescription>
          </DialogHeader>
          <DialogBody>
            <div className="space-y-2">
              <Label htmlFor="withdrawal-reason">Reason (optional)</Label>
              <Textarea
                id="withdrawal-reason"
                value={withdrawReason}
                disabled={workflow.locked}
                onChange={(event) => workflow.send({ type: 'reason', value: event.target.value })}
                maxLength={1024}
              />
            </div>
            {workflow.state.status === 'stale' && (
              <p role="alert" className="text-sm text-destructive">
                This request changed. Close and reopen it to review the latest details.
              </p>
            )}
          </DialogBody>
          <DialogFooter>
            <Button variant="outline" onClick={requestClose} disabled={workflow.busy}>
              Cancel
            </Button>
            <Button mutation onClick={() => void withdraw()} disabled={!workflow.canSubmit}>
              {workflow.busy ? 'Submitting…' : 'Confirm'}
            </Button>
          </DialogFooter>
          {discardDialog}
        </DialogContent>
      </Dialog>
    </Card>
  );
}
