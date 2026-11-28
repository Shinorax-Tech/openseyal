import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { useSeyalFeaturesPayrollAdjustmentsGetPayrollAdjustmentsEndpoint as useAdjustments } from '@/api/endpoints/payroll-adjustments/payroll-adjustments';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import type { SeyalFeaturesPayrollAdjustmentsPayrollAdjustmentResponse as Adjustment } from '@/api/models';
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
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { EarnedTable } from '@/components/leaves/earned/EarnedTable';
import { BatchOperationsBar } from '@/components/organization/batch/BatchOperationsBar';
import { formatSalaryAmount } from '@/components/salaries/SalaryDetails';
import { Badge } from '@/components/ui/badge';
import { Checkbox } from '@/components/ui/checkbox';
import { Lock, Plus } from '@/components/ui/icons';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { usePageSelection } from '@/hooks/usePageSelection';
import { denied } from '@/lib/access/permissions';
import { ConditionalOperator as Operator, createResourceQueryBuilder } from '@/lib/gridify';
import { getBatchConstraints, getEnumLabel, getFieldOptions } from '@/schema';
import { PayrollAdjustmentBatchDialog } from './PayrollAdjustmentBatchDialog';
import { PayrollAdjustmentDialog } from './PayrollAdjustmentDialog';
import { PayrollAdjustmentSheet } from './PayrollAdjustmentSheet';
import { refreshAdjustments, useAdjustmentAccess } from './adjustmentQueries';

const lookups = createLookupLoaders(LookupContext.PayrollAdjustmentFilter);
const typeOptions = [
  { value: 'all', label: 'All types' },
  ...getFieldOptions('PayrollAdjustments', 'adjustmentType'),
];
const maxDelete = getBatchConstraints('PayrollAdjustments')?.MaxDelete;
const lockOptions = [
  { value: 'all', label: 'All lock statuses' },
  { value: 'true', label: 'Locked' },
  { value: 'false', label: 'Unlocked' },
];

