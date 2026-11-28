import { useEffect, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import {
  getSeyalFeaturesPayrollReimbursementClaimsGetMyReimbursementClaimsEndpointQueryOptions as myClaimsOptions,
  getSeyalFeaturesPayrollReimbursementClaimsGetReimbursementClaimsEndpointQueryOptions as teamClaimsOptions,
} from '@/api/endpoints/reimbursement-claims/reimbursement-claims';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import {
  SeyalDomainEnumsRequestStatus as Status,
  type SeyalFeaturesPayrollReimbursementClaimsReimbursementClaimResponse as Claim,
} from '@/api/models';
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
import { formatSalaryAmount } from '@/components/salaries/SalaryDetails';
import { Badge } from '@/components/ui/badge';
import { Plus } from '@/components/ui/icons';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { usePermissions } from '@/hooks/usePermissions';
import { ConditionalOperator as Operator, createResourceQueryBuilder } from '@/lib/gridify';
import { getEnumLabel, getFieldOptions } from '@/schema';
import { ReimbursementClaimDialog } from './ReimbursementClaimDialog';
import { ReimbursementClaimSheet } from './ReimbursementClaimSheet';

const lookups = createLookupLoaders(LookupContext.ReimbursementClaimFilter);
const statuses = [
  { value: 'all', label: 'All statuses' },
  ...getFieldOptions('ReimbursementClaims', 'status'),
];

export function ReimbursementClaimsPage({ team = false }: { team?: boolean }) {
  const { profile } = usePermissions();
  const employeeId = profile?.employeeId;
  const readOnly = false;
  const [editor, setEditor] = useState<Claim | 'create' | null>(null);
  const url = useGridifyUrlParams({
    defaultPageSize: 20,
    allowedPageSizes: [10, 20, 50, 100],
    defaultOrderBy: 'claimDate desc',
  });
  const [search, setSearch] = useDebouncedUrlSearch();
  const id = url.getParam('claim');
  const branchId = url.getParam('branch');
  const departmentId = url.getParam('department');
  const status = url.getParam('status');
  const from = url.getParam('dateFrom');
  const to = url.getParam('dateTo');
  const builder = createResourceQueryBuilder('ReimbursementClaims');
  if (url.search.trim()) {
    const value = url.search.trim();
    builder
      .startGroup()
      .addResourceCondition('employeeName', Operator.Contains, value, false)
      .or()
      .addResourceCondition('employeeCode', Operator.Contains, value, false)
      .or()
      .addResourceCondition('claimNumber', Operator.Contains, value, false)
      .or()
      .addResourceCondition('reimbursementComponentName', Operator.Contains, value, false)
      .or()
      .addResourceCondition('description', Operator.Contains, value, false)
      .endGroup();
  }
  if (team && employeeId)
    builder.and(true).addResourceCondition('employeeId', Operator.NotEqual, employeeId);
  if (branchId) builder.and(true).addResourceCondition('branchId', Operator.Equal, branchId);
  if (departmentId)
    builder.and(true).addResourceCondition('departmentId', Operator.Equal, departmentId);
  if (status && status !== 'all')
    builder.and(true).addResourceCondition('status', Operator.Equal, status);
  if (from) builder.and(true).addResourceCondition('claimDate', Operator.GreaterThanOrEqual, from);
  if (to) builder.and(true).addResourceCondition('claimDate', Operator.LessThanOrEqual, to);
  const params = {
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy,
    filter: builder.build().filter,
  };
  const claims = useQuery(
    team
      ? teamClaimsOptions(
          { ...params, actionableOnly: false },
          { query: { enabled: Boolean(employeeId) } },
        )
      : myClaimsOptions(params),
  );
  const rows = claims.data?.data ?? [];
  const count = claims.data?.count;
  const { page, pageSize, setPage } = url;
  useEffect(() => {
    if (count == null) return;
    const lastPage = Math.max(1, Math.ceil(count / pageSize));
    if (page > lastPage) setPage(lastPage);
  }, [count, page, pageSize, setPage]);
  const branch = rows.find((row) => row.branchId === branchId);
  const department = rows.find((row) => row.departmentId === departmentId);

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={team ? 'Team Claims' : 'My Reimbursements'}
        actions={
          !team && (
            <PageHeaderButton mutation onClick={() => setEditor('create')}>
              <Plus /> Submit claim
            </PageHeaderButton>
          )
        }
      />
      <FilterBar>
        <FilterSearch value={search} onValueChange={setSearch} placeholder="Search claims…" />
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
          options={statuses}
          aria-label="Claim status"
          placeholder="All statuses"
          onValueChange={(value) => url.setParam('status', value)}
        />
        <FilterDateRange
          dateFrom={from}
          dateTo={to}
          placeholder="Claim date"
          onChange={(dateFrom, dateTo) => url.setParams({ dateFrom, dateTo })}
        />
      </FilterBar>
      <EarnedTable
        query={claims}
        url={url}
        empty={team ? 'No team claims found.' : 'No claims found.'}
        onOpen={(claim) => url.setParam('claim', claim.id, false)}
        columns={[
          {
            label: 'Claim number',
            field: 'claimNumber',
            render: (claim) => claim.claimNumber || '—',
          },
          ...(team
            ? [
                {
                  label: 'Employee',
                  field: 'employeeName',
                  render: (claim: Claim) => (
                    <EntityLink
                      type="employee"
                      id={claim.employeeId}
                      label={claim.employeeName || 'Employee'}
                    />
                  ),
                },
              ]
            : []),
          {
            label: 'Reimbursement type',
            field: 'reimbursementComponentName',
            render: (claim) => claim.reimbursementComponentName || '—',
          },
          { label: 'Date', field: 'claimDate', render: (claim) => claim.claimDate || '—' },
          {
            label: 'Claimed amount',
            field: 'claimedAmount',
            render: (claim) => formatSalaryAmount(claim.claimedAmount, claim.currency),
          },
          {
            label: 'Approved amount',
            field: 'approvedAmount',
            render: (claim) =>
              claim.status === Status.Approved
                ? formatSalaryAmount(claim.approvedAmount, claim.currency)
                : '—',
          },
          {
            label: 'Status',
            field: 'status',
            render: (claim) => (
              <Badge variant="secondary">
                {getEnumLabel('ReimbursementClaims', 'status', claim.status ?? '') || '—'}
              </Badge>
            ),
          },
        ]}
      />
      {id && (
        <ReimbursementClaimSheet
          key={id}
          id={id}
          ownerId={team || readOnly ? undefined : employeeId}
          onClose={() => url.setParam('claim', null, false)}
          onEdit={setEditor}
        />
      )}
      {editor && !readOnly && (
        <ReimbursementClaimDialog
          claim={editor === 'create' ? undefined : editor}
          onClose={() => setEditor(null)}
          onSaved={() => setEditor(null)}
        />
      )}
    </div>
  );
}
