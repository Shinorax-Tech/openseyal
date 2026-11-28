import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type {
  SeyalFeaturesPayrollStatutoryEpfEpfResponse as Epf,
  SeyalFeaturesPayrollStatutoryEpfUpsertEpfRequest as Request,
} from '@/api/models';
import {
  getSeyalFeaturesPayrollStatutoryEpfGetEpfEndpointQueryKey as queryKey,
  useSeyalFeaturesPayrollStatutoryEpfGetEpfEndpoint as useEpf,
  seyalFeaturesPayrollStatutoryEpfUpsertEpfEndpoint as saveEpf,
} from '@/api/endpoints/statutory-configurations/statutory-configurations';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { NumberInput } from '@/components/common/NumberInput';
import { Checkbox } from '@/components/ui/checkbox';
import { Button } from '@/components/ui/button';
import {
  Dialog,
  DialogBody,
  DialogGrid,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Pencil, Plus } from '@/components/ui/icons';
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
import { usePermissions } from '@/hooks/usePermissions';
import { getErrorMessage, getErrorStatus } from '@/lib/errorUtils';
import { getEnumLabel, getFieldLabel, getFieldOptions } from '@/schema';

type Rate =
  | 'epfEmployeeContributionRate'
  | 'epfEmployerContributionRate'
  | 'epsEmployerContributionRate'
  | 'epsSeniorCategoryAge'
  | 'epfEmployerContributionForSeniorCategoryRate'
  | 'epsEmployerContributionForSeniorCategoryRate'
  | 'epfAdminChargesEmployerContributionRate'
  | 'edliEmployerContributionRate';
type Flag =
  | 'considerEarnedSalaryForEpf'
  | 'isEmployeeRestrictedBasicEnabled'
  | 'isEmployerRestrictedBasicEnabled'
  | 'canProRateRestrictedBasic'
  | 'canOverrideRestrictedBasic'
  | 'isEmployerContributionIncludedCtc'
  | 'isEmployerContributionIncludedSalaryStructure'
  | 'isAdminChargesIncludedCtc'
  | 'isAdminChargesIncludedSalaryStructure'
  | 'isEdliIncludedCtc'
  | 'isEdliIncludedSalaryStructure'
  | 'canEnableEdliPfAdminChargesInCtc'
  | 'canEnableEdliPfAdminChargesInSalaryStructure'
  | 'isSubsidyApplicableForBothContributions'
  | 'isEligibleForAbryScheme'
  | 'isActive';
const rates: Rate[] = [
  'epfEmployeeContributionRate',
  'epfEmployerContributionRate',
  'epsEmployerContributionRate',
  'epsSeniorCategoryAge',
  'epfEmployerContributionForSeniorCategoryRate',
  'epsEmployerContributionForSeniorCategoryRate',
  'epfAdminChargesEmployerContributionRate',
  'edliEmployerContributionRate',
];
const flags: Flag[] = [
  'considerEarnedSalaryForEpf',
  'isEmployeeRestrictedBasicEnabled',
  'isEmployerRestrictedBasicEnabled',
  'canProRateRestrictedBasic',
  'canOverrideRestrictedBasic',
  'isEmployerContributionIncludedCtc',
  'isEmployerContributionIncludedSalaryStructure',
  'isAdminChargesIncludedCtc',
  'isAdminChargesIncludedSalaryStructure',
  'isEdliIncludedCtc',
  'isEdliIncludedSalaryStructure',
  'canEnableEdliPfAdminChargesInCtc',
  'canEnableEdliPfAdminChargesInSalaryStructure',
  'isSubsidyApplicableForBothContributions',
  'isEligibleForAbryScheme',
  'isActive',
];
const label = (field: Rate | Flag) => getFieldLabel('EpfConfigurations', field);

