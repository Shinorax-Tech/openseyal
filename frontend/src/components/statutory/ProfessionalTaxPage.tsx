import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type {
  SeyalFeaturesPayrollStatutoryProfessionalTaxProfessionalTaxResponse as RecordItem,
  SeyalFeaturesPayrollStatutoryProfessionalTaxCreateProfessionalTaxRequest as Request,
} from '@/api/models';
import {
  getSeyalFeaturesPayrollStatutoryProfessionalTaxGetProfessionalTaxesEndpointQueryKey as queryKey,
  useSeyalFeaturesPayrollStatutoryProfessionalTaxGetProfessionalTaxesEndpoint as useList,
  seyalFeaturesPayrollStatutoryProfessionalTaxGetProfessionalTaxEndpoint as getItem,
  seyalFeaturesPayrollStatutoryProfessionalTaxCreateProfessionalTaxEndpoint as createItem,
  seyalFeaturesPayrollStatutoryProfessionalTaxUpdateProfessionalTaxEndpoint as updateItem,
  seyalFeaturesPayrollStatutoryProfessionalTaxDeleteProfessionalTaxEndpoint as deleteItem,
} from '@/api/endpoints/statutory-configurations/statutory-configurations';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { FilterBar, FilterSearch } from '@/components/common/filters';
import { NumberInput } from '@/components/common/NumberInput';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { TableActionButton } from '@/components/common/TableActionButton';
import { EarnedTable } from '@/components/leaves/earned/EarnedTable';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import {
  Dialog,
  DialogBody,
  DialogGrid,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Pencil, Plus, Trash2 } from '@/components/ui/icons';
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
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { usePermissions } from '@/hooks/usePermissions';
import { getErrorMessage } from '@/lib/errorUtils';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';
import { getEnumLabel, getFieldOptions } from '@/schema';

