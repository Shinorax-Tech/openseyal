import { useEffect, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  getSeyalFeaturesPayrollPayDeductionsGetPayDeductionEndpointQueryKey as detailKey,
  seyalFeaturesPayrollPayDeductionsRestorePayDeductionEndpoint as restoreDeduction,
  seyalFeaturesPayrollPayDeductionsUpdatePayDeductionEndpoint as updateDeduction,
  useSeyalFeaturesPayrollPayDeductionsGetPayDeductionsEndpoint as useDeductions,
} from '@/api/endpoints/pay-deductions-lop/pay-deductions-lop';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import type {
  SeyalFeaturesPayrollPayDeductionsPayDeductionResponse as Deduction,
  SeyalFeaturesPayrollPayDeductionsUpdatePayDeductionRequest as DeductionUpdate,
} from '@/api/models';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { NumberInput } from '@/components/common/NumberInput';
import {
  FilterBar,
  FilterDateRange,
  FilterSearch,
  FilterSelect,
  IncludeDeletedToggle,
} from '@/components/common/filters';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { SearchSelect } from '@/components/common/SearchSelect';
import { TableActionButton } from '@/components/common/TableActionButton';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { EarnedTable } from '@/components/leaves/earned/EarnedTable';
import { BatchOperationsBar } from '@/components/organization/batch/BatchOperationsBar';
import { Checkbox } from '@/components/ui/checkbox';
import { Check, Pencil, Plus, RotateCcw, X } from '@/components/ui/icons';
import { Textarea } from '@/components/ui/textarea';
import { toast } from '@/components/ui/toast';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { usePageSelection } from '@/hooks/usePageSelection';
import { denied } from '@/lib/access/permissions';
import { getErrorMessage } from '@/lib/errorUtils';
import { ConditionalOperator as Operator, createResourceQueryBuilder } from '@/lib/gridify';
import { getBatchConstraints } from '@/schema';
import { PayDeductionBatchDeleteDialog } from './PayDeductionBatchDeleteDialog';
import { CreatePayDeductionDialog, isValidDeductionDays } from './PayDeductionDialogs';
import { PayDeductionSheet } from './PayDeductionSheet';
import { refreshPayDeductions, usePayDeductionAccess } from './payDeductionQueries';

const lookups = createLookupLoaders(LookupContext.PayDeductionFilter);
const maxDelete = getBatchConstraints('PayDeductions')?.MaxDelete;
const statusOptions = [
  { value: 'all', label: 'All statuses' },
  { value: 'false', label: 'Not revoked' },
  { value: 'true', label: 'Revoked' },
];

type DeductionDraft = {
  id: string;
  scope: string;
  original: Deduction;
  days: string;
  reason: string;
};

