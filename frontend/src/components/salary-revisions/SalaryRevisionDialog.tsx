import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useMemo, useState, type FormEvent } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { endOfMonth, format, parseISO } from 'date-fns';
import {
  seyalFeaturesPayrollSalaryRevisionsCreateSalaryRevisionEndpoint as createRevision,
  seyalFeaturesPayrollSalaryRevisionsUpdateSalaryRevisionEndpoint as updateRevision,
} from '@/api/endpoints/salary-revisions/salary-revisions';
import { seyalFeaturesPayrollComponentsEarningsGetEarningComponentsEndpoint as getEarnings } from '@/api/endpoints/payroll-earning-components/payroll-earning-components';
import { seyalFeaturesPayrollComponentsDeductionsGetDeductionComponentsEndpoint as getDeductions } from '@/api/endpoints/payroll-deduction-components/payroll-deduction-components';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import {
  SeyalDomainEnumsComponentValueType as ValueType,
  SeyalDomainEnumsPayslipLineItemType as LineType,
  type SeyalFeaturesPayrollSalaryRevisionsSalaryRevisionResponse as Revision,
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
import { Plus, Trash2 } from '@/components/ui/icons';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { toast } from '@/components/ui/toast';
import { getErrorMessage, getErrorStatus } from '@/lib/errorUtils';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';
import { getFieldOptions } from '@/schema';
import { refreshRevisions } from './revisionAccess';

type ComponentDraft = {
  key: string;
  componentId: string | null;
  componentName?: string | null;
  type: LineType;
  calculation: ValueType;
  value: string;
};
const calculationOptions = getFieldOptions('EarningComponents', 'valueType');

async function loadComponents(type: LineType, search: string, signal?: AbortSignal) {
  if (type === LineType.Earning) {
    const builder = createResourceQueryBuilder('EarningComponents').setPage(1).setPageSize(10);
    builder.addResourceOrderBy('displayName');
    if (search)
      builder.addResourceCondition('displayName', ConditionalOperator.Contains, search, false);
    const { data } = await getEarnings(
      { ...builder.build(), includeDeleted: false },
      undefined,
      signal,
    );
    return (data ?? []).map((row) => {
      if (!row.id || !row.displayName)
        throw new Error('Earning component options are unavailable.');
      return { value: row.id, label: row.displayName };
    });
  }
  const builder = createResourceQueryBuilder('DeductionComponents').setPage(1).setPageSize(10);
  builder.addResourceOrderBy('deductionName');
  if (search)
    builder.addResourceCondition('deductionName', ConditionalOperator.Contains, search, false);
  const { data } = await getDeductions(
    { ...builder.build(), includeDeleted: false },
    undefined,
    signal,
  );
  return (data ?? []).map((row) => {
    if (!row.id || !row.deductionName)
      throw new Error('Deduction component options are unavailable.');
    return { value: row.id, label: row.deductionName };
  });
}

export function SalaryRevisionDialog({
  revision,
  onClose,
  onSaved,
}: {
  revision?: Revision;
  onClose: () => void;
  onSaved: (revision: Revision) => void;
}) {
  const client = useQueryClient();
  const [initialEffectiveFrom] = useState(revision?.effectiveFrom ?? null);
  const [effectiveFrom, setEffectiveFrom] = useState(initialEffectiveFrom);
  const [employeeId, setEmployeeId] = useState<string | null>(null);
  const effectiveMonth = effectiveFrom?.slice(0, 7);
  const [initialPayoutMonth] = useState(revision?.payoutMonth?.slice(0, 7) ?? '');
  const [payoutMonth, setPayoutMonth] = useState(initialPayoutMonth);
  const [initialRevisedCtc] = useState(String(revision?.revisedCtc ?? ''));
  const [revisedCtc, setRevisedCtc] = useState(initialRevisedCtc);
  const [initialComponents] = useState<ComponentDraft[]>(() =>
    (revision?.components ?? []).map((item, index) => ({
      key: String(index),
      componentId: item.componentId ?? null,
      componentName: item.componentName,
      type: item.componentType ?? LineType.Earning,
      calculation: item.calculationType ?? ValueType.FlatAmount,
      value: String(item.value ?? ''),
    })),
  );
  const [components, setComponents] = useState<ComponentDraft[]>(initialComponents);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const { loadEmployeeOptions } = useMemo(
    () => createLookupLoaders(LookupContext.SalaryRevisionTarget, { date: effectiveFrom }),
    [effectiveFrom],
  );
  const addComponent = (type: LineType) =>
    setComponents((current) => [
      ...current,
      {
        key: crypto.randomUUID(),
        componentId: null,
        type,
        calculation: ValueType.FlatAmount,
        value: '',
      },
    ]);
  const updateComponent = (key: string, changes: Partial<ComponentDraft>) =>
    setComponents((current) =>
      current.map((item) => (item.key === key ? { ...item, ...changes } : item)),
    );

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    setError('');
    if (!effectiveFrom || !payoutMonth || !revisedCtc || (!revision && !employeeId)) {
      setError('Complete the revision fields.');
      return;
    }
    if (!/^\d{4}-(0[1-9]|1[0-2])$/.test(payoutMonth) || payoutMonth.startsWith('0000-')) {
      setError('Enter a payout month in YYYY-MM format.');
      return;
    }
    if (effectiveMonth && payoutMonth < effectiveMonth) {
      setError('Payout month must be in or after the effective month.');
      return;
    }
    if (
      components.some((item) => item.type !== LineType.Earning && item.type !== LineType.Deduction)
    ) {
      setError('Salary revisions support earnings and flat-amount deductions.');
      return;
    }
    if (
      components.some(
        (item) => item.type === LineType.Deduction && item.calculation !== ValueType.FlatAmount,
      )
    ) {
      setError('Replace percentage deductions with flat-amount deductions.');
      return;
    }
    if (!components.length || components.some((item) => !item.componentId || item.value === '')) {
      setError('Enter at least one salary component and complete each row.');
      return;
    }
    const data = {
      effectiveFrom,
      payoutMonth: revision?.payoutMonth?.startsWith(payoutMonth + '-')
        ? revision.payoutMonth
        : format(endOfMonth(parseISO(payoutMonth + '-01')), 'yyyy-MM-dd'),
      revisedCtc: Number(revisedCtc),
      components: components.map((item) => ({
        componentId: item.componentId!,
        componentType: item.type,
        calculationType: item.calculation,
        value: Number(item.value),
      })),
    };
    setBusy(true);
    try {
      let saved: Revision;
      if (revision) {
        if (!revision.id || !revision.concurrencyToken)
          throw new Error('Revision version is unavailable.');
        saved = await updateRevision(revision.id, data, {
          headers: { 'If-Match': revision.concurrencyToken },
        });
      } else {
        saved = await createRevision({ ...data, employeeId: employeeId! });
      }
      toast.add({ title: revision ? 'Revision updated' : 'Revision created', type: 'success' });
      onSaved(saved);
    } catch (error) {
      const status = getErrorStatus(error);
      if (revision?.id && (status === 409 || status === 412)) {
        void refreshRevisions(client, [revision.id]);
      }
      setError(
        status === 412 && revision
          ? 'This revision has changed. Close this editor and open it again to see the latest version.'
          : getErrorMessage(error, 'Could not save revision.'),
      );
    } finally {
      setBusy(false);
    }
  }

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      effectiveFrom !== initialEffectiveFrom ||
      employeeId !== null ||
      payoutMonth !== initialPayoutMonth ||
      revisedCtc !== initialRevisedCtc ||
      JSON.stringify(components) !== JSON.stringify(initialComponents),
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column" aria-describedby={undefined}>
        <DialogHeader>
          <DialogTitle>{revision ? 'Edit salary revision' : 'New salary revision'}</DialogTitle>
        </DialogHeader>
        <form className="dialog-form" onSubmit={submit}>
          <DialogBody className="space-y-5">
            <DialogGrid>
              <div className="space-y-2">
                <Label htmlFor="revision-effective-from">Effective from</Label>
                <DatePicker
                  id="revision-effective-from"
                  value={effectiveFrom}
                  disabled={busy}
                  onChange={(date) => {
                    setEffectiveFrom(date);
                    setEmployeeId(null);
                  }}
                />
              </div>
              <div className="space-y-2">
                <Label htmlFor="revision-employee">Employee</Label>
                {revision ? (
                  <Input
                    id="revision-employee"
                    value={revision.employeeName || revision.employeeCode || ''}
                    readOnly
                  />
                ) : (
                  <SearchSelect
                    id="revision-employee"
                    key={effectiveFrom}
                    value={employeeId}
                    onValueChange={setEmployeeId}
                    loadOptions={loadEmployeeOptions}
                    disabled={busy || !effectiveFrom}
                    placeholder={effectiveFrom ? 'Select employee' : 'Set effective date first'}
                    searchPlaceholder="Search employees…"
                  />
                )}
              </div>
              <div className="space-y-2">
                <Label htmlFor="revision-payout-month">Arrears payout month</Label>
                <Input
                  id="revision-payout-month"
                  type="month"
                  min={effectiveMonth}
                  value={payoutMonth}
                  onChange={(event) => setPayoutMonth(event.target.value)}
                  required
                  disabled={busy}
                />
              </div>
              <div className="space-y-2">
                <Label htmlFor="revision-ctc">Revised annual CTC</Label>
                <NumberInput
                  id="revision-ctc"
                  value={revisedCtc}
                  onChange={(event) => setRevisedCtc(event.target.value)}
                  min={0}
                  step="any"
                  required
                  disabled={busy}
                />
              </div>
            </DialogGrid>
            <section className="space-y-3" aria-labelledby="revision-components-label">
              <h3 id="revision-components-label" className="text-sm font-medium">
                Salary components
              </h3>
              {components.map((item) => (
                <fieldset key={item.key} className="rounded-lg border p-3">
                  <legend className="px-1 text-sm font-medium">{item.type}</legend>
                  <DialogGrid>
                    <div className="space-y-2">
                      <Label htmlFor={`component-${item.key}`}>Component</Label>
                      <SearchSelect
                        id={`component-${item.key}`}
                        value={item.componentId}
                        onValueChange={(componentId) =>
                          updateComponent(item.key, { componentId, componentName: null })
                        }
                        initialOption={
                          item.componentId && item.componentName
                            ? { value: item.componentId, label: item.componentName }
                            : null
                        }
                        loadOptions={(search, signal) => loadComponents(item.type, search, signal)}
                        placeholder="Select component"
                        searchPlaceholder="Search components…"
                        disabled={busy}
                      />
                    </div>
                    {item.type === LineType.Earning && (
                      <div className="space-y-2">
                        <Label htmlFor={`calculation-${item.key}`}>Calculation</Label>
                        <Select
                          value={item.calculation}
                          disabled={busy}
                          onValueChange={(value: ValueType | null) =>
                            value && updateComponent(item.key, { calculation: value })
                          }
                        >
                          <SelectTrigger id={`calculation-${item.key}`} className="w-full">
                            <SelectValue>
                              {
                                calculationOptions.find(
                                  (option) => option.value === item.calculation,
                                )?.label
                              }
                            </SelectValue>
                          </SelectTrigger>
                          <SelectContent>
                            {calculationOptions.map((option) => (
                              <SelectItem key={option.value} value={option.value}>
                                {option.label}
                              </SelectItem>
                            ))}
                          </SelectContent>
                        </Select>
                      </div>
                    )}
                    <div className="space-y-2">
                      <Label htmlFor={`value-${item.key}`}>
                        {item.calculation === ValueType.Percentage ? 'Percentage (%)' : 'Amount'}
                      </Label>
                      <NumberInput
                        id={`value-${item.key}`}
                        value={item.value}
                        min={0}
                        step="any"
                        required
                        disabled={busy}
                        onChange={(event) =>
                          updateComponent(item.key, { value: event.target.value })
                        }
                      />
                    </div>
                    <div className="flex items-end justify-end">
                      <Button
                        type="button"
                        variant="ghost"
                        size="icon"
                        aria-label={`Remove ${item.type.toLowerCase()}`}
                        disabled={busy}
                        onClick={() =>
                          setComponents((current) => current.filter(({ key }) => key !== item.key))
                        }
                      >
                        <Trash2 />
                      </Button>
                    </div>
                  </DialogGrid>
                </fieldset>
              ))}
              <div className="flex flex-wrap gap-2">
                <Button
                  type="button"
                  variant="outline"
                  disabled={busy}
                  onClick={() => addComponent(LineType.Earning)}
                >
                  <Plus /> Add earning
                </Button>
                <Button
                  type="button"
                  variant="outline"
                  disabled={busy}
                  onClick={() => addComponent(LineType.Deduction)}
                >
                  <Plus /> Add deduction
                </Button>
              </div>
            </section>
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
            <Button type="submit" disabled={busy}>
              {busy ? 'Saving…' : revision ? 'Save changes' : 'Create revision'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
