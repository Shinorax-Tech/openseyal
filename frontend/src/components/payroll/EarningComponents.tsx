import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type {
  SeyalFeaturesPayrollComponentsEarningsCreateEarningComponentRequest as Draft,
  SeyalFeaturesPayrollComponentsEarningsEarningComponentResponse as Component,
} from '@/api/models';
import {
  getSeyalFeaturesPayrollComponentsEarningsGetEarningComponentsEndpointQueryKey as listKey,
  seyalFeaturesPayrollComponentsEarningsGetEarningComponentEndpoint as getComponent,
  seyalFeaturesPayrollComponentsEarningsCreateEarningComponentEndpoint as createComponent,
  seyalFeaturesPayrollComponentsEarningsUpdateEarningComponentEndpoint as updateComponent,
  seyalFeaturesPayrollComponentsEarningsDeleteEarningComponentEndpoint as deleteComponent,
  seyalFeaturesPayrollComponentsEarningsRestoreEarningComponentEndpoint as restoreComponent,
  seyalFeaturesPayrollComponentsEarningsBatchDeleteEarningComponentEndpoint as batchDelete,
  useSeyalFeaturesPayrollComponentsEarningsGetEarningComponentsEndpoint as useComponents,
} from '@/api/endpoints/payroll-earning-components/payroll-earning-components';
import { PageHeaderActions } from '@/components/common/PageHeaderActions';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import {
  FilterBar,
  FilterSearch,
  FilterSelect,
  IncludeDeletedToggle,
} from '@/components/common/filters';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { TableActionButton } from '@/components/common/TableActionButton';
import { BatchOperationsBar } from '@/components/organization/batch/BatchOperationsBar';
import { Checkbox } from '@/components/ui/checkbox';
import { Pencil, Plus, RotateCcw, Trash2 } from '@/components/ui/icons';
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
import { getErrorMessage } from '@/lib/errorUtils';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';
import { getEnumLabel, getFieldOptions } from '@/schema';
import { EarningComponentDialog } from './EarningComponentDialog';