export function PayrollAdjustmentsPage() {
  const client = useQueryClient();
  const { canManage, canChange } = useAdjustmentAccess();
  const url = useGridifyUrlParams({ defaultOrderBy: 'attributionDate desc' });
  const [search, setSearch] = useDebouncedUrlSearch();
  const [editor, setEditor] = useState<Adjustment | 'create' | null>(null);
  const [batchRows, setBatchRows] = useState<Adjustment[] | null>(null);
  const id = url.getParam('adjustment');
  const branchId = url.getParam('branch');
  const departmentId = url.getParam('department');
  const type = url.getParam('type');
  const lock = url.getParam('locked');
  const from = url.getParam('from');
  const to = url.getParam('to');
  const includeDeleted = url.getParam('deleted') === 'true';
  const builder = createResourceQueryBuilder('PayrollAdjustments');

  if (url.search) {
    builder
      .startGroup()
      .addResourceCondition('employeeName', Operator.Contains, url.search, false)
      .or()
      .addResourceCondition('employeeCode', Operator.Contains, url.search, false)
      .or()
      .addResourceCondition('componentName', Operator.Contains, url.search, false)
      .endGroup();
  }
  if (branchId) builder.and(true).addResourceCondition('branchId', Operator.Equal, branchId);
  if (departmentId)
    builder.and(true).addResourceCondition('departmentId', Operator.Equal, departmentId);
  if (type && type !== 'all')
    builder.and(true).addResourceCondition('adjustmentType', Operator.Equal, type);
  if (lock === 'true' || lock === 'false')
    builder.and(true).addResourceCondition('isLocked', Operator.Equal, lock === 'true');
  if (from)
    builder.and(true).addResourceCondition('attributionDate', Operator.GreaterThanOrEqual, from);
  if (to) builder.and(true).addResourceCondition('attributionDate', Operator.LessThanOrEqual, to);
  const params = {
    includeDeleted,
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy,
    filter: builder.build().filter,
  };
  const query = useAdjustments(params);
  const rows = query.data?.data ?? [];
  const selection = usePageSelection(rows, canChange, JSON.stringify(params));
  const tooMany = maxDelete != null && selection.selectedRows.length > maxDelete;
  const branch = rows.find((row) => row.branchId === branchId);
  const department = rows.find((row) => row.departmentId === departmentId);

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Payroll Adjustments"
        actions={
          canManage && (
            <PageHeaderButton permission="payroll.manage" onClick={() => setEditor('create')}>
              <Plus /> Add adjustment
            </PageHeaderButton>
          )
        }
      />
      <FilterBar
        actions={
          <IncludeDeletedToggle
            id="payroll-adjustments-deleted"
            checked={includeDeleted}
            onCheckedChange={(checked) => url.setParam('deleted', checked || null)}
          />
        }
      >
        <FilterSearch
          value={search}
          onValueChange={setSearch}
          placeholder="Search employees or components…"
        />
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
          value={type || 'all'}
          options={typeOptions}
          aria-label="Adjustment type"
          placeholder="All types"
          onValueChange={(value) => url.setParam('type', value)}
        />
        <FilterSelect
          value={lock || 'all'}
          options={lockOptions}
          aria-label="Lock status"
          placeholder="All lock statuses"
          onValueChange={(value) => url.setParam('locked', value)}
        />
        <FilterDateRange
          dateFrom={from}
          dateTo={to}
          placeholder="Attribution date"
          onChange={(start, end) => url.setParams({ from: start, to: end })}
        />
      </FilterBar>
      <EarnedTable
        query={query}
        url={url}
        empty="No payroll adjustments found."
        onOpen={(row) => url.setParam('adjustment', row.id, false)}
        selection={
          canManage
            ? {
                header: (
                  <Checkbox
                    checked={selection.allSelected}
                    indeterminate={selection.someSelected}
                    disabled={!selection.hasEligibleRows || Boolean(query.error)}
                    onCheckedChange={selection.selectPage}
                    aria-label="Select all eligible adjustments on this page"
                  />
                ),
                render: (row) =>
                  row.id &&
                  canChange(row) && (
                    <Checkbox
                      checked={selection.selectedIds.has(row.id)}
                      onCheckedChange={(checked) => selection.toggleRow(row.id!, checked)}
                      aria-label={`Select adjustment for ${row.employeeName || row.employeeCode || 'employee'} · ${row.attributionDate || 'undated'}`}
                    />
                  ),
              }
            : undefined
        }
        columns={[
          {
            label: 'Employee',
            field: 'employeeName',
            render: (row) => (
              <>
                <EntityLink
                  type="employee"
                  id={row.employeeId}
                  label={row.employeeName || 'Employee'}
                />
                {row.deletedAt && <span className="ml-2 text-muted-foreground">(Deleted)</span>}
              </>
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
          {
            label: 'Type',
            field: 'adjustmentType',
            render: (row) =>
              getEnumLabel('PayrollAdjustments', 'adjustmentType', row.adjustmentType ?? '') || '—',
          },
          { label: 'Component', field: 'componentName', render: (row) => row.componentName || '—' },
          {
            label: 'Amount',
            field: 'amount',
            render: (row) => formatSalaryAmount(row.amount, row.currency),
          },
          {
            label: 'Attribution date',
            field: 'attributionDate',
            render: (row) => row.attributionDate || '—',
          },
          {
            label: 'Pay period start',
            field: 'payPeriodStart',
            render: (row) => row.payPeriodStart || '—',
          },
          {
            label: 'Pay period end',
            field: 'payPeriodEnd',
            render: (row) => row.payPeriodEnd || '—',
          },
          {
            label: 'Lock status',
            field: 'isLocked',
            render: (row) =>
              row.isLocked ? (
                <Badge variant="outline" className="border-warning/30 bg-warning-soft text-warning">
                  <Lock aria-hidden="true" /> Locked
                </Badge>
              ) : (
                'Unlocked'
              ),
          },
        ]}
      />
      <BatchOperationsBar
        selectedCount={query.error ? 0 : selection.selectedRows.length}
        entityNamePlural="adjustments"
        onClearSelection={selection.clearSelection}
        deleteAccess={tooMany ? denied(`Select up to ${maxDelete} adjustments.`) : undefined}
        onOpenBatchDelete={() => {
          if (!tooMany) setBatchRows(selection.selectedRows);
        }}
      />
      {id && (
        <PayrollAdjustmentSheet
          key={id}
          id={id}
          includeDeleted={includeDeleted}
          onClose={() => url.setParam('adjustment', null, false)}
          onEdit={setEditor}
        />
      )}
      {editor && (
        <PayrollAdjustmentDialog
          adjustment={editor === 'create' ? undefined : editor}
          onClose={() => setEditor(null)}
          onSaved={(saved) => {
            setEditor(null);
            if (saved.id) url.setParam('adjustment', saved.id, false);
            // The update response can omit the newly selected component name.
            void refreshAdjustments(client, saved.id ? [saved.id] : []);
          }}
        />
      )}
      {batchRows && (
        <PayrollAdjustmentBatchDialog
          rows={batchRows}
          onClose={() => setBatchRows(null)}
          onProcessed={selection.clearSelection}
        />
      )}
    </div>
  );
}
