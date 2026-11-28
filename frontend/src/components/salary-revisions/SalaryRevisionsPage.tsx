import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  getSeyalFeaturesPayrollSalaryRevisionsGetSalaryRevisionEndpointQueryKey as detailKey,
  useSeyalFeaturesPayrollSalaryRevisionsGetSalaryRevisionsEndpoint as useRevisions,
} from '@/api/endpoints/salary-revisions/salary-revisions';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import type { SeyalFeaturesPayrollSalaryRevisionsSalaryRevisionResponse as Revision } from '@/api/models';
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
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Plus } from '@/components/ui/icons';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { usePageSelection } from '@/hooks/usePageSelection';
import { ConditionalOperator as Operator, createResourceQueryBuilder } from '@/lib/gridify';
import { getBatchConstraints, getEnumLabel, getFieldOptions } from '@/schema';
import { refreshRevisions, useRevisionAccess } from './revisionAccess';
import { SalaryRevisionBatchDialog } from './SalaryRevisionBatchDialog';
import { SalaryRevisionDialog } from './SalaryRevisionDialog';
import { SalaryRevisionSheet } from './SalaryRevisionSheet';

const lookups = createLookupLoaders(LookupContext.SalaryRevisionFilter);
const statusOptions = [
  { value: 'all', label: 'All statuses' },
  ...getFieldOptions('SalaryRevisions', 'revisionStatus'),
];
const maxApprove = getBatchConstraints('SalaryRevisions')?.MaxApprove;

export function SalaryRevisionsPage() {
  const client = useQueryClient();
  const access = useRevisionAccess();
  const url = useGridifyUrlParams({ defaultOrderBy: 'effectiveFrom desc' });
  const [search, setSearch] = useDebouncedUrlSearch();
  const [editor, setEditor] = useState<Revision | 'create' | null>(null);
  const [batchRows, setBatchRows] = useState<Revision[] | null>(null);
  const id = url.getParam('revision');
  const branchId = url.getParam('branch');
  const departmentId = url.getParam('department');
  const status = url.getParam('status');
  const from = url.getParam('from');
  const to = url.getParam('to');
  const includeDeleted = url.getParam('deleted') === 'true';
  const builder = createResourceQueryBuilder('SalaryRevisions');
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
  if (status) builder.and(true).addResourceCondition('revisionStatus', Operator.Equal, status);
  if (from)
    builder.and(true).addResourceCondition('effectiveFrom', Operator.GreaterThanOrEqual, from);
  if (to) builder.and(true).addResourceCondition('effectiveFrom', Operator.LessThanOrEqual, to);
  const params = {
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy,
    filter: builder.build().filter,
    includeDeleted,
  };
  const query = useRevisions(params);
  const rows = query.data?.data ?? [];
  const selection = usePageSelection(rows, access.canApprove, JSON.stringify(params));
  const branch = rows.find((row) => row.branchId === branchId);
  const department = rows.find((row) => row.departmentId === departmentId);

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Salary Revisions"
        actions={
          access.canCreate && (
            <PageHeaderButton permission="payroll.manage" onClick={() => setEditor('create')}>
              <Plus /> New revision
            </PageHeaderButton>
          )
        }
      />
      <FilterBar
        actions={
          <IncludeDeletedToggle
            id="salary-revisions-deleted"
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
          onValueChange={(value) => url.setParam('status', value)}
          options={statusOptions}
          aria-label="Revision status"
          placeholder="All statuses"
        />
        <FilterDateRange
          dateFrom={from}
          dateTo={to}
          placeholder="Effective date"
          onChange={(dateFrom, dateTo) => url.setParams({ from: dateFrom, to: dateTo })}
        />
      </FilterBar>
      <EarnedTable
        query={query}
        url={url}
        empty="No salary revisions found."
        onOpen={(row) => url.setParam('revision', row.id, false)}
        selection={
          access.canReview
            ? {
                header: (
                  <Checkbox
                    checked={selection.allSelected}
                    indeterminate={selection.someSelected}
                    disabled={!selection.hasEligibleRows || Boolean(query.error)}
                    onCheckedChange={selection.selectPage}
                    aria-label="Select all approvable revisions on this page"
                  />
                ),
                render: (row) =>
                  row.id && access.canApprove(row) ? (
                    <Checkbox
                      checked={selection.selectedIds.has(row.id)}
                      onCheckedChange={(checked) => selection.toggleRow(row.id!, checked)}
                      aria-label={`Select revision for ${row.employeeName || row.employeeCode || 'employee'} effective ${row.effectiveFrom || 'on the listed date'}`}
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
            render: (row) => row.employeeCode || '-',
          },
          { label: 'Branch', field: 'branchName', render: (row) => row.branchName || '-' },
          {
            label: 'Department',
            field: 'departmentName',
            render: (row) => row.departmentName || '-',
          },
          {
            label: 'Status',
            field: 'revisionStatus',
            render: (row) =>
              getEnumLabel('SalaryRevisions', 'revisionStatus', row.revisionStatus ?? '') || '-',
          },
          {
            label: 'Effective from',
            field: 'effectiveFrom',
            render: (row) => row.effectiveFrom || '-',
          },
          {
            label: 'Arrears payout month',
            field: 'payoutMonth',
            render: (row) => row.payoutMonth?.slice(0, 7) || '-',
          },
          {
            label: 'Previous CTC',
            field: 'previousCtc',
            render: (row) => formatSalaryAmount(row.previousCtc),
          },
          {
            label: 'Revised CTC',
            field: 'revisedCtc',
            render: (row) => formatSalaryAmount(row.revisedCtc),
          },
          {
            label: 'Change (%)',
            field: 'changeInPercentage',
            render: (row) => (row.changeInPercentage == null ? '-' : `${row.changeInPercentage}%`),
          },
        ]}
      />
      <BatchOperationsBar
        selectedCount={query.error ? 0 : selection.selectedRows.length}
        entityNamePlural="revisions"
        onClearSelection={selection.clearSelection}
        customActions={
          <Button
            size="xs"
            disabled={maxApprove != null && selection.selectedRows.length > maxApprove}
            onClick={() => setBatchRows(selection.selectedRows)}
          >
            Approve selected
          </Button>
        }
      />
      {id && (
        <SalaryRevisionSheet
          key={id}
          id={id}
          includeDeleted={includeDeleted}
          onClose={() => url.setParam('revision', null, false)}
          onEdit={setEditor}
        />
      )}
      {editor && (
        <SalaryRevisionDialog
          revision={editor === 'create' ? undefined : editor}
          onClose={() => setEditor(null)}
          onSaved={(saved) => {
            setEditor(null);
            if (saved.id) {
              client.setQueryData(detailKey(saved.id, { includeDeleted }), saved);
              url.setParam('revision', saved.id, false);
            }
            void refreshRevisions(client, saved.id ? [saved.id] : []);
          }}
        />
      )}
      {batchRows && (
        <SalaryRevisionBatchDialog
          rows={batchRows}
          onClose={() => setBatchRows(null)}
          onProcessed={selection.clearSelection}
        />
      )}
    </div>
  );
}