export function EarningComponents() {
  const url = useGridifyUrlParams({ defaultOrderBy: 'displayName asc' });
  const [search, setSearch] = useDebouncedUrlSearch();
  const { check } = usePermissions();
  const canManage = check('payroll.manage', { global: true }).allowed;
  const client = useQueryClient();
  const [editor, setEditor] = useState<Component | 'create' | null>(null);
  const [target, setTarget] = useState<Component | 'batch' | null>(null);
  const [busy, setBusy] = useState(false);
  const [loadingId, setLoadingId] = useState<string | null>(null);
  const includeDeleted = url.getParam('deleted') === 'true';
  const type = url.getParam('earningType');
  const status = url.getParam('componentStatus');
  const builder = createResourceQueryBuilder('EarningComponents');
  if (url.search)
    builder.addResourceCondition('displayName', ConditionalOperator.Contains, url.search, false);
  if (type) builder.and(true).addResourceCondition('earningType', ConditionalOperator.Equal, type);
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
    url.searchParams.toString(),
  );
  const refresh = () => client.invalidateQueries({ queryKey: listKey() });
  const edit = async (row: Component) => {
    if (!row.id || loadingId) return;
    setLoadingId(row.id);
    try {
      const detail = await getComponent(row.id);
      if (!detail.concurrencyToken) throw new Error('Component version is unavailable.');
      setEditor(detail);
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
  const save = async (draft: Draft) => {
    setBusy(true);
    try {
      if (editor === 'create') await createComponent(draft);
      else if (editor?.id && editor.concurrencyToken)
        await updateComponent(editor.id, draft, {
          headers: { 'If-Match': editor.concurrencyToken },
        });
      else throw new Error('Component version is unavailable.');
      await refresh();
      setEditor(null);
      toast.add({ title: 'Earning component saved', type: 'success' });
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
        const result = await batchDelete({
          items: selection.selectedRows.map((row) => ({
            id: row.id,
            ifMatch: row.concurrencyToken,
          })),
        });
        const failed = result.failed?.length ?? 0;
        toast.add({
          title: `${result.successful?.length ?? 0} components deleted`,
          description: failed ? `${failed} could not be deleted.` : undefined,
          type: failed ? 'error' : 'success',
        });
        selection.clearSelection();
      } else if (target?.id && target.concurrencyToken) {
        await deleteComponent(target.id, { headers: { 'If-Match': target.concurrencyToken } });
        toast.add({ title: 'Earning component deleted', type: 'success' });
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
      toast.add({ title: 'Earning component restored', type: 'success' });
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
  const columns = [
    { field: 'displayName', label: 'Name' },
    { field: 'earningType', label: 'Earning type' },
    { field: 'valueType', label: 'Value type' },
    { field: 'status', label: 'Status' },
  ];
  return (
    <>
      {canManage && (
        <PageHeaderActions>
          <PageHeaderButton
            permission="payroll.manage"
            target={{ global: true }}
            onClick={() => setEditor('create')}
          >
            <Plus />
            Add component
          </PageHeaderButton>
        </PageHeaderActions>
      )}
      <FilterBar
        actions={
          <IncludeDeletedToggle
            id="earning-deleted"
            checked={includeDeleted}
            onCheckedChange={(value) => url.setParam('deleted', value || null)}
          />
        }
      >
        <FilterSearch value={search} onValueChange={setSearch} placeholder="Search components…" />
        <FilterSelect
          value={type || 'all'}
          onValueChange={(value) => url.setParam('earningType', value)}
          options={[
            { value: 'all', label: 'All types' },
            ...getFieldOptions('EarningComponents', 'earningType'),
          ]}
          placeholder="Earning type"
        />
        <FilterSelect
          value={status || 'all'}
          onValueChange={(value) => url.setParam('componentStatus', value)}
          options={[
            { value: 'all', label: 'All statuses' },
            ...getFieldOptions('EarningComponents', 'status'),
          ]}
          placeholder="Status"
        />
      </FilterBar>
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
                    disabled={!selection.hasEligibleRows}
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
                    onSort={url.toggleSort}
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
                  colSpan={canManage ? 6 : 4}
                  className="py-10 text-center text-muted-foreground"
                >
                  {query.isPending
                    ? 'Loading components…'
                    : query.isError
                      ? 'Could not load earning components.'
                      : 'No earning components found.'}
                </TableCell>
              </TableRow>
            ) : (
              rows.map((row) => (
                <TableRow key={row.id}>
                  {canManage && (
                    <TableCell>
                      <Checkbox
                        aria-label={`Select ${row.displayName}`}
                        checked={!!row.id && selection.selectedIds.has(row.id)}
                        disabled={
                          !row.id ||
                          !!row.deletedAt ||
                          !row.isUserConfigurable ||
                          !row.concurrencyToken
                        }
                        onCheckedChange={(checked) =>
                          row.id && selection.toggleRow(row.id, checked)
                        }
                      />
                    </TableCell>
                  )}
                  <TableCell>
                    {row.displayName}
                    {row.deletedAt && <span className="ml-2 text-muted-foreground">(Deleted)</span>}
                  </TableCell>
                  <TableCell>
                    {getEnumLabel('EarningComponents', 'earningType', row.earningType ?? '')}
                  </TableCell>
                  <TableCell>
                    {getEnumLabel('EarningComponents', 'valueType', row.valueType ?? '')}
                  </TableCell>
                  <TableCell>
                    {getEnumLabel('EarningComponents', 'status', row.status ?? '')}
                  </TableCell>
                  {canManage && (
                    <TableCell>
                      <div className="flex justify-end gap-1">
                        {row.deletedAt ? (
                          <TableActionButton
                            label="Restore component"
                            tone="success"
                            disabled={!row.concurrencyToken || !!loadingId}
                            onClick={() => void restore(row)}
                          >
                            <RotateCcw />
                          </TableActionButton>
                        ) : (
                          <>
                            <TableActionButton
                              label="Edit component"
                              disabled={!!loadingId}
                              onClick={() => void edit(row)}
                            >
                              <Pencil />
                            </TableActionButton>
                            {row.isUserConfigurable && (
                              <TableActionButton
                                label="Delete component"
                                tone="destructive"
                                disabled={!row.concurrencyToken || !!loadingId}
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
              ))
            )}
          </TableBody>
        </Table>
        <GridifyPagination
          page={url.page}
          pageSize={url.pageSize}
          totalCount={query.data?.count ?? 0}
          onPageChange={url.setPage}
          onPageSizeChange={url.setPageSize}
        />
      </div>
      <BatchOperationsBar
        selectedCount={selection.selectedIds.size}
        onClearSelection={selection.clearSelection}
        onOpenBatchDelete={() => setTarget('batch')}
        entityNamePlural="components"
      />
      <ConfirmDialog
        open={!!target}
        onOpenChange={(open) => !open && setTarget(null)}
        title={target === 'batch' ? 'Delete selected components?' : 'Delete earning component?'}
        description={
          target === 'batch'
            ? `Delete ${selection.selectedIds.size} selected components?`
            : `Delete ${target?.displayName ?? 'this component'}?`
        }
        confirmLabel="Delete"
        onConfirm={remove}
      />
      {editor && (
        <EarningComponentDialog
          component={editor === 'create' ? null : editor}
          busy={busy}
          onClose={() => setEditor(null)}
          onSave={(draft) => void save(draft)}
        />
      )}
    </>
  );
}
