import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useMemo, useState, type FormEvent } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  seyalFeaturesPayrollAdjustmentsCreatePayrollAdjustmentEndpoint as createAdjustment,
  seyalFeaturesPayrollAdjustmentsUpdatePayrollAdjustmentEndpoint as updateAdjustment,
} from '@/api/endpoints/payroll-adjustments/payroll-adjustments';
import { seyalFeaturesPayrollComponentsEarningsGetEarningComponentsEndpoint as getEarnings } from '@/api/endpoints/payroll-earning-components/payroll-earning-components';
import { seyalFeaturesPayrollComponentsDeductionsGetDeductionComponentsEndpoint as getDeductions } from '@/api/endpoints/payroll-deduction-components/payroll-deduction-components';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import {
  SeyalDomainEnumsComponentStatus as ComponentStatus,
  SeyalDomainEnumsPayslipLineItemType as LineType,
  type SeyalFeaturesPayrollAdjustmentsPayrollAdjustmentResponse as Adjustment,
} from '@/api/models';
import { DatePicker } from '@/components/common/DatePicker';
import { NumberInput } from '@/components/common/NumberInput';
import { SearchSelect } from '@/components/common/SearchSelect';
import { Button } from '@/components/ui/button';
import {
  Dialog,
  DialogBody,
  DialogContent,
  DialogFooter,
  DialogGrid,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Label } from '@/components/ui/label';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { Textarea } from '@/components/ui/textarea';
import { toast } from '@/components/ui/toast';
import { getErrorMessage, getErrorStatus } from '@/lib/errorUtils';
import { ConditionalOperator as Operator, createResourceQueryBuilder } from '@/lib/gridify';
import { getFieldOptions } from '@/schema';
import { refreshAdjustments } from './adjustmentQueries';

const typeOptions = getFieldOptions('PayrollAdjustments', 'adjustmentType').filter(
  ({ value }) => value === LineType.Earning || value === LineType.Deduction,
);

async function loadComponents(type: LineType, search: string, signal?: AbortSignal) {
  if (type === LineType.Earning) {
    const query = createResourceQueryBuilder('EarningComponents')
      .setPageSize(10)
      .addResourceCondition('status', Operator.Equal, ComponentStatus.Active)
      .addResourceOrderBy('displayName');
    if (search) query.and().addResourceCondition('displayName', Operator.Contains, search, false);
    const { data } = await getEarnings(
      { ...query.build(), includeDeleted: false },
      undefined,
      signal,
    );
    return (data ?? []).map((row) => {
      if (!row.id || !row.displayName) throw new Error('Could not load earning component options.');
      return { value: row.id, label: row.displayName };
    });
  }
  const query = createResourceQueryBuilder('DeductionComponents')
    .setPageSize(10)
    .addResourceCondition('status', Operator.Equal, ComponentStatus.Active)
    .addResourceOrderBy('deductionName');
  if (search) query.and().addResourceCondition('deductionName', Operator.Contains, search, false);
  const { data } = await getDeductions(
    { ...query.build(), includeDeleted: false },
    undefined,
    signal,
  );
  return (data ?? []).map((row) => {
    if (!row.id || !row.deductionName)
      throw new Error('Could not load deduction component options.');
    return { value: row.id, label: row.deductionName };
  });
}

