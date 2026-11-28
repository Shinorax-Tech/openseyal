import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useResignationWorkflow } from './useResignationWorkflow';
import { useSeyalFeaturesIdentityProfileGetMeEndpoint } from '@/api/endpoints/identity-access/identity-access';
import { useSeyalFeaturesCoreHRResignationsGetMyResignationsEndpoint } from '@/api/endpoints/resignations/resignations';
import {
  SeyalDomainEnumsResignationStatus as ResignationStatus,
  SeyalDomainEntitiesApprovalsApprovalRequestType as ApprovalRequestType,
} from '@/api/models';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { DatePicker } from '@/components/common/DatePicker';
import { ApprovalPreviewPanel } from '@/components/approvals/ApprovalPreviewPanel';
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
import { Textarea } from '@/components/ui/textarea';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';

export function SubmitResignationButton({ size = 'default' }: { size?: 'default' | 'sm' }) {
  const workflow = useResignationWorkflow();
  const { data: profile } = useSeyalFeaturesIdentityProfileGetMeEndpoint();
  const activeQuery = useSeyalFeaturesCoreHRResignationsGetMyResignationsEndpoint(
    createResourceQueryBuilder('Resignations')
      .setPage(1)
      .setPageSize(1)
      .addResourceCondition('status', ConditionalOperator.Equal, ResignationStatus.Pending)
      .or()
      .addResourceCondition('status', ConditionalOperator.Equal, ResignationStatus.Approved)
      .or()
      .addResourceCondition(
        'status',
        ConditionalOperator.Equal,
        ResignationStatus.WithdrawalPending,
      )
      .build(),
    { query: { enabled: Boolean(profile?.employeeId) } },
  );
  const task = workflow.task?.kind === 'draft' ? workflow.task : null;
  const createOpen = Boolean(task);
  const requestedLastWorkingDay = task?.day ?? null;
  const reason = task?.reason ?? '';
  const employeeComments = task?.comments ?? '';
  const submit = async () => {
    const result = await workflow.submit();
    if (result.ok)
      toast.add({
        title: 'Resignation submitted',
        description: 'Your request is pending review.',
        type: 'success',
      });
    else if (result.error)
      toast.add({
        title: 'Could not submit resignation',
        description: getErrorMessage(result.error, 'Please try again.'),
        type: 'error',
      });
  };

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: Boolean(task?.reason.trim() || task?.comments.trim() || task?.day),
    disabled: workflow.busy,
    onClose: workflow.close,
    active: createOpen,
  });
  if (!profile?.employeeId || !activeQuery.isSuccess || (activeQuery.data.count ?? 0) > 0)
    return null;

  return (
    <>
      <Button size={size} onClick={workflow.openDraft}>
        Submit resignation
      </Button>
      <Dialog open={createOpen} onOpenChange={handleOpenChange}>
        <DialogContent layout="one-column">
          <DialogHeader>
            <DialogTitle>Submit resignation</DialogTitle>
          </DialogHeader>
          <DialogBody>
            <div className="space-y-4">
              <div className="space-y-2">
                <Label>Requested last working day</Label>
                <DatePicker
                  value={requestedLastWorkingDay}
                  disabled={workflow.locked}
                  onChange={(value) => workflow.send({ type: 'day', value })}
                  clearable={false}
                />
              </div>
              <ApprovalPreviewPanel
                requestType={ApprovalRequestType.Resignation}
                date={requestedLastWorkingDay || undefined}
                enabled={createOpen && Boolean(requestedLastWorkingDay)}
              />
              <div className="space-y-2">
                <Label htmlFor="resignation-reason">Reason</Label>
                <Textarea
                  id="resignation-reason"
                  value={reason}
                  disabled={workflow.locked}
                  onChange={(event) => workflow.send({ type: 'reason', value: event.target.value })}
                  maxLength={1024}
                />
              </div>
              <div className="space-y-2">
                <Label htmlFor="resignation-comments">Comments (optional)</Label>
                <Input
                  id="resignation-comments"
                  value={employeeComments}
                  disabled={workflow.locked}
                  onChange={(event) =>
                    workflow.send({ type: 'comments', value: event.target.value })
                  }
                  maxLength={2048}
                />
              </div>
            </div>
          </DialogBody>
          <DialogFooter>
            <Button variant="outline" onClick={requestClose} disabled={workflow.busy}>
              Cancel
            </Button>
            <Button onClick={() => void submit()} disabled={!workflow.canSubmit}>
              {workflow.busy ? 'Submitting…' : 'Submit request'}
            </Button>
          </DialogFooter>
          {discardDialog}
        </DialogContent>
      </Dialog>
    </>
  );
}
