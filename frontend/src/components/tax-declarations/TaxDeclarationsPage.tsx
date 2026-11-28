import { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { addDays, isValid, parseISO } from 'date-fns';
import {
  getSeyalFeaturesPayrollTaxDeclarationsGetMyTaxDeclarationsEndpointQueryOptions as myListOptions,
  getSeyalFeaturesPayrollTaxDeclarationsGetTaxDeclarationsEndpointQueryOptions as reviewListOptions,
} from '@/api/endpoints/tax-declarations-poi/tax-declarations-poi';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import type { SeyalFeaturesPayrollTaxDeclarationsTaxDeclarationResponse as Declaration } from '@/api/models';
import {
  FilterBar,
  FilterDateRange,
  FilterSearch,
  FilterSelect,
} from '@/components/common/filters';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { SearchSelect } from '@/components/common/SearchSelect';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { EarnedTable } from '@/components/leaves/earned/EarnedTable';
import { BatchOperationsBar } from '@/components/organization/batch/BatchOperationsBar';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Plus } from '@/components/ui/icons';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { usePageSelection } from '@/hooks/usePageSelection';
import { usePermissions } from '@/hooks/usePermissions';
import { ConditionalOperator as Operator, createResourceQueryBuilder } from '@/lib/gridify';
import { getBatchConstraints, getFieldOptions, getEnumLabel } from '@/schema';
import { refreshDeclarations, useDeclarationReview } from './declarationQueries';
import { TaxDeclarationApprovalDialog } from './TaxDeclarationApprovalDialog';
import { TaxDeclarationDialog } from './TaxDeclarationDialog';
import { TaxDeclarationSheet } from './TaxDeclarationSheet';

const lookups = createLookupLoaders(LookupContext.TaxDeclarationFilter);
const statusOptions = [
  { value: 'all', label: 'All statuses' },
  ...getFieldOptions('InvestmentDeclarations', 'status'),
];
const regimeOptions = [
  { value: 'all', label: 'All regimes' },
  ...getFieldOptions('InvestmentDeclarations', 'taxRegime'),
];
const maxApprove = getBatchConstraints('InvestmentDeclarations')?.MaxApprove;