export function PayrollAdjustmentDialog({
  adjustment,
  onClose,
  onSaved,
}: {
  adjustment?: Adjustment;
  onClose: () => void;
  onSaved: (row: Adjustment) => void;
}) {
  const client = useQueryClient();
  const [initialAttributionDate] = useState(adjustment?.attributionDate ?? null);
  const [attributionDate, setAttributionDate] = useState(initialAttributionDate);
  const [initialEmployeeId] = useState(adjustment?.employeeId ?? null);
  const [employeeId, setEmployeeId] = useState(initialEmployeeId);
  const [initialType] = useState(adjustment?.adjustmentType ?? null);
  const [type, setType] = useState(initialType);
  const [initialComponentId] = useState(adjustment?.componentId ?? null);
  const [componentId, setComponentId] = useState(initialComponentId);
  const [initialAmount] = useState(String(adjustment?.amount ?? ''));
  const [amount, setAmount] = useState(initialAmount);
  const [initialReason] = useState(adjustment?.reason ?? '');
  const [reason, setReason] = useState(initialReason);
  const [initialFrom] = useState(adjustment?.payPeriodStart ?? null);
  const [from, setFrom] = useState(initialFrom);
  const [initialTo] = useState(adjustment?.payPeriodEnd ?? null);
  const [to, setTo] = useState(initialTo);
  const [busy, setBusy] = useState(false);
  const [stale, setStale] = useState(false);
  const [error, setError] = useState('');
  const { loadEmployeeOptions } = useMemo(
    () => createLookupLoaders(LookupContext.PayrollAdjustmentTarget, { date: attributionDate }),
    [attributionDate],
  );
  const componentOptions = useMemo(
    () => type && ((search: string, signal?: AbortSignal) => loadComponents(type, search, signal)),
    [type],
  );
  const value = Number(amount);
  const complete =
    attributionDate &&
    employeeId &&
    componentId &&
    (type === LineType.Earning || type === LineType.Deduction) &&
    Number.isFinite(value) &&
    value !== 0 &&
    from &&
    to &&
    from <= to;

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!complete || busy || stale) return;
    const data = {
      employeeId,
      adjustmentType: type,
      componentId,
      amount: value,
      reason: reason.trim(),
      attributionDate,
      payPeriodStart: from,
      payPeriodEnd: to,
    };
    setBusy(true);
    setError('');
    try {
      let saved: Adjustment;
      if (adjustment) {
        if (!adjustment.id || !adjustment.concurrencyToken)
          throw new Error('Adjustment version unavailable.');
        saved = await updateAdjustment(adjustment.id, data, {
          headers: { 'If-Match': adjustment.concurrencyToken },
        });
      } else {
        saved = await createAdjustment(data);
      }
      toast.add({ title: adjustment ? 'Adjustment updated' : 'Adjustment added', type: 'success' });
      onSaved(saved);
    } catch (error) {
      const status = getErrorStatus(error);
      if (status === 409) void refreshAdjustments(client, adjustment?.id ? [adjustment.id] : []);
      if (status === 412 && adjustment?.id) {
        setStale(true);
        void refreshAdjustments(client, [adjustment.id]);
        setError('This adjustment has changed. Close this editor and reopen it.');
      } else {
        setError(getErrorMessage(error, 'Could not save adjustment.'));
      }
    } finally {
      setBusy(false);
    }
  }

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      attributionDate !== initialAttributionDate ||
      employeeId !== initialEmployeeId ||
      type !== initialType ||
      componentId !== initialComponentId ||
      amount !== initialAmount ||
      reason !== initialReason ||
      from !== initialFrom ||
      to !== initialTo,
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column" aria-describedby={undefined}>
        <DialogHeader>
          <DialogTitle>
            {adjustment ? 'Edit payroll adjustment' : 'Add payroll adjustment'}
          </DialogTitle>
        </DialogHeader>
        <form className="dialog-form" onSubmit={save}>
          <DialogBody>
            <DialogGrid>
              <div className="space-y-2">
                <Label htmlFor="adjustment-date">Attribution date</Label>
                <DatePicker
                  id="adjustment-date"
                  value={attributionDate}
                  disabled={busy}
                  onChange={(date) => {
                    setAttributionDate(date);
                    setEmployeeId(null);
                  }}
                />
              </div>
              <div className="space-y-2">
                <Label htmlFor="adjustment-employee">Employee</Label>
                <SearchSelect
                  id="adjustment-employee"
                  key={attributionDate}
                  value={employeeId}
                  loadOptions={loadEmployeeOptions}
                  onValueChange={setEmployeeId}
                  disabled={busy || !attributionDate}
                  initialOption={
                    adjustment?.employeeId && adjustment.employeeName
                      ? { value: adjustment.employeeId, label: adjustment.employeeName }
                      : null
                  }
                  placeholder={attributionDate ? 'Select employee' : 'Set attribution date first'}
                  searchPlaceholder="Search employees…"
                />
              </div>
              <div className="space-y-2">
                <Label htmlFor="adjustment-type">Type</Label>
                <Select
                  value={type}
                  disabled={busy}
                  onValueChange={(next: LineType | null) => {
                    setType(next);
                    setComponentId(null);
                  }}
                >
                  <SelectTrigger id="adjustment-type" className="w-full">
                    <SelectValue placeholder="Select type">
                      {typeOptions.find(({ value }) => value === type)?.label}
                    </SelectValue>
                  </SelectTrigger>
                  <SelectContent>
                    {typeOptions.map(({ value, label }) => (
                      <SelectItem value={value} key={value}>
                        {label}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              </div>
              <div className="space-y-2">
                <Label htmlFor="adjustment-component">Component</Label>
                <SearchSelect
                  id="adjustment-component"
                  key={type}
                  value={componentId}
                  onValueChange={setComponentId}
                  disabled={busy || !type}
                  loadOptions={componentOptions || undefined}
                  initialOption={
                    adjustment?.adjustmentType === type &&
                    adjustment?.componentId &&
                    adjustment.componentName
                      ? { value: adjustment.componentId, label: adjustment.componentName }
                      : null
                  }
                  placeholder={type ? 'Select component' : 'Set type first'}
                  searchPlaceholder="Search components…"
                />
              </div>
              <div className="space-y-2">
                <Label htmlFor="adjustment-from">Pay period start</Label>
                <DatePicker
                  id="adjustment-from"
                  value={from}
                  maxDate={to ?? undefined}
                  onChange={setFrom}
                  disabled={busy}
                />
              </div>
              <div className="space-y-2">
                <Label htmlFor="adjustment-to">Pay period end</Label>
                <DatePicker
                  id="adjustment-to"
                  value={to}
                  minDate={from ?? undefined}
                  onChange={setTo}
                  disabled={busy}
                />
              </div>
              <div className="space-y-2">
                <Label htmlFor="adjustment-amount">Amount</Label>
                <NumberInput
                  id="adjustment-amount"
                  value={amount}
                  required
                  step="any"
                  disabled={busy}
                  onChange={(event) => setAmount(event.target.value)}
                />
                {amount && value === 0 && (
                  <p className="text-xs text-destructive">Enter a nonzero amount.</p>
                )}
              </div>
              <div className="dialog-span-full space-y-2">
                <Label htmlFor="adjustment-reason">Reason</Label>
                <Textarea
                  id="adjustment-reason"
                  value={reason}
                  maxLength={1024}
                  disabled={busy}
                  onChange={(event) => setReason(event.target.value)}
                />
              </div>
            </DialogGrid>
            {error && (
              <p role="alert" className="text-sm text-destructive">
                {error}
              </p>
            )}
          </DialogBody>
          <DialogFooter>
            <Button type="button" variant="outline" disabled={busy} onClick={requestClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={!complete || busy || stale}>
              {busy ? 'Saving…' : adjustment ? 'Save changes' : 'Add adjustment'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
