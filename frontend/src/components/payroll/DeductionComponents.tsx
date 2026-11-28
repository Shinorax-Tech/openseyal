import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useEffect, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type {
  SeyalFeaturesPayrollComponentsDeductionsCreateDeductionComponentRequest as Draft,
  SeyalFeaturesPayrollComponentsDeductionsDeductionComponentResponse as Component,
} from '@/api/models';
import {
  getSeyalFeaturesPayrollComponentsDeductionsGetDeductionComponentsEndpointQueryKey as listKey,
  seyalFeaturesPayrollComponentsDeductionsGetDeductionComponentEndpoint as getComponent,
  seyalFeaturesPayrollComponentsDeductionsCreateDeductionComponentEndpoint as createComponent,
  seyalFeaturesPayrollComponentsDeductionsUpdateDeductionComponentEndpoint as updateComponent,
  seyalFeaturesPayrollComponentsDeductionsDeleteDeductionComponentEndpoint as deleteComponent,
  seyalFeaturesPayrollComponentsDeductionsRestoreDeductionComponentEndpoint as restoreComponent,
  seyalFeaturesPayrollComponentsDeductionsBatchDeleteDeductionComponentEndpoint as batchDelete,
  useSeyalFeaturesPayrollComponentsDeductionsGetDeductionComponentsEndpoint as useComponents,
} from '@/api/endpoints/payroll-deduction-components/payroll-deduction-components';
import { BatchResults, type BatchSummary } from '@/components/common/BatchResults';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import {
  FilterBar,
  FilterSearch,
  FilterSelect,
  IncludeDeletedToggle,
} from '@/components/common/filters';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { PageHeaderActions } from '@/components/common/PageHeaderActions';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { TableActionButton } from '@/components/common/TableActionButton';
import { BatchOperationsBar } from '@/components/organization/batch/BatchOperationsBar';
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
import { Pencil, Plus, RotateCcw, Save, Trash2, X } from '@/components/ui/icons';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { toast } from '@/components/ui/toast';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { usePageSelection } from '@/hooks/usePageSelection';
import { usePermissions } from '@/hooks/usePermissions';
import { parseBatchOperationResult } from '@/lib/batchOperations';
import { getErrorMessage } from '@/lib/errorUtils';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';
import { getEnumLabel, getFieldOptions } from '@/schema';

type EnumField = 'deductionType' | 'status';
const emptyDraft: Draft = { deductionName: '', isRecurring: false, isPreTax: false };
function EnumSelect({
  field,
  value,
  disabled,
  onChange,
}: {
  field: EnumField;
  value: string | undefined;
  disabled: boolean;
  onChange: (value: string) => void;
}) {
  const options = getFieldOptions('DeductionComponents', field);
  const label = field === 'status' ? 'Status' : 'Deduction type';
  return (
    <Select
      value={value ?? ''}
      disabled={disabled}
      onValueChange={(next) => {
        if (next) onChange(next);
      }}
    >
      <SelectTrigger className="w-full min-w-36" aria-label={label}>
        <SelectValue placeholder={`Select ${label.toLowerCase()}`}>
          {options.find((option) => option.value === value)?.label}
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
  );
}
const valid = (draft: Draft) =>
  !!draft.deductionName.trim() && !!draft.deductionType && !!draft.status;

