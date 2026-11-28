import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { NumberInput } from '@/components/common/NumberInput';
import { useRef, useState, type FormEvent } from 'react';
import { isAxiosError } from 'axios';
import { v7 as uuidv7 } from 'uuid';
import type {
  SeyalFeaturesApprovalsApprovalDetailResponse as Detail,
  SeyalFeaturesApprovalsApprovalDecision as Decision,
  SeyalFeaturesApprovalsApprovalDecisionRequest as DecisionRequest,
} from '@/api/models';
import {
  seyalFeaturesApprovalsCreateApprovalDecisionEndpoint as decide,
  seyalFeaturesApprovalsCreateApprovalOverrideEndpoint as override,
} from '@/api/endpoints/approvals/approvals';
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
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Checkbox } from '@/components/ui/checkbox';
import { FilterSelect } from '@/components/common/filters';
import { getErrorMessage } from '@/lib/errorUtils';

export interface ApprovalAction {
  decision: Decision;
  override: boolean;
}

export function ApprovalDecisionDialog({
  detail,
  action,
  onClose,
  onSuccess,
  onStale,
}: {
  detail: Detail;
  action: ApprovalAction;
  onClose: () => void;
  onSuccess: (result: Detail) => void;
  onStale: () => void;
}) {
  const [initialDecision] = useState(action.decision);
  const [decision, setDecision] = useState(initialDecision);
  const [initialValues] = useState<Record<string, string | boolean>>(() =>
    Object.fromEntries(
      (detail.decisionFields || [])
        .filter((field) => field.override === action.override && field.decision === action.decision)
        .map((field) => [
          field.key,
          field.booleanValue ??
            field.dateValue ??
            (field.moneyValue != null ? String(field.moneyValue) : ''),
        ]),
    ),
  );
  const [values, setValues] = useState<Record<string, string | boolean>>(initialValues);
  const [busy, setBusy] = useState(false);
  const [stale, setStale] = useState(false);
  const [error, setError] = useState('');
  const submitting = useRef(false);
  const attempt = useRef<{ fingerprint: string; key: string } | null>(null);
  const fields = (detail.decisionFields || []).filter(
    (field) => field.override === action.override && field.decision === decision,
  );
  const knownKeys = [
    'reason',
    'terms.approvedAmount',
    'terms.approvedLastWorkingDay',
    'terms.waiveNoticeShortfall',
  ];
  const unsupported = fields.some((field) => !knownKeys.includes(field.key));
  const token = action.override ? detail.concurrencyToken : detail.myApprovalStepConcurrencyToken;
  const permitted =
    detail.isCurrent &&
    detail.roundStatus === 'Pending' &&
    (action.override
      ? detail.canOverride
      : decision === 'Approve'
        ? detail.canApprove
        : detail.canReject);
  const setValue = (key: string, value: string | boolean) =>
    setValues((previous) => ({ ...previous, [key]: value }));
  const title = action.override
    ? 'Override decision'
    : decision === 'Approve'
      ? 'Approve request'
      : 'Reject request';

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (submitting.current || stale || !permitted || !token || !detail.approvalId || unsupported)
      return;
    const body: DecisionRequest = { decision };
    for (const field of fields) {
      const value = values[field.key];
      if (field.required && (typeof value === 'string' ? !value.trim() : value == null)) {
        setError(`${field.label} is required.`);
        return;
      }
      if (field.readOnly) continue;
      if (field.key === 'reason')
        body.reason = typeof value === 'string' ? value.trim() || undefined : undefined;
      else if (field.key === 'terms.approvedAmount' && value !== '' && value != null) {
        const amount = Number(value);
        if (
          !Number.isFinite(amount) ||
          (field.minimum != null && amount < field.minimum) ||
          (field.maximum != null && amount > field.maximum)
        ) {
          setError('Enter an approved amount within the allowed range.');
          return;
        }
        body.terms = { ...body.terms, approvedAmount: amount };
      } else if (
        field.key === 'terms.approvedLastWorkingDay' &&
        typeof value === 'string' &&
        value
      ) {
        body.terms = { ...body.terms, approvedLastWorkingDay: value };
      } else if (field.key === 'terms.waiveNoticeShortfall' && typeof value === 'boolean') {
        body.terms = { ...body.terms, waiveNoticeShortfall: value };
      }
    }
    const fingerprint = JSON.stringify([detail.approvalId, action.override, token, body]);
    if (attempt.current?.fingerprint !== fingerprint)
      attempt.current = { fingerprint, key: uuidv7() };
    submitting.current = true;
    setBusy(true);
    setError('');
    try {
      const result = await (action.override ? override : decide)(detail.approvalId, body, {
        headers: { 'If-Match': token, 'Idempotency-Key': attempt.current.key },
      });
      onSuccess(result);
    } catch (failure) {
      if (isAxiosError(failure) && [409, 412].includes(failure.response?.status || 0)) {
        setStale(true);
        onStale();
        setError(
          'This request changed. Close this form and review the latest details before continuing.',
        );
      } else
        setError(getErrorMessage(failure, 'Could not record your decision. Please try again.'));
    } finally {
      submitting.current = false;
      setBusy(false);
    }
  }

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      decision !== initialDecision || JSON.stringify(values) !== JSON.stringify(initialValues),
    disabled: busy,
    onClose: () => {
      if (!submitting.current) onClose();
    },
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="one-column" showCloseButton={!busy}>
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          <DialogDescription>
            {action.override
              ? 'This replaces the pending review outcome and cancels outstanding approvals. A reason is required.'
              : `Record your decision for ${detail.employeeName || 'this employee'}.`}
          </DialogDescription>
        </DialogHeader>
        <form onSubmit={submit} className="dialog-form">
          <DialogBody>
            <fieldset disabled={busy || stale} className="space-y-4">
              {action.override && (
                <div className="space-y-2">
                  <Label>Decision</Label>
                  <FilterSelect
                    clearable={false}
                    value={decision}
                    options={[
                      { value: 'Approve', label: 'Approve' },
                      { value: 'Reject', label: 'Reject' },
                    ]}
                    onValueChange={(value) => {
                      setDecision(value as Decision);
                      setValues(
                        Object.fromEntries(
                          (detail.decisionFields || [])
                            .filter((field) => field.override && field.decision === value)
                            .map((field) => [
                              field.key,
                              field.key === 'reason'
                                ? values.reason || ''
                                : (field.booleanValue ??
                                  field.dateValue ??
                                  (field.moneyValue != null ? String(field.moneyValue) : '')),
                            ]),
                        ),
                      );
                      setError('');
                    }}
                  />
                </div>
              )}
              {fields
                .filter((field) => knownKeys.includes(field.key))
                .map((field) => {
                  const DecisionInput = field.type === 'Money' ? NumberInput : Input;
                  return (
                    <div className="space-y-2" key={field.key}>
                      <Label htmlFor={`approval-${field.key}`}>
                        {field.label}
                        {field.currency ? ` (${field.currency})` : ''}
                        {field.required ? ' *' : ''}
                        {field.readOnly ? ' · Agreed' : ''}
                      </Label>
                      {field.type === 'Boolean' ? (
                        <div className="flex items-center gap-2">
                          <Checkbox
                            id={`approval-${field.key}`}
                            checked={values[field.key] === true}
                            disabled={field.readOnly}
                            onCheckedChange={(checked) => setValue(field.key, checked === true)}
                          />
                          <span className="text-sm">
                            {values[field.key] === true ? 'Yes' : 'No'}
                          </span>
                        </div>
                      ) : field.type === 'Text' ? (
                        <Textarea
                          id={`approval-${field.key}`}
                          value={String(values[field.key] ?? '')}
                          readOnly={field.readOnly}
                          required={field.required}
                          maxLength={field.maximumLength ?? undefined}
                          onChange={(event) => setValue(field.key, event.target.value)}
                        />
                      ) : (
                        <DecisionInput
                          id={`approval-${field.key}`}
                          {...(field.type === 'Money' ? {} : { type: 'date' as const })}
                          step={field.type === 'Money' ? 'any' : undefined}
                          min={field.type === 'Money' ? (field.minimum ?? undefined) : undefined}
                          max={field.type === 'Money' ? (field.maximum ?? undefined) : undefined}
                          value={String(values[field.key] ?? '')}
                          readOnly={field.readOnly}
                          required={field.required}
                          onChange={(event) => setValue(field.key, event.target.value)}
                        />
                      )}
                    </div>
                  );
                })}
            </fieldset>
            {(error || unsupported) && (
              <p role="alert" className="text-sm text-destructive">
                {unsupported ? 'This decision requires fields that are not supported yet.' : error}
              </p>
            )}
          </DialogBody>
          <DialogFooter>
            <Button type="button" variant="outline" disabled={busy} onClick={requestClose}>
              Cancel
            </Button>
            <Button
              mutation
              type="submit"
              variant={decision === 'Reject' ? 'destructive' : 'default'}
              disabled={busy || stale || unsupported || !permitted || !token}
            >
              {busy ? 'Submitting…' : action.override ? 'Confirm override' : 'Confirm decision'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