type Slab = { start: string; end: string; pay: string; exempt: boolean; months: string[] };
const months = Array.from({ length: 12 }, (_, i) =>
  new Intl.DateTimeFormat('en', { month: 'long', timeZone: 'UTC' }).format(
    new Date(Date.UTC(2024, i, 1)),
  ),
);
export function ProfessionalTaxPage() {
  const url = useGridifyUrlParams({ defaultOrderBy: 'state asc' });
  const [search, setSearch] = useDebouncedUrlSearch();
  const { check } = usePermissions();
  const allowed = check('payroll.manage', { global: true }).allowed;
  const client = useQueryClient();
  const [editor, setEditor] = useState<RecordItem | 'create' | null>(null);
  const [target, setTarget] = useState<RecordItem | null>(null);
  const [viewing, setViewing] = useState<RecordItem | null>(null);
  const [loading, setLoading] = useState(false);
  const builder = createResourceQueryBuilder('ProfessionalTaxConfigurations');
  if (url.search)
    builder.addResourceCondition('state', ConditionalOperator.Contains, url.search, false);
  const query = useList({
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy,
    filter: builder.build().filter,
  });
  const refresh = () => client.invalidateQueries({ queryKey: queryKey() });
  const open = async (item: RecordItem, edit: boolean) => {
    if (!item.id || loading) return;
    setLoading(true);
    try {
      const detail = await getItem(item.id);
      if (edit && !detail.concurrencyToken) throw new Error('Record version is unavailable.');
      if (edit) setEditor(detail);
      else setViewing(detail);
    } catch (error) {
      toast.add({
        title: 'Could not load professional tax',
        description: getErrorMessage(error),
        type: 'error',
      });
    } finally {
      setLoading(false);
    }
  };
  const remove = async () => {
    if (!target?.id || !target.concurrencyToken) return false;
    try {
      await deleteItem(target.id, { headers: { 'If-Match': target.concurrencyToken } });
      await refresh();
      toast.add({ title: 'Professional tax deleted', type: 'success' });
      return true;
    } catch (error) {
      toast.add({
        title: 'Could not delete professional tax',
        description: getErrorMessage(error),
        type: 'error',
      });
      await refresh();
      return false;
    }
  };
  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Professional Tax"
        actions={
          allowed && (
            <PageHeaderButton
              permission="payroll.manage"
              target={{ global: true }}
              disabled={loading}
              onClick={() => setEditor('create')}
            >
              <Plus />
              Add configuration
            </PageHeaderButton>
          )
        }
      />
      <FilterBar>
        <FilterSearch value={search} onValueChange={setSearch} placeholder="Search states…" />
      </FilterBar>
      <EarnedTable
        query={query}
        url={url}
        empty="No professional tax configurations found."
        onOpen={(row) => void open(row, false)}
        columns={[
          { label: 'State', field: 'state', render: (row) => row.state },
          { label: 'State code', field: 'stateCode', render: (row) => row.stateCode },
          { label: 'Location', field: 'locationName', render: (row) => row.locationName || '-' },
          {
            label: 'Tax frequency',
            field: 'taxConfigurationFrequency',
            render: (row) =>
              getEnumLabel(
                'ProfessionalTaxConfigurations',
                'taxConfigurationFrequency',
                row.taxConfigurationFrequency ?? '',
              ),
          },
          ...(allowed
            ? [
                {
                  label: 'Actions',
                  render: (row: RecordItem) => (
                    <div className="flex justify-end gap-1">
                      <TableActionButton
                        label="Edit configuration"
                        disabled={loading}
                        onClick={() => void open(row, true)}
                      >
                        <Pencil />
                      </TableActionButton>
                      <TableActionButton
                        label="Delete configuration"
                        tone="destructive"
                        disabled={loading || !row.concurrencyToken}
                        onClick={() => setTarget(row)}
                      >
                        <Trash2 />
                      </TableActionButton>
                    </div>
                  ),
                },
              ]
            : []),
        ]}
      />
      <ConfirmDialog
        open={!!target}
        onOpenChange={(open) => !open && setTarget(null)}
        title="Delete professional tax?"
        description={`Delete the configuration for ${target?.state ?? 'this state'}?`}
        confirmLabel="Delete"
        onConfirm={remove}
      />
      {editor && (
        <PtDialog
          record={editor === 'create' ? undefined : editor}
          onClose={() => setEditor(null)}
          refresh={refresh}
        />
      )}
      {viewing && (
        <PtDialog record={viewing} readOnly onClose={() => setViewing(null)} refresh={refresh} />
      )}
    </div>
  );
}
function PtDialog({
  record,
  readOnly = false,
  onClose,
  refresh,
}: {
  record?: RecordItem;
  readOnly?: boolean;
  onClose: () => void;
  refresh: () => Promise<unknown>;
}) {
  const [initialDraft] = useState<Request>({
    state: record?.state ?? '',
    stateCode: record?.stateCode ?? '',
    locationName: record?.locationName ?? '',
    ptNumber: record?.ptNumber ?? '',
    isProfessionalTaxSupported: record?.isProfessionalTaxSupported ?? false,
    taxConfigurationFrequency: record?.taxConfigurationFrequency,
    grossSalaryConfigurationFrequency: record?.grossSalaryConfigurationFrequency,
  });
  const [draft, setDraft] = useState<Request>(initialDraft);
  const [initialSlabs] = useState<Slab[]>(() =>
    (record?.slabs ?? [])
      .filter((slab) => !slab.deletedAt)
      .map((slab) => ({
        start: String(slab.startAmount ?? ''),
        end: String(slab.endAmount ?? ''),
        pay: String(slab.payAmount ?? ''),
        exempt: !!slab.isFemaleExempted,
        months: slab.deductionMonths ?? [],
      })),
  );
  const [slabs, setSlabs] = useState<Slab[]>(initialSlabs);
  const [busy, setBusy] = useState(false);
  const numeric = (value: string) =>
    !!value.trim() && Number.isFinite(Number(value)) && Number(value) >= 0;
  const invalid =
    !draft.state.trim() ||
    !draft.stateCode.trim() ||
    !draft.taxConfigurationFrequency ||
    !draft.grossSalaryConfigurationFrequency ||
    slabs.some(
      (slab) =>
        !numeric(slab.start) ||
        !numeric(slab.end) ||
        !numeric(slab.pay) ||
        Number(slab.end) < Number(slab.start),
    ) ||
    (!!record && !record.concurrencyToken);
  const save = async () => {
    if (invalid) return;
    setBusy(true);
    try {
      const data = {
        ...draft,
        state: draft.state.trim(),
        stateCode: draft.stateCode.trim(),
        slabs: slabs.map((slab) => ({
          startAmount: Number(slab.start),
          endAmount: Number(slab.end),
          payAmount: Number(slab.pay),
          isFemaleExempted: slab.exempt,
          deductionMonths: slab.months,
        })),
      };
      if (record?.id && record.concurrencyToken)
        await updateItem(record.id, data, { headers: { 'If-Match': record.concurrencyToken } });
      else if (!record) await createItem(data);
      else throw new Error('Record version is unavailable.');
      await refresh();
      onClose();
      toast.add({ title: 'Professional tax saved', type: 'success' });
    } catch (error) {
      toast.add({
        title: 'Could not save professional tax',
        description: getErrorMessage(error),
        type: 'error',
      });
    } finally {
      setBusy(false);
    }
  };
  const disabled = busy || readOnly;
  const select = (
    field: 'taxConfigurationFrequency' | 'grossSalaryConfigurationFrequency',
    name: string,
  ) => {
    const options = getFieldOptions('ProfessionalTaxConfigurations', field);
    return (
      <div className="space-y-2">
        <Label>{name}</Label>
        <Select
          value={draft[field] ?? ''}
          disabled={disabled}
          onValueChange={(value) => setDraft({ ...draft, [field]: value })}
        >
          <SelectTrigger className="w-full" aria-label={name}>
            <SelectValue placeholder={`Select ${name.toLowerCase()}`}>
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
  };
  const updateSlab = (index: number, changes: Partial<Slab>) =>
    setSlabs((previous) =>
      previous.map((slab, i) => (i === index ? { ...slab, ...changes } : slab)),
    );
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      !readOnly &&
      (JSON.stringify(draft) !== JSON.stringify(initialDraft) ||
        JSON.stringify(slabs) !== JSON.stringify(initialSlabs)),
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="three-column" aria-describedby={undefined}>
        <DialogHeader>
          <DialogTitle>
            {readOnly
              ? 'Professional tax'
              : record
                ? 'Edit professional tax'
                : 'Add professional tax'}
          </DialogTitle>
        </DialogHeader>
        <DialogBody>
          <DialogGrid columns={2}>
            {(
              [
                { field: 'state', label: 'State', max: 100 },
                { field: 'stateCode', label: 'State code', max: 10 },
                { field: 'locationName', label: 'Location', max: 256 },
                { field: 'ptNumber', label: 'PT number', max: 256 },
              ] as const
            ).map(({ field, label, max }) => (
              <div className="space-y-2" key={field}>
                <Label htmlFor={`pt-${field}`}>{label}</Label>
                <Input
                  id={`pt-${field}`}
                  value={draft[field] ?? ''}
                  maxLength={max}
                  disabled={disabled}
                  onChange={(event) => setDraft({ ...draft, [field]: event.target.value })}
                />
              </div>
            ))}
            {select('taxConfigurationFrequency', 'Tax frequency')}
            {select('grossSalaryConfigurationFrequency', 'Gross salary frequency')}
            <label className="dialog-span-full flex items-center gap-2 text-sm">
              <Checkbox
                checked={!!draft.isProfessionalTaxSupported}
                disabled={disabled}
                onCheckedChange={(checked) =>
                  setDraft({ ...draft, isProfessionalTaxSupported: checked })
                }
              />
              Professional tax supported
            </label>
            <div className="dialog-span-full space-y-4 border-t pt-4">
              <div className="flex items-center justify-between">
                <h3 className="font-medium">Tax slabs</h3>
                {!readOnly && (
                  <Button
                    variant="outline"
                    size="sm"
                    disabled={busy}
                    onClick={() =>
                      setSlabs([
                        ...slabs,
                        { start: '', end: '', pay: '', exempt: false, months: [] },
                      ])
                    }
                  >
                    Add slab
                  </Button>
                )}
              </div>
              {slabs.map((slab, index) => (
                <div key={index} className="space-y-3 border-b pb-4">
                  <div className="flex items-center justify-between">
                    <span className="text-sm font-medium">Slab {index + 1}</span>
                    {!readOnly && (
                      <TableActionButton
                        label={`Remove slab ${index + 1}`}
                        tone="destructive"
                        disabled={busy}
                        onClick={() => setSlabs(slabs.filter((_, i) => i !== index))}
                      >
                        <Trash2 />
                      </TableActionButton>
                    )}
                  </div>
                  <DialogGrid columns={3}>
                    {(
                      [
                        { key: 'start', label: 'From amount' },
                        { key: 'end', label: 'To amount' },
                        { key: 'pay', label: 'Tax amount' },
                      ] as const
                    ).map(({ key, label }) => (
                      <div key={key} className="space-y-2">
                        <Label htmlFor={`pt-${index}-${key}`}>{label}</Label>
                        <NumberInput
                          id={`pt-${index}-${key}`}
                          min={0}
                          step="any"
                          value={slab[key]}
                          disabled={disabled}
                          onChange={(event) => updateSlab(index, { [key]: event.target.value })}
                        />
                      </div>
                    ))}
                  </DialogGrid>
                  <label className="flex items-center gap-2 text-sm">
                    <Checkbox
                      checked={slab.exempt}
                      disabled={disabled}
                      onCheckedChange={(checked) => updateSlab(index, { exempt: checked })}
                    />
                    Female employees exempt
                  </label>
                  <fieldset>
                    <legend className="mb-2 text-sm">
                      Deduction months (none means every month)
                    </legend>
                    <DialogGrid columns={3} className="gap-2">
                      {months.map((month) => (
                        <label key={month} className="flex items-center gap-2 text-sm">
                          <Checkbox
                            checked={slab.months.includes(month)}
                            disabled={disabled}
                            onCheckedChange={(checked) =>
                              updateSlab(index, {
                                months: checked
                                  ? [...slab.months, month]
                                  : slab.months.filter((item) => item !== month),
                              })
                            }
                          />
                          {month}
                        </label>
                      ))}
                    </DialogGrid>
                  </fieldset>
                </div>
              ))}
            </div>
          </DialogGrid>
        </DialogBody>
        <DialogFooter>
          <Button variant="outline" disabled={busy} onClick={requestClose}>
            {readOnly ? 'Close' : 'Cancel'}
          </Button>
          {!readOnly && (
            <Button disabled={busy || invalid} onClick={() => void save()}>
              {busy ? 'Saving…' : 'Save'}
            </Button>
          )}
        </DialogFooter>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
