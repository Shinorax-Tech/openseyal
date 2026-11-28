import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type {
  SeyalFeaturesPayrollStatutoryLabourWelfareFundLwfResponse as RecordItem,
  SeyalFeaturesPayrollStatutoryLabourWelfareFundCreateLwfRequest as Request,
} from '@/api/models';
import {
  getSeyalFeaturesPayrollStatutoryLabourWelfareFundGetLwfsEndpointQueryKey as queryKey,
  useSeyalFeaturesPayrollStatutoryLabourWelfareFundGetLwfsEndpoint as useList,
  seyalFeaturesPayrollStatutoryLabourWelfareFundGetLwfEndpoint as getItem,
  seyalFeaturesPayrollStatutoryLabourWelfareFundCreateLwfEndpoint as createItem,
  seyalFeaturesPayrollStatutoryLabourWelfareFundUpdateLwfEndpoint as updateItem,
  seyalFeaturesPayrollStatutoryLabourWelfareFundDeleteLwfEndpoint as deleteItem,
} from '@/api/endpoints/statutory-configurations/statutory-configurations';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { FilterBar, FilterSearch } from '@/components/common/filters';
import { NumberInput } from '@/components/common/NumberInput';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { TableActionButton } from '@/components/common/TableActionButton';
import { EarnedTable } from '@/components/leaves/earned/EarnedTable';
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