export function EpfSettingsPage() {
  const query = useEpf({ query: { retry: false } });
  const { check } = usePermissions();
  const allowed = check('payroll.manage', { global: true }).allowed;
  const [editing, setEditing] = useState(false);
  const missing = query.isError && getErrorStatus(query.error) === 404;
  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="EPF"
        actions={
          allowed && !query.isPending && (!query.isError || missing) ? (
            <PageHeaderButton
              permission="payroll.manage"
              target={{ global: true }}
              onClick={() => setEditing(true)}
            >
              {missing ? <Plus /> : <Pencil />}
              {missing ? 'Set up EPF' : 'Edit EPF'}
            </PageHeaderButton>
          ) : undefined
        }
      />
      {query.isPending ? (
        <p className="text-sm text-muted-foreground">Loading EPF settings…</p>
      ) : missing ? (
        <p className="text-sm text-muted-foreground">EPF settings have not been set up.</p>
      ) : query.isError ? (
        <p role="alert" className="text-sm text-destructive">
          Could not load EPF settings.
        </p>
      ) : (
        query.data && (
          <div className="space-y-6 rounded-xl border bg-card p-5">
            <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
              <div>
                <dt className="text-sm text-muted-foreground">Registration number</dt>
                <dd>{query.data.registrationNumber || '-'}</dd>
              </div>
              <div>
                <dt className="text-sm text-muted-foreground">Deduction cycle</dt>
                <dd>
                  {getEnumLabel(
                    'EpfConfigurations',
                    'deductionCycle',
                    query.data.deductionCycle ?? '',
                  )}
                </dd>
              </div>
              {rates.map((field) => (
                <div key={field}>
                  <dt className="text-sm text-muted-foreground">{label(field)}</dt>
                  <dd>
                    {query.data[field] ?? '-'}
                    {field !== 'epsSeniorCategoryAge' && query.data[field] != null ? '%' : ''}
                  </dd>
                </div>
              ))}
            </dl>
            <dl className="grid gap-4 border-t pt-5 sm:grid-cols-2 lg:grid-cols-3">
              {flags.map((field) => (
                <div key={field}>
                  <dt className="text-sm text-muted-foreground">{label(field)}</dt>
                  <dd>{query.data?.[field] ? 'Yes' : 'No'}</dd>
                </div>
              ))}
            </dl>
          </div>
        )
      )}
      {editing && <EpfDialog record={query.data} onClose={() => setEditing(false)} />}
    </div>
  );
}
function EpfDialog({ record, onClose }: { record?: Epf; onClose: () => void }) {
  const client = useQueryClient();
  const [busy, setBusy] = useState(false);
  const [initialDraft] = useState<Request>(() => ({
    registrationNumber: record?.registrationNumber ?? '',
    deductionCycle: record?.deductionCycle,
    ...Object.fromEntries(flags.map((field) => [field, record?.[field] ?? false])),
  }));
  const [draft, setDraft] = useState<Request>(initialDraft);
  const [initialValues] = useState<Record<Rate, string>>(
    () =>
      Object.fromEntries(
        rates.map((field) => [field, record?.[field] == null ? '' : String(record[field])]),
      ) as Record<Rate, string>,
  );
  const [values, setValues] = useState<Record<Rate, string>>(initialValues);
  const invalid =
    !draft.deductionCycle ||
    rates.some(
      (field) =>
        !values[field].trim() ||
        !Number.isFinite(Number(values[field])) ||
        Number(values[field]) < 0 ||
        (field === 'epsSeniorCategoryAge'
          ? !Number.isInteger(Number(values[field])) || Number(values[field]) <= 0
          : Number(values[field]) > 100),
    );
  const save = async () => {
    if (invalid || (record && !record.concurrencyToken)) return;
    setBusy(true);
    try {
      const numbers = Object.fromEntries(rates.map((field) => [field, Number(values[field])]));
      await saveEpf(
        { ...draft, ...numbers },
        record?.concurrencyToken ? { headers: { 'If-Match': record.concurrencyToken } } : undefined,
      );
      await client.invalidateQueries({ queryKey: queryKey() });
      onClose();
      toast.add({ title: 'EPF settings saved', type: 'success' });
    } catch (error) {
      toast.add({
        title: 'Could not save EPF settings',
        description: getErrorMessage(error, 'Please try again.'),
        type: 'error',
      });
    } finally {
      setBusy(false);
    }
  };
  const options = getFieldOptions('EpfConfigurations', 'deductionCycle');
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      JSON.stringify(draft) !== JSON.stringify(initialDraft) ||
      JSON.stringify(values) !== JSON.stringify(initialValues),
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="three-column" aria-describedby={undefined}>
        <DialogHeader>
          <DialogTitle>{record ? 'Edit EPF' : 'Set up EPF'}</DialogTitle>
        </DialogHeader>
        <DialogBody>
          <DialogGrid columns={3}>
            <div className="space-y-2">
              <Label htmlFor="epf-registration">Registration number</Label>
              <Input
                id="epf-registration"
                value={draft.registrationNumber ?? ''}
                maxLength={50}
                disabled={busy}
                onChange={(event) => setDraft({ ...draft, registrationNumber: event.target.value })}
              />
            </div>
            <div className="space-y-2">
              <Label>Deduction cycle</Label>
              <Select
                value={draft.deductionCycle ?? ''}
                onValueChange={(value) =>
                  setDraft({
                    ...draft,
                    deductionCycle: options.find((option) => option.value === value)
                      ?.value as Request['deductionCycle'],
                  })
                }
                disabled={busy}
              >
                <SelectTrigger className="w-full" aria-label="Deduction cycle">
                  <SelectValue placeholder="Select cycle">
                    {options.find((option) => option.value === draft.deductionCycle)?.label}
                  </SelectValue>
                </SelectTrigger>
                <SelectContent>
                  {options.map((option) => (
                    <SelectItem key={option.value} value={option.value}>
                      {option.label}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>
            {rates.map((field) => (
              <div key={field} className="space-y-2">
                <Label htmlFor={field}>
                  {label(field)}
                  {field !== 'epsSeniorCategoryAge' ? ' (%)' : ''}
                </Label>
                <NumberInput
                  id={field}
                  value={values[field]}
                  min={field === 'epsSeniorCategoryAge' ? 1 : 0}
                  max={field === 'epsSeniorCategoryAge' ? undefined : 100}
                  step={field === 'epsSeniorCategoryAge' ? 1 : 'any'}
                  disabled={busy}
                  onChange={(event) => setValues({ ...values, [field]: event.target.value })}
                />
              </div>
            ))}
            <DialogGrid columns={2} className="dialog-span-full">
              {flags.map((field) => (
                <label key={field} className="flex items-center gap-2 text-sm">
                  <Checkbox
                    checked={!!draft[field]}
                    disabled={busy}
                    onCheckedChange={(checked) => setDraft({ ...draft, [field]: checked })}
                  />
                  {label(field)}
                </label>
              ))}
            </DialogGrid>
          </DialogGrid>
        </DialogBody>
        <DialogFooter>
          <Button variant="outline" disabled={busy} onClick={requestClose}>
            Cancel
          </Button>
          <Button
            disabled={busy || invalid || (!!record && !record.concurrencyToken)}
            onClick={() => void save()}
          >
            {busy ? 'Saving…' : 'Save'}
          </Button>
        </DialogFooter>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
