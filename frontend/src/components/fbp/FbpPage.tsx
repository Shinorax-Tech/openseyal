import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import {
  getSeyalFeaturesPayrollFbpDeclarationsGetFbpDeclarationsEndpointQueryOptions as reviewOptions,
  getSeyalFeaturesPayrollFbpDeclarationsGetMyFbpDeclarationsEndpointQueryOptions as myOptions,
} from '@/api/endpoints/fbp-declarations/fbp-declarations';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { FilterBar, FilterSearch, FilterSelect } from '@/components/common/filters';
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
import { getBatchConstraints, getFieldOptions } from '@/schema';
import { FbpDecisionDialog } from './FbpDecisionDialog';
import { FbpEditorDialog } from './FbpEditorDialog';
import { FbpSheet } from './FbpSheet';
import { resource, statusLabel, useFbpReview, type Declaration } from './fbpQueries';

const lookups = createLookupLoaders(LookupContext.FbpDeclarationFilter);
const statusOptions = [
  { value: 'all', label: 'All statuses' },
  ...getFieldOptions(resource, 'status'),
];
const maxApprove = getBatchConstraints(resource)?.MaxApprove;

export function FbpPage({ review = false }: { review?: boolean }) {
  const access = useFbpReview();
  const readOnly = false;
  const url = useGridifyUrlParams({ defaultOrderBy: 'fiscalYear desc' });
  const [search, setSearch] = useDebouncedUrlSearch();
  const [yearSearch, setYearSearch] = useDebouncedUrlSearch('year');
  const [editor, setEditor] = useState<Declaration | 'create' | null>(null);
  const [batch, setBatch] = useState<Declaration[] | null>(null);
  const id = url.getParam('declaration');
  const branchId = review ? url.getParam('branch') : null;
  const departmentId = review ? url.getParam('department') : null;
  const status = url.getParam('status');
  const year = url.getParam('year')?.trim();

  const builder = createResourceQueryBuilder(resource);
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
  if (year) builder.and(true).addResourceCondition('fiscalYear', Operator.Contains, year);
  const params = {
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy,
    filter: builder.build().filter,
  };
  const query = useQuery(review ? reviewOptions(params) : myOptions(params));
  const rows = query.data?.data ?? [];
  const selection = usePageSelection(rows, access.canApprove, JSON.stringify(params));
  const canBatch = review && access.canReview;
  const branch = rows.find((row) => row.branchId === branchId);
  const department = rows.find((row) => row.departmentId === departmentId);

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={review ? 'Review FBP Declarations' : 'My FBP Declarations'}
        actions={
          !review &&
          !readOnly && (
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
          value={status || 'all'}
          options={statusOptions}
          aria-label="Declaration status"
          placeholder="All statuses"
          onValueChange={(value) => url.setParam('status', value === 'all' ? null : value)}
        />
        <FilterSearch value={yearSearch} onValueChange={setYearSearch} placeholder="Fiscal year" />
      </FilterBar>
      <EarnedTable
        query={query}
        url={url}
        empty="No FBP declarations found."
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
                  access.canApprove(row) && (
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
          { label: 'Status', field: 'status', render: (row) => statusLabel(row.status) },
          {
            label: 'FBP pool',
            field: 'totalFbpPool',
            render: (row) => formatSalaryAmount(row.totalFbpPool),
          },
          {
            label: 'Declared total',
            field: 'totalAllocated',
            render: (row) => formatSalaryAmount(row.totalAllocated),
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
            onClick={() => setBatch(selection.selectedRows)}
          >
            Approve selected
          </Button>
        }
      />
      {id && (
        <FbpSheet
          key={id}
          id={id}
          review={review}
          onClose={() => url.setParam('declaration', null, false)}
          onEdit={readOnly ? undefined : setEditor}
        />
      )}
      {editor && !readOnly && (
        <FbpEditorDialog
          declaration={editor === 'create' ? undefined : editor}
          onClose={() => setEditor(null)}
          onSaved={(saved) => {
            setEditor(null);
            if (saved.id) url.setParam('declaration', saved.id, false);
          }}
        />
      )}
      {batch && canBatch && (
        <FbpDecisionDialog
          action="batch"
          rows={batch}
          onClose={() => setBatch(null)}
          onProcessed={selection.clearSelection}
        />
      )}
    </div>
  );
}