export function TaxDeclarationsPage({ review = false }: { review?: boolean }) {
  const client = useQueryClient();
  const { profile } = usePermissions();
  const approvalAccess = useDeclarationReview();
  const readOnly = false;
  const url = useGridifyUrlParams({ defaultOrderBy: 'submittedOn desc' });
  const [search, setSearch] = useDebouncedUrlSearch();
  const [editor, setEditor] = useState<Declaration | 'create' | null>(null);
  const [batchRows, setBatchRows] = useState<Declaration[] | null>(null);
  const id = url.getParam('declaration');
  const branchId = review ? url.getParam('branch') : null;
  const departmentId = review ? url.getParam('department') : null;
  const status = url.getParam('status');
  const regime = url.getParam('regime');
  const from = url.getParam('from');
  const to = url.getParam('to');
  const builder = createResourceQueryBuilder('InvestmentDeclarations');
  if (review && url.search.trim()) {
    const value = url.search.trim();
    builder
      .startGroup()
      .addResourceCondition('employeeName', Operator.Contains, value, false)
      .or()
      .addResourceCondition('employeeCode', Operator.Contains, value, false)
      .endGroup();
  }
  if (branchId) builder.and(true).addResourceCondition('branchId', Operator.Equal, branchId);
  if (departmentId)
    builder.and(true).addResourceCondition('departmentId', Operator.Equal, departmentId);
  if (status && status !== 'all')
    builder.and(true).addResourceCondition('status', Operator.Equal, status);
  if (regime && regime !== 'all')
    builder.and(true).addResourceCondition('taxRegime', Operator.Equal, regime);
  const firstDay = from ? parseISO(from) : null;
  const lastDay = to ? parseISO(to) : null;
  if (firstDay && isValid(firstDay))
    builder
      .and(true)
      .addResourceCondition('submittedOn', Operator.GreaterThanOrEqual, firstDay.toISOString());
  if (lastDay && isValid(lastDay))
    builder
      .and(true)
      .addResourceCondition('submittedOn', Operator.LessThan, addDays(lastDay, 1).toISOString());
  const params = {
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy,
    filter: builder.build().filter,
  };
  const query = useQuery(review ? reviewListOptions(params) : myListOptions(params));
  const rows = query.data?.data ?? [];
  const canBatch = review && approvalAccess.canReview;
  const selection = usePageSelection(rows, approvalAccess.canApprove, JSON.stringify(params));
  const branch = rows.find((row) => row.branchId === branchId);
  const department = rows.find((row) => row.departmentId === departmentId);

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={review ? 'Review Tax Declarations' : 'My Tax Declarations'}
        actions={
          !review && (
            <PageHeaderButton mutation onClick={() => setEditor('create')}>
              <Plus /> New declaration
            </PageHeaderButton>
          )
        }
      />
      <FilterBar>
        {review && (
          <>
            <FilterSearch
              value={search}
              onValueChange={setSearch}
              placeholder="Search employees…"
            />
            <SearchSelect
              value={branchId}
              onValueChange={(value) => url.setParams({ branch: value, department: null })}
              loadOptions={lookups.loadBranchOptions}
              initialOption={
                branchId
                  ? { value: branchId, label: branch?.branchName || 'Selected branch' }
                  : null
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
                  ? {
                      value: departmentId,
                      label: department?.departmentName || 'Selected department',
                    }
                  : null
              }
              defaultOption={{ value: null, label: 'All departments' }}
              placeholder="All departments"
              searchPlaceholder="Search departments…"
              triggerClassName="w-44"
            />
          </>
        )}
        <FilterSelect
          value={regime || 'all'}
          options={regimeOptions}
          aria-label="Tax regime"
          placeholder="All regimes"
          onValueChange={(value) => url.setParam('regime', value)}
        />
        <FilterSelect
          value={status || 'all'}
          options={statusOptions}
          aria-label="Declaration status"
          placeholder="All statuses"
          onValueChange={(value) => url.setParam('status', value)}
        />
        <FilterDateRange
          dateFrom={from}
          dateTo={to}
          placeholder="Submission date"
          onChange={(start, end) => url.setParams({ from: start, to: end })}
        />
      </FilterBar>
      <EarnedTable
        query={query}
        url={url}
        empty="No tax declarations found."
        onOpen={(row) => url.setParam('declaration', row.id, false)}
        selection={
          canBatch
            ? {
                header: (
                  <Checkbox
                    checked={selection.allSelected}
                    indeterminate={selection.someSelected}
                    disabled={!selection.hasEligibleRows || Boolean(query.error)}
                    onCheckedChange={selection.selectPage}
                    aria-label="Select all approvable declarations on this page"
                  />
                ),
                render: (row) =>
                  row.id &&
                  approvalAccess.canApprove(row) && (
                    <Checkbox
                      checked={selection.selectedIds.has(row.id)}
                      onCheckedChange={(checked) => selection.toggleRow(row.id!, checked)}
                      aria-label={`Select declaration for ${row.employeeName || 'employee'} · ${row.fiscalYear || ''}`}
                    />
                  ),
              }
            : undefined
        }
        columns={[
          ...(review
            ? [
                {
                  label: 'Employee',
                  field: 'employeeName',
                  render: (row: Declaration) => (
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
                  render: (row: Declaration) => row.employeeCode || '—',
                },
                {
                  label: 'Branch',
                  field: 'branchName',
                  render: (row: Declaration) => row.branchName || '—',
                },
                {
                  label: 'Department',
                  field: 'departmentName',
                  render: (row: Declaration) => row.departmentName || '—',
                },
              ]
            : []),
          { label: 'Fiscal year', field: 'fiscalYear', render: (row) => row.fiscalYear || '—' },
          {
            label: 'Tax regime',
            field: 'taxRegime',
            render: (row) =>
              getEnumLabel('InvestmentDeclarations', 'taxRegime', row.taxRegime ?? '') || '—',
          },
          {
            label: 'Status',
            field: 'status',
            render: (row) =>
              getEnumLabel('InvestmentDeclarations', 'status', row.status ?? '') || '—',
          },
          {
            label: 'Submitted on',
            field: 'submittedOn',
            render: (row) =>
              row.submittedOn ? new Date(row.submittedOn).toLocaleDateString() : '—',
          },
        ]}
      />
      <BatchOperationsBar
        selectedCount={canBatch && !query.error ? selection.selectedRows.length : 0}
        entityNamePlural="declarations"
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
        <TaxDeclarationSheet
          key={id}
          id={id}
          review={review}
          ownerId={review || readOnly ? undefined : profile?.employeeId}
          onClose={() => url.setParam('declaration', null, false)}
          onEdit={setEditor}
        />
      )}
      {editor && !readOnly && (
        <TaxDeclarationDialog
          declaration={editor === 'create' ? undefined : editor}
          onClose={() => setEditor(null)}
          onSaved={(saved) => {
            setEditor(null);
            if (saved.id) url.setParam('declaration', saved.id, false);
            void refreshDeclarations(client);
          }}
        />
      )}
      {batchRows && canBatch && (
        <TaxDeclarationApprovalDialog
          rows={batchRows}
          onClose={() => setBatchRows(null)}
          onProcessed={selection.clearSelection}
        />
      )}
    </div>
  );
}
