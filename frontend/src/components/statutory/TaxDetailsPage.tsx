import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type {
  SeyalFeaturesPayrollStatutoryTaxDetailsTaxDetailsResponse as TaxDetails,
  SeyalFeaturesPayrollStatutoryTaxDetailsUpsertTaxDetailsRequest as Request,
} from '@/api/models';
import {
  getSeyalFeaturesPayrollStatutoryTaxDetailsGetTaxDetailsEndpointQueryKey as queryKey,
  useSeyalFeaturesPayrollStatutoryTaxDetailsGetTaxDetailsEndpoint as useDetails,
  seyalFeaturesPayrollStatutoryTaxDetailsUpsertTaxDetailsEndpoint as saveDetails,
} from '@/api/endpoints/statutory-configurations/statutory-configurations';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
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

type TextField =
  | 'panNumber'
  | 'tanNumber'
  | 'tdsCircle'
  | 'authorizedPersonName'
  | 'authorizedPersonFatherName'
  | 'authorizedPersonDesignation';
type EnumField = 'taxPaymentFrequency' | 'deductorType';
const texts: TextField[] = [
  'panNumber',
  'tanNumber',
  'tdsCircle',
  'authorizedPersonName',
  'authorizedPersonFatherName',
  'authorizedPersonDesignation',
];
const enums: EnumField[] = ['taxPaymentFrequency', 'deductorType'];
export function TaxDetailsPage() {
  const query = useDetails({ query: { retry: false } });
  const { check } = usePermissions();
  const allowed = check('payroll.manage', { global: true }).allowed;
  const [editing, setEditing] = useState(false);
  const missing = query.isError && getErrorStatus(query.error) === 404;
  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Tax Details"
        actions={
          allowed && !query.isPending && (!query.isError || missing) ? (
            <PageHeaderButton
              permission="payroll.manage"
              target={{ global: true }}
              onClick={() => setEditing(true)}
            >
              {missing ? <Plus /> : <Pencil />}
              {missing ? 'Set up tax details' : 'Edit tax details'}
            </PageHeaderButton>
          ) : undefined
        }
      />
      {query.isPending ? (
        <p className="text-sm text-muted-foreground">Loading tax details…</p>
      ) : missing ? (
        <p className="text-sm text-muted-foreground">Tax details have not been set up.</p>
      ) : query.isError ? (
        <p role="alert" className="text-sm text-destructive">
          Could not load tax details.
        </p>
      ) : (
        query.data && (
          <dl className="grid gap-4 rounded-xl border bg-card p-5 sm:grid-cols-2 lg:grid-cols-3">
            {texts.map((field) => (
              <div key={field}>
                <dt className="text-sm text-muted-foreground">
                  {getFieldLabel('OrganisationTaxDetails', field)}
                </dt>
                <dd>{query.data?.[field] || '-'}</dd>
              </div>
            ))}
            {enums.map((field) => (
              <div key={field}>
                <dt className="text-sm text-muted-foreground">
                  {getFieldLabel('OrganisationTaxDetails', field)}
                </dt>
                <dd>{getEnumLabel('OrganisationTaxDetails', field, query.data?.[field] ?? '')}</dd>
              </div>
            ))}
          </dl>
        )
      )}
      {editing && <TaxDialog record={query.data} onClose={() => setEditing(false)} />}
    </div>
  );
}
function TaxDialog({ record, onClose }: { record?: TaxDetails; onClose: () => void }) {
  const client = useQueryClient();
  const [busy, setBusy] = useState(false);
  const [initialDraft] = useState<Request>(() => ({
    ...Object.fromEntries(texts.map((field) => [field, record?.[field] ?? ''])),
    taxPaymentFrequency: record?.taxPaymentFrequency,
    deductorType: record?.deductorType,
  }));
  const [draft, setDraft] = useState<Request>(initialDraft);
  const invalid =
    !draft.taxPaymentFrequency || !draft.deductorType || (!!record && !record.concurrencyToken);
  const save = async () => {
    if (invalid) return;
    setBusy(true);
    try {
      await saveDetails(
        draft,
        record?.concurrencyToken ? { headers: { 'If-Match': record.concurrencyToken } } : undefined,
      );
      await client.invalidateQueries({ queryKey: queryKey() });
      onClose();
      toast.add({ title: 'Tax details saved', type: 'success' });
    } catch (error) {
      toast.add({
        title: 'Could not save tax details',
        description: getErrorMessage(error),
        type: 'error',
      });
    } finally {
      setBusy(false);
    }
  };
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: JSON.stringify(draft) !== JSON.stringify(initialDraft),
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column" aria-describedby={undefined}>
        <DialogHeader>
          <DialogTitle>{record ? 'Edit tax details' : 'Set up tax details'}</DialogTitle>
        </DialogHeader>
        <DialogBody>
          <DialogGrid columns={2}>
            {texts.map((field) => (
              <div key={field} className="space-y-2">
                <Label htmlFor={field}>{getFieldLabel('OrganisationTaxDetails', field)}</Label>
                <Input
                  id={field}
                  value={draft[field] ?? ''}
                  maxLength={field === 'panNumber' || field === 'tanNumber' ? 10 : 256}
                  disabled={busy}
                  onChange={(event) => setDraft({ ...draft, [field]: event.target.value })}
                />
              </div>
            ))}
            {enums.map((field) => {
              const options = getFieldOptions('OrganisationTaxDetails', field);
              const label = getFieldLabel('OrganisationTaxDetails', field);
              return (
                <div key={field} className="space-y-2">
                  <Label>{label}</Label>
                  <Select
                    value={draft[field] ?? ''}
                    disabled={busy}
                    onValueChange={(value) => setDraft({ ...draft, [field]: value })}
                  >
                    <SelectTrigger className="w-full" aria-label={label}>
                      <SelectValue placeholder={`Select ${label.toLowerCase()}`}>
                        {options.find((option) => option.value === draft[field])?.label}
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
              );
            })}
          </DialogGrid>
        </DialogBody>
        <DialogFooter>
          <Button variant="outline" disabled={busy} onClick={requestClose}>
            Cancel
          </Button>
          <Button disabled={busy || invalid} onClick={() => void save()}>
            {busy ? 'Saving…' : 'Save'}
          </Button>
        </DialogFooter>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