export function PayDeductionsPage() {
  const client = useQueryClient();
  const { canManage, canChange } = usePayDeductionAccess();
  const url = useGridifyUrlParams({ defaultOrderBy: 'date desc' });
  const [search, setSearch] = useDebouncedUrlSearch();
  const [createOpen, setCreateOpen] = useState(false);
  const [restoreTarget, setRestoreTarget] = useState<Deduction | null>(null);
  const [batchRows, setBatchRows] = useState<Deduction[] | null>(null);
  const [draft, setDraft] = useState<DeductionDraft | null>(null);
  const [saving, setSaving] = useState(false);
  const id = url.getParam('deduction');
  const branchId = url.getParam('branch');
  const departmentId = url.getParam('department');
  const status = url.getParam('revoked');
  const from = url.getParam('from');
  const to = url.getParam('to');
  const includeDeleted = url.getParam('deleted') === 'true';
  const builder = createResourceQueryBuilder('PayDeductions');

  if (url.search) {
    builder
      .startGroup()
      .addResourceCondition('employeeName', Operator.Contains, url.search, false)
      .or()
      .addResourceCondition('employeeCode', Operator.Contains, url.search, false)
      .endGroup();
  }
  if (branchId) builder.and(true).addResourceCondition('branchId', Operator.Equal, branchId);
  if (departmentId)
    builder.and(true).addResourceCondition('departmentId', Operator.Equal, departmentId);
  if (status === 'true' || status === 'false') {
    builder.and(true).addResourceCondition('isRevoked', Operator.Equal, status === 'true');
  }
  if (from) builder.and(true).addResourceCondition('date', Operator.GreaterThanOrEqual, from);
  if (to) builder.and(true).addResourceCondition('date', Operator.LessThanOrEqual, to);

  const params = {
    includeDeleted,
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy,
    filter: builder.build().filter,
  };
  const query = useDeductions(params);
  const rows = query.data?.data ?? [];
  const scope = JSON.stringify(params);
  const editing = draft?.scope === scope ? draft : null;
  useEffect(() => {
    setDraft((current) => (current?.scope === scope ? current : null));
  }, [scope]);

  const editRow = editing ? rows.find((row) => row.id === editing.id) : undefined;
  const canEdit = (row: Deduction) => !row.deletedAt && !row.isRevoked && canChange(row);
  const stale = Boolean(editing && editRow?.concurrencyToken !== editing.original.concurrencyToken);
  const nextDays = Number(editing?.days);
  const changedDays = Boolean(
    editing && (editing.days ? nextDays !== editing.original.days : editing.original.days != null),
  );
  const validDays = !changedDays || isValidDeductionDays(nextDays);
  const nextReason = editing?.reason.trim() ?? '';
  const changedReason = editing && nextReason !== (editing.original.reason ?? '').trim();
  const changes: DeductionUpdate = {
    ...(changedDays && { days: nextDays }),
    ...(changedReason && { reason: nextReason }),
  };
  const canSave =
    editRow &&
    canEdit(editRow) &&
    !stale &&
    validDays &&
    (!changedReason || Boolean(nextReason)) &&
    Object.keys(changes).length > 0;
  const canDelete = (row: Deduction) => !row.deletedAt && row.id !== editing?.id && canChange(row);
  const selection = usePageSelection(rows, canDelete, scope);
  const tooMany = maxDelete != null && selection.selectedRows.length > maxDelete;
  const branch = rows.find((row) => row.branchId === branchId);
  const department = rows.find((row) => row.departmentId === departmentId);

  function startEdit(row: Deduction) {
    if (saving || editRow || !row.id || !canEdit(row)) return;
    setDraft({
      id: row.id,
      scope,
      original: row,
      days: String(row.days ?? ''),
      reason: row.reason ?? '',
    });
  }

  async function saveEdit() {
    if (!editing?.original.concurrencyToken || saving || !canSave) return;
    const { id, original } = editing;
    setSaving(true);
    try {
      const updated = await updateDeduction(id, changes, {
        headers: { 'If-Match': original.concurrencyToken },
      });
      client.setQueryData(detailKey(id, { includeDeleted }), updated);
      setDraft(null);
      toast.add({ title: 'Pay deduction updated', type: 'success' });
    } catch (error) {
      toast.add({
        title: 'Could not update pay deduction',
        description: getErrorMessage(error),
        type: 'error',
      });
    } finally {
      await refreshPayDeductions(client, [id]);
      setSaving(false);
    }
  }

  async function restore() {
    if (!restoreTarget?.id || !restoreTarget.concurrencyToken) return false;
    const { id, concurrencyToken } = restoreTarget;
    try {
      const restored = await restoreDeduction(id, { headers: { 'If-Match': concurrencyToken } });
      client.setQueryData(detailKey(id, { includeDeleted }), restored);
      toast.add({ title: 'Pay deduction restored', type: 'success' });
    } catch (error) {
      toast.add({
        title: 'Could not restore pay deduction',
        description: getErrorMessage(error),
        type: 'error',
      });
    }
    await refreshPayDeductions(client, [id]);
    return true;
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Pay Deductions"
        actions={
          canManage && (
            <PageHeaderButton
              permission="pay_deductions.manage"
              onClick={() => setCreateOpen(true)}
            >
              <Plus /> Add deduction
            </PageHeaderButton>
          )
        }
      />
      <FilterBar
        actions={
          <IncludeDeletedToggle
            id="pay-deductions-deleted"
            checked={includeDeleted}
            onCheckedChange={(checked) => url.setParam('deleted', checked || null)}
          />
        }
      >
        <FilterSearch value={search} onValueChange={setSearch} placeholder="Search employees…" />
        <SearchSelect
          value={branchId}
          onValueChange={(value) => url.setParams({ branch: value, department: null })}
          loadOptions={lookups.loadBranchOptions}
          initialOption={
            branchId ? { value: branchId, label: branch?.branchName || 'Selected branch' } : null
          }
          defaultOption={{ value: null, label: 'All branches' }}
          placeholder="All branches"
          searchPlaceholder="Search branches…"
          triggerClassName="w-44"
        />
        <SearchSelect
          value={departmentId}
          onValueChange={(value) => url.setParam('department', value)}
          loadOptions={(text, signal) => lookups.loadDepartmentOptions(text, signal, branchId)}
          initialOption={
            departmentId
              ? { value: departmentId, label: department?.departmentName || 'Selected department' }
              : null
          }
          defaultOption={{ value: null, label: 'All departments' }}
          placeholder="All departments"
          searchPlaceholder="Search departments…"
          triggerClassName="w-44"
        />
        <FilterSelect
          value={status || 'all'}
          onValueChange={(value) => url.setParam('revoked', value)}
          options={statusOptions}
          aria-label="Revocation status"
          placeholder="All statuses"
        />
        <FilterDateRange
          dateFrom={from}
          dateTo={to}
          onChange={(dateFrom, dateTo) => url.setParams({ from: dateFrom, to: dateTo })}
        />
      </FilterBar>

      <EarnedTable
        query={query}
        url={url}
        empty="No pay deductions found."
        canOpen={(row) => !editing || row.id !== editing.id}
        onOpen={(row) => url.setParam('deduction', row.id, false)}
        selection={
          canManage
            ? {
                header: (
                  <Checkbox
                    checked={selection.allSelected}
                    indeterminate={selection.someSelected}
                    disabled={!selection.hasEligibleRows || Boolean(query.error)}
                    onCheckedChange={selection.selectPage}
                    aria-label="Select all deletable deductions on this page"
                  />
                ),
                render: (row) =>
                  row.id && canDelete(row) ? (
                    <Checkbox
                      checked={selection.selectedIds.has(row.id)}
                      onCheckedChange={(checked) => selection.toggleRow(row.id!, checked)}
                      aria-label={`Select deduction for ${row.employeeName || row.employeeCode || 'employee'} · ${row.date || 'undated'}`}
                    />
                  ) : null,
              }
            : undefined
        }
        columns={[
          {
            label: 'Employee',
            field: 'employeeName',
            render: (row) => (
              <EntityLink
                type="employee"
                id={row.employeeId}
                label={row.employeeName || 'Employee'}
              />
            ),
          },
          {
            label: 'Employee code',
            field: 'employeeCode',
            render: (row) => row.employeeCode || '—',
          },
          { label: 'Branch', field: 'branchName', render: (row) => row.branchName || '—' },
          {
            label: 'Department',
            field: 'departmentName',
            render: (row) => row.departmentName || '—',
          },
          { label: 'Date', field: 'date', render: (row) => row.date || '—' },
          {
            label: 'Days',
            field: 'days',
            render: (row) =>
              editing && row.id === editing.id ? (
                <NumberInput
                  aria-label="Days"
                  className="min-w-21"
                  value={editing.days}
                  min={0.01}
                  max={1}
                  step={0.01}
                  aria-invalid={!validDays}
                  disabled={saving || stale}
                  onChange={(event) => setDraft({ ...editing, days: event.target.value })}
                />
              ) : (
                (row.days ?? '—')
              ),
          },
          {
            label: 'Reason',
            field: 'reason',
            render: (row) =>
              editing && row.id === editing.id ? (
                <Textarea
                  aria-label="Reason"
                  className="min-w-48"
                  value={editing.reason}
                  aria-invalid={Boolean(changedReason && !nextReason)}
                  disabled={saving || stale}
                  onChange={(event) => setDraft({ ...editing, reason: event.target.value })}
                />
              ) : (
                <span className="block max-w-64 truncate" title={row.reason || undefined}>
                  {row.reason || '—'}
                </span>
              ),
          },
          {
            label: 'Revoked',
            field: 'isRevoked',
            render: (row) => (
              <>
                {row.isRevoked ? 'Yes' : 'No'}
                {row.deletedAt && <span className="ml-2 text-muted-foreground">(Deleted)</span>}
              </>
            ),
          },
          ...(canManage
            ? [
                {
                  label: 'Actions',
                  render: (row: Deduction) => (
                    <div className="flex flex-col items-end gap-1">
                      <div className="flex justify-end gap-1">
                        {editing && row.id === editing.id ? (
                          <>
                            <TableActionButton
                              label={saving ? 'Saving deduction…' : 'Save changes'}
                              tone="success"
                              disabled={!canSave || saving}
                              onClick={() => void saveEdit()}
                            >
                              <Check />
                            </TableActionButton>
                            <TableActionButton
                              label="Cancel edit"
                              disabled={saving}
                              onClick={() => setDraft(null)}
                            >
                              <X />
                            </TableActionButton>
                          </>
                        ) : row.deletedAt && canChange(row) ? (
                          <TableActionButton
                            label="Restore deduction"
                            tone="success"
                            disabled={saving}
                            onClick={() => setRestoreTarget(row)}
                          >
                            <RotateCcw />
                          </TableActionButton>
                        ) : (
                          canEdit(row) && (
                            <TableActionButton
                              label="Edit deduction"
                              disabled={saving || Boolean(editRow)}
                              onClick={() => startEdit(row)}
                            >
                              <Pencil />
                            </TableActionButton>
                          )
                        )}
                      </div>
                      {editing && row.id === editing.id && (
                        <p
                          className="max-w-40 text-right text-xs whitespace-normal text-destructive"
                          aria-live="polite"
                        >
                          {stale
                            ? 'Deduction changed. Cancel and edit again.'
                            : !validDays
                              ? 'Enter 0.01 to 1 day, up to two decimal places.'
                              : changedReason && !nextReason
                                ? 'Enter a reason.'
                                : null}
                        </p>
                      )}
                    </div>
                  ),
                },
              ]
            : []),
        ]}
      />

      <BatchOperationsBar
        selectedCount={query.error ? 0 : selection.selectedRows.length}
        onClearSelection={selection.clearSelection}
        entityNamePlural="deductions"
        deleteAccess={tooMany ? denied(`Select up to ${maxDelete} deductions.`) : undefined}
        onOpenBatchDelete={() => {
          if (!tooMany) setBatchRows(selection.selectedRows);
        }}
      />
      {id && (
        <PayDeductionSheet
          key={id}
          id={id}
          includeDeleted={includeDeleted}
          onClose={() => url.setParam('deduction', null, false)}
        />
      )}
      {createOpen && (
        <CreatePayDeductionDialog
          onClose={() => setCreateOpen(false)}
          onSaved={(saved) => {
            setCreateOpen(false);
            if (saved.id) {
              client.setQueryData(detailKey(saved.id, { includeDeleted }), saved);
              url.setParam('deduction', saved.id, false);
            }
            void refreshPayDeductions(client);
          }}
        />
      )}
      {restoreTarget && (
        <ConfirmDialog
          open
          onOpenChange={(open) => {
            if (!open) setRestoreTarget(null);
          }}
          title="Restore pay deduction?"
          description={[restoreTarget.employeeName, restoreTarget.date].filter(Boolean).join(' · ')}
          confirmLabel="Restore"
          variant="default"
          onConfirm={restore}
        />
      )}
      {batchRows && (
        <PayDeductionBatchDeleteDialog
          rows={batchRows}
          onProcessed={selection.clearSelection}
          onClose={() => setBatchRows(null)}
        />
      )}
    </div>
  );
}