export function DeductionComponents() {
  const url = useGridifyUrlParams({ defaultOrderBy: 'deductionName asc' });
  const [search, setSearch] = useDebouncedUrlSearch();
  const { check } = usePermissions();
  const canManage = check('payroll.manage', { global: true }).allowed;
  const client = useQueryClient();
  const [editing, setEditing] = useState<Component | null>(null);
  const [draft, setDraft] = useState<Draft>(emptyDraft);
  const [creating, setCreating] = useState(false);
  const [target, setTarget] = useState<Component | 'batch' | null>(null);
  const [results, setResults] = useState<BatchSummary | null>(null);
  const [busy, setBusy] = useState(false);
  const [loadingId, setLoadingId] = useState<string | null>(null);
  const scopeKey = url.searchParams.toString();
  useEffect(() => {
    setEditing(null);
  }, [scopeKey]);
  const includeDeleted = url.getParam('deleted') === 'true';
  const type = url.getParam('deductionType');
  const status = url.getParam('componentStatus');
  const builder = createResourceQueryBuilder('DeductionComponents');
  if (url.search)
    builder.addResourceCondition('deductionName', ConditionalOperator.Contains, url.search, false);
  if (type)
    builder.and(true).addResourceCondition('deductionType', ConditionalOperator.Equal, type);
  if (status) builder.and(true).addResourceCondition('status', ConditionalOperator.Equal, status);
  const query = useComponents({
    includeDeleted,
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy,
    filter: builder.build().filter,
  });
  const rows = query.data?.data ?? [];
  const selection = usePageSelection(
    rows,
    (row) =>
      canManage && !row.deletedAt && row.isUserConfigurable === true && !!row.concurrencyToken,
    scopeKey,
  );
  const refresh = () => client.invalidateQueries({ queryKey: listKey() });
  const edit = async (row: Component) => {
    if (!row.id || loadingId || busy || editing) return;
    setLoadingId(row.id);
    try {
      const detail = await getComponent(row.id);
      if (!detail.concurrencyToken) throw new Error('Component version is unavailable.');
      setDraft({
        deductionName: detail.deductionName ?? '',
        deductionType: detail.deductionType,
        status: detail.status,
        isRecurring: detail.isRecurring ?? false,
        isPreTax: detail.isPreTax ?? false,
      });
      setEditing(detail);
    } catch (error) {
      toast.add({
        title: 'Could not load component',
        description: getErrorMessage(error, 'Please try again.'),
        type: 'error',
      });
    } finally {
      setLoadingId(null);
    }
  };
  const save = async () => {
    if (!valid(draft)) return;
    setBusy(true);
    try {
      const request = { ...draft, deductionName: draft.deductionName.trim() };
      if (creating) await createComponent(request);
      else if (editing?.id && editing.concurrencyToken)
        await updateComponent(editing.id, request, {
          headers: { 'If-Match': editing.concurrencyToken },
        });
      else throw new Error('Component version is unavailable.');
      await refresh();
      setCreating(false);
      setEditing(null);
      toast.add({ title: 'Deduction component saved', type: 'success' });
    } catch (error) {
      toast.add({
        title: 'Could not save component',
        description: getErrorMessage(error, 'Please try again.'),
        type: 'error',
      });
    } finally {
      setBusy(false);
    }
  };
  const remove = async () => {
    try {
      if (target === 'batch') {
        const selected = selection.selectedRows;
        const result = await batchDelete({
          items: selected.map((row) => ({ id: row.id, ifMatch: row.concurrencyToken })),
        });
        setResults(
          parseBatchOperationResult(
            result,
            selected.map((row) => ({ id: row.id, name: row.deductionName })),
          ),
        );
        selection.clearSelection();
      } else if (target?.id && target.concurrencyToken) {
        await deleteComponent(target.id, { headers: { 'If-Match': target.concurrencyToken } });
        toast.add({ title: 'Deduction component deleted', type: 'success' });
      } else return false;
      await refresh();
      return true;
    } catch (error) {
      toast.add({
        title: 'Could not delete component',
        description: getErrorMessage(error, 'Please try again.'),
        type: 'error',
      });
      await refresh();
      return false;
    }
  };
  const restore = async (row: Component) => {
    if (!row.id || !row.concurrencyToken) return;
    setLoadingId(row.id);
    try {
      await restoreComponent(row.id, { headers: { 'If-Match': row.concurrencyToken } });
      await refresh();
      toast.add({ title: 'Deduction component restored', type: 'success' });
    } catch (error) {
      toast.add({
        title: 'Could not restore component',
        description: getErrorMessage(error, 'Please try again.'),
        type: 'error',
      });
      await refresh();
    } finally {
      setLoadingId(null);
    }
  };
  const updateEnum = (field: EnumField, value: string) =>
    setDraft((current) => ({ ...current, [field]: value }));
  const columns = [
    { field: 'deductionName', label: 'Name' },
    { field: 'deductionType', label: 'Deduction type' },
    { field: 'isRecurring', label: 'Recurring' },
    { field: 'isPreTax', label: 'Pre-tax' },
    { field: 'status', label: 'Status' },
  ];
  const changeView = (action: () => void) => {
    if (!busy && !loadingId) {
      setEditing(null);
      action();
    }
  };
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: JSON.stringify(draft) !== JSON.stringify(emptyDraft),
    disabled: busy,
    onClose: () => setCreating(false),
    active: creating,
  });
  return (
    <>
      {canManage && (
        <PageHeaderActions>
          <PageHeaderButton
            permission="payroll.manage"
            target={{ global: true }}
            disabled={!!editing || !!loadingId || busy}
            onClick={() => {
              setDraft(emptyDraft);
              setCreating(true);
            }}
          >
            <Plus />
            Add component
          </PageHeaderButton>
        </PageHeaderActions>
      )}
      <FilterBar
        actions={
          <IncludeDeletedToggle
            id="deduction-deleted"
            checked={includeDeleted}
            onCheckedChange={(value) => changeView(() => url.setParam('deleted', value || null))}
          />
        }
      >
        <FilterSearch
          value={search}
          onValueChange={(value) => {
            if (!busy && !loadingId) {
              setEditing(null);
              setSearch(value);
            }
          }}
          placeholder="Search components…"
        />
        <FilterSelect
          value={type || 'all'}
          onValueChange={(value) => changeView(() => url.setParam('deductionType', value))}
          options={[
            { value: 'all', label: 'All types' },
            ...getFieldOptions('DeductionComponents', 'deductionType'),
          ]}
          placeholder="Deduction type"
        />
        <FilterSelect
          value={status || 'all'}
          onValueChange={(value) => changeView(() => url.setParam('componentStatus', value))}
          options={[
            { value: 'all', label: 'All statuses' },
            ...getFieldOptions('DeductionComponents', 'status'),
          ]}
          placeholder="Status"
        />
      </FilterBar>
      {results && (
        <div className="space-y-2">
          <BatchResults result={results} />
          <Button variant="outline" size="sm" onClick={() => setResults(null)}>
            Dismiss
          </Button>
        </div>
      )}
      <div className="overflow-x-auto rounded-xl border border-border bg-card">
        <Table>
          <TableHeader>
            <TableRow>
              {canManage && (
                <TableHead>
                  <Checkbox
                    aria-label="Select all eligible components"
                    checked={selection.allSelected}
                    indeterminate={selection.someSelected}
                    disabled={!selection.hasEligibleRows || !!editing || busy}
                    onCheckedChange={selection.selectPage}
                  />
                </TableHead>
              )}
              {columns.map(({ field, label }) => (
                <TableHead key={field}>
                  <SortableTableHead
                    field={field}
                    label={label}
                    sortField={url.getSortDirection(field) ? field : null}
                    sortDirection={url.getSortDirection(field)}
                    onSort={(field, multi) => changeView(() => url.toggleSort(field, multi))}
                  />
                </TableHead>
              ))}
              {canManage && <TableHead className="text-right">Actions</TableHead>}
            </TableRow>
          </TableHeader>
          <TableBody>
            {query.isPending || query.isError || !rows.length ? (
              <TableRow>
                <TableCell
                  colSpan={canManage ? 7 : 5}
                  className="py-10 text-center text-muted-foreground"
                >
                  {query.isPending
                    ? 'Loading components…'
                    : query.isError
                      ? 'Could not load deduction components.'
                      : 'No deduction components found.'}
                </TableCell>
              </TableRow>
            ) : (
              rows.map((row) => {
                const active = !!editing && editing.id === row.id;
                return (
                  <TableRow key={row.id}>
                    {canManage && (
                      <TableCell>
                        <Checkbox
                          aria-label={`Select ${row.deductionName}`}
                          checked={!!row.id && selection.selectedIds.has(row.id)}
                          disabled={
                            !row.id ||
                            !!row.deletedAt ||
                            !row.isUserConfigurable ||
                            !row.concurrencyToken ||
                            !!editing ||
                            busy
                          }
                          onCheckedChange={(checked) =>
                            row.id && selection.toggleRow(row.id, checked)
                          }
                        />
                      </TableCell>
                    )}
                    <TableCell>
                      {active ? (
                        <Input
                          aria-label="Deduction name"
                          maxLength={256}
                          value={draft.deductionName}
                          disabled={busy}
                          onChange={(event) =>
                            setDraft({ ...draft, deductionName: event.target.value })
                          }
                        />
                      ) : (
                        <>
                          {row.deductionName}
                          {row.deletedAt && (
                            <span className="ml-2 text-muted-foreground">(Deleted)</span>
                          )}
                        </>
                      )}
                    </TableCell>
                    <TableCell>
                      {active ? (
                        <EnumSelect
                          field="deductionType"
                          value={draft.deductionType}
                          disabled={busy}
                          onChange={(value) => updateEnum('deductionType', value)}
                        />
                      ) : (
                        getEnumLabel(
                          'DeductionComponents',
                          'deductionType',
                          row.deductionType ?? '',
                        )
                      )}
                    </TableCell>
                    <TableCell>
                      {active ? (
                        <Checkbox
                          aria-label="Recurring"
                          checked={!!draft.isRecurring}
                          disabled={busy}
                          onCheckedChange={(checked) =>
                            setDraft({ ...draft, isRecurring: checked })
                          }
                        />
                      ) : row.isRecurring ? (
                        'Yes'
                      ) : (
                        'No'
                      )}
                    </TableCell>
                    <TableCell>
                      {active ? (
                        <Checkbox
                          aria-label="Pre-tax"
                          checked={!!draft.isPreTax}
                          disabled={busy}
                          onCheckedChange={(checked) => setDraft({ ...draft, isPreTax: checked })}
                        />
                      ) : row.isPreTax ? (
                        'Yes'
                      ) : (
                        'No'
                      )}
                    </TableCell>
                    <TableCell>
                      {active ? (
                        <EnumSelect
                          field="status"
                          value={draft.status}
                          disabled={busy}
                          onChange={(value) => updateEnum('status', value)}
                        />
                      ) : (
                        getEnumLabel('DeductionComponents', 'status', row.status ?? '')
                      )}
                    </TableCell>
                    {canManage && (
                      <TableCell>
                        <div className="flex justify-end gap-1">
                          {active ? (
                            <>
                              <TableActionButton
                                label="Save component"
                                tone="success"
                                disabled={busy || !valid(draft)}
                                onClick={() => void save()}
                              >
                                <Save />
                              </TableActionButton>
                              <TableActionButton
                                label="Cancel editing"
                                disabled={busy}
                                onClick={() => setEditing(null)}
                              >
                                <X />
                              </TableActionButton>
                            </>
                          ) : row.deletedAt ? (
                            <TableActionButton
                              label="Restore component"
                              tone="success"
                              disabled={!row.concurrencyToken || !!loadingId || !!editing || busy}
                              onClick={() => void restore(row)}
                            >
                              <RotateCcw />
                            </TableActionButton>
                          ) : (
                            <>
                              <TableActionButton
                                label="Edit component"
                                disabled={!row.id || !!loadingId || !!editing || busy}
                                onClick={() => void edit(row)}
                              >
                                <Pencil />
                              </TableActionButton>
                              {row.isUserConfigurable && (
                                <TableActionButton
                                  label="Delete component"
                                  tone="destructive"
                                  disabled={
                                    !row.concurrencyToken || !!loadingId || !!editing || busy
                                  }
                                  onClick={() => setTarget(row)}
                                >
                                  <Trash2 />
                                </TableActionButton>
                              )}
                            </>
                          )}
                        </div>
                      </TableCell>
                    )}
                  </TableRow>
                );
              })
            )}
          </TableBody>
        </Table>
        <GridifyPagination
          page={url.page}
          pageSize={url.pageSize}
          totalCount={query.data?.count ?? 0}
          onPageChange={(page) => changeView(() => url.setPage(page))}
          onPageSizeChange={(size) => changeView(() => url.setPageSize(size))}
        />
      </div>
      <BatchOperationsBar
        selectedCount={selection.selectedIds.size}
        onClearSelection={selection.clearSelection}
        onOpenBatchDelete={!editing && !busy ? () => setTarget('batch') : undefined}
        entityNamePlural="components"
      />
      <ConfirmDialog
        open={!!target}
        onOpenChange={(open) => !open && setTarget(null)}
        title={target === 'batch' ? 'Delete selected components?' : 'Delete deduction component?'}
        description={
          target === 'batch'
            ? `Delete ${selection.selectedIds.size} selected components?`
            : `Delete ${target?.deductionName ?? 'this component'}?`
        }
        confirmLabel="Delete"
        onConfirm={remove}
      />
      <Dialog open={creating} onOpenChange={handleOpenChange}>
        <DialogContent layout="two-column">
          <DialogHeader>
            <DialogTitle>Add deduction component</DialogTitle>
          </DialogHeader>
          <DialogBody>
            <DialogGrid columns={2}>
              <div className="dialog-span-full space-y-2">
                <Label htmlFor="deduction-name">Name</Label>
                <Input
                  id="deduction-name"
                  maxLength={256}
                  value={draft.deductionName}
                  disabled={busy}
                  onChange={(event) => setDraft({ ...draft, deductionName: event.target.value })}
                />
              </div>
              <div className="space-y-2">
                <Label>Deduction type</Label>
                <EnumSelect
                  field="deductionType"
                  value={draft.deductionType}
                  disabled={busy}
                  onChange={(value) => updateEnum('deductionType', value)}
                />
              </div>
              <div className="space-y-2">
                <Label>Status</Label>
                <EnumSelect
                  field="status"
                  value={draft.status}
                  disabled={busy}
                  onChange={(value) => updateEnum('status', value)}
                />
              </div>
              <label className="flex items-center gap-2 text-sm">
                <Checkbox
                  checked={!!draft.isRecurring}
                  disabled={busy}
                  onCheckedChange={(checked) => setDraft({ ...draft, isRecurring: checked })}
                />
                Recurring
              </label>
              <label className="flex items-center gap-2 text-sm">
                <Checkbox
                  checked={!!draft.isPreTax}
                  disabled={busy}
                  onCheckedChange={(checked) => setDraft({ ...draft, isPreTax: checked })}
                />
                Pre-tax
              </label>
            </DialogGrid>
          </DialogBody>
          <DialogFooter>
            <Button variant="outline" disabled={busy} onClick={requestClose}>
              Cancel
            </Button>
            <Button disabled={busy || !valid(draft)} onClick={() => void save()}>
              {busy ? 'Saving…' : 'Save component'}
            </Button>
          </DialogFooter>
          {discardDialog}
        </DialogContent>
      </Dialog>
    </>
  );
}