export function LwfSettingsPage() {
  const url = useGridifyUrlParams({ defaultOrderBy: 'state asc' });
  const [search, setSearch] = useDebouncedUrlSearch();
  const { check } = usePermissions();
  const allowed = check('payroll.manage', { global: true }).allowed;
  const client = useQueryClient();
  const [editor, setEditor] = useState<RecordItem | 'create' | null>(null);
  const [viewing, setViewing] = useState<RecordItem | null>(null);
  const [target, setTarget] = useState<RecordItem | null>(null);
  const [loading, setLoading] = useState(false);
  const builder = createResourceQueryBuilder('LabourWelfareFundConfigurations');
  if (url.search)
    builder.addResourceCondition('state', ConditionalOperator.Contains, url.search, false);
  const query = useList({
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy,
    filter: builder.build().filter,
  });
  const refresh = () => client.invalidateQueries({ queryKey: queryKey() });
  const edit = async (item: RecordItem) => {
    if (!item.id) return;
    setLoading(true);
    try {
      const detail = await getItem(item.id);
      if (!detail.concurrencyToken) throw new Error('Record version is unavailable.');
      setEditor(detail);
    } catch (error) {
      toast.add({
        title: 'Could not load fund',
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
      toast.add({ title: 'Fund deleted', type: 'success' });
      return true;
    } catch (error) {
      toast.add({
        title: 'Could not delete fund',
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
        title="Labour Welfare Fund"
        actions={
          allowed && (
            <PageHeaderButton
              permission="payroll.manage"
              target={{ global: true }}
              disabled={loading}
              onClick={() => setEditor('create')}
            >
              <Plus />
              Add fund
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
        empty="No funds found."
        onOpen={(row) => setViewing(row)}
        columns={[
          { label: 'State', field: 'state', render: (row) => row.state },
          { label: 'State code', field: 'stateCode', render: (row) => row.stateCode },
          {
            label: 'Cycle',
            field: 'deductionCycle',
            render: (row) =>
              getEnumLabel(
                'LabourWelfareFundConfigurations',
                'deductionCycle',
                row.deductionCycle ?? '',
              ),
          },
          {
            label: 'Status',
            field: 'status',
            render: (row) =>
              getEnumLabel('LabourWelfareFundConfigurations', 'status', row.status ?? ''),
          },
          ...(allowed
            ? [
                {
                  label: 'Actions',
                  render: (row: RecordItem) => (
                    <div className="flex justify-end gap-1">
                      <TableActionButton
                        label="Edit fund"
                        disabled={loading}
                        onClick={() => void edit(row)}
                      >
                        <Pencil />
                      </TableActionButton>
                      <TableActionButton
                        label="Delete fund"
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
        title="Delete fund?"
        description={`Delete the fund for ${target?.state ?? 'this state'}?`}
        confirmLabel="Delete"
        onConfirm={remove}
      />
      {editor && (
        <LwfDialog
          record={editor === 'create' ? undefined : editor}
          onClose={() => setEditor(null)}
          refresh={refresh}
        />
      )}
      {viewing && (
        <LwfDialog record={viewing} readOnly onClose={() => setViewing(null)} refresh={refresh} />
      )}
    </div>
  );
}
function LwfDialog({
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
    deductionCycle: record?.deductionCycle,
    status: record?.status,
  });
  const [draft, setDraft] = useState<Request>(initialDraft);
  const [initialEmployee] = useState(
    record?.employeeContributionAmount == null ? '' : String(record.employeeContributionAmount),
  );
  const [employee, setEmployee] = useState(initialEmployee);
  const [initialEmployer] = useState(
    record?.employerContributionAmount == null ? '' : String(record.employerContributionAmount),
  );
  const [employer, setEmployer] = useState(initialEmployer);
  const [busy, setBusy] = useState(false);
  const validNumber = (value: string) =>
    !!value.trim() && Number.isFinite(Number(value)) && Number(value) >= 0;
  const invalid =
    !draft.state.trim() ||
    !draft.stateCode.trim() ||
    !draft.deductionCycle ||
    !draft.status ||
    !validNumber(employee) ||
    !validNumber(employer) ||
    (!!record && !record.concurrencyToken);
  const save = async () => {
    if (invalid) return;
    setBusy(true);
    try {
      const data = {
        ...draft,
        state: draft.state.trim(),
        stateCode: draft.stateCode.trim(),
        employeeContributionAmount: Number(employee),
        employerContributionAmount: Number(employer),
      };
      if (record?.id && record.concurrencyToken)
        await updateItem(record.id, data, { headers: { 'If-Match': record.concurrencyToken } });
      else if (!record) await createItem(data);
      else throw new Error('Record version is unavailable.');
      await refresh();
      onClose();
      toast.add({ title: 'Fund saved', type: 'success' });
    } catch (error) {
      toast.add({
        title: 'Could not save fund',
        description: getErrorMessage(error),
        type: 'error',
      });
    } finally {
      setBusy(false);
    }
  };
  const select = (field: 'deductionCycle' | 'status', name: string) => {
    const options = getFieldOptions('LabourWelfareFundConfigurations', field);
    return (
      <div className="space-y-2">
        <Label>{name}</Label>
        <Select
          value={draft[field] ?? ''}
          disabled={busy || readOnly}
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
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      !readOnly &&
      (JSON.stringify(draft) !== JSON.stringify(initialDraft) ||
        employee !== initialEmployee ||
        employer !== initialEmployer),
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column" aria-describedby={undefined}>
        <DialogHeader>
          <DialogTitle>
            {readOnly ? 'Labour welfare fund' : record ? 'Edit fund' : 'Add fund'}
          </DialogTitle>
        </DialogHeader>
        <DialogBody>
          <DialogGrid columns={2}>
            <div className="space-y-2">
              <Label htmlFor="lwf-state">State</Label>
              <Input
                id="lwf-state"
                value={draft.state}
                maxLength={100}
                disabled={busy || readOnly}
                onChange={(event) => setDraft({ ...draft, state: event.target.value })}
              />
            </div>
            <div className="space-y-2">
              <Label htmlFor="lwf-state-code">State code</Label>
              <Input
                id="lwf-state-code"
                value={draft.stateCode}
                maxLength={10}
                disabled={busy || readOnly}
                onChange={(event) => setDraft({ ...draft, stateCode: event.target.value })}
              />
            </div>
            <div className="space-y-2">
              <Label htmlFor="lwf-employee">Employee contribution</Label>
              <NumberInput
                id="lwf-employee"
                min={0}
                step="any"
                value={employee}
                disabled={busy || readOnly}
                onChange={(event) => setEmployee(event.target.value)}
              />
            </div>
            <div className="space-y-2">
              <Label htmlFor="lwf-employer">Employer contribution</Label>
              <NumberInput
                id="lwf-employer"
                min={0}
                step="any"
                value={employer}
                disabled={busy || readOnly}
                onChange={(event) => setEmployer(event.target.value)}
              />
            </div>
            {select('deductionCycle', 'Deduction cycle')}
            {select('status', 'Status')}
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
