import {
  seyalFeaturesPayrollRunsGetPayrollRunsEndpoint as getRuns,
  useSeyalFeaturesPayrollRunsGetBranchPayrollAllocationsEndpoint as useAllocations,
  useSeyalFeaturesPayrollRunsGetPayrollRunEndpoint as useRun,
} from '@/api/endpoints/payroll-runs/payroll-runs';
import type { SeyalFeaturesPayrollRunsPayrollRunResponse as Run } from '@/api/models';
import {
  FilterBar,
  FilterDateRange,
  FilterSearch,
  FilterSelect,
} from '@/components/common/filters';
import { SearchSelect } from '@/components/common/SearchSelect';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { EarnedTable } from '@/components/leaves/earned/EarnedTable';
import { formatSalaryAmount } from '@/components/salaries/SalaryDetails';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import {
  ConditionalOperator as Operator,
  createResourceQueryBuilder,
  GridifyQueryBuilder,
} from '@/lib/gridify';
import { getEnumLabel, getFieldOptions } from '@/schema';

const typeOptions = [
  { value: 'all', label: 'All component types' },
  ...getFieldOptions('PayrollAdjustments', 'adjustmentType'),
];

function runLabel(run: Run) {
  return (
    [run.branchName, [run.payPeriodStart, run.payPeriodEnd].filter(Boolean).join(' – ')]
      .filter(Boolean)
      .join(' · ') || 'Payroll run'
  );
}

async function loadRunOptions(search: string, signal?: AbortSignal) {
  const builder = createResourceQueryBuilder('PayrollRuns')
    .setPageSize(10)
    .addResourceOrderBy('payPeriodEnd', true);
  if (search) builder.addResourceCondition('branchName', Operator.Contains, search, false);
  const { data } = await getRuns({ ...builder.build(), includeDeleted: false }, undefined, signal);
  return (data ?? []).map((run) => {
    if (!run.id) throw new Error('Could not load payroll run options.');
    return {
      value: run.id,
      label: runLabel(run),
      subLabel: getEnumLabel('PayrollRuns', 'status', run.status ?? ''),
    };
  });
}

export function RunAllocations() {
  const url = useGridifyUrlParams({
    defaultOrderBy: 'segmentEnd desc, id asc',
    searchKey: 'allocationSearch',
  });
  const [search, setSearch] = useDebouncedUrlSearch('allocationSearch');
  const runId = url.getParam('allocationRun');
  const selectedRun = useRun(runId ?? '', {
    query: { enabled: Boolean(runId), retry: false },
  }).data;
  const type = url.getParam('allocationType');
  const from = url.getParam('allocationFrom');
  const to = url.getParam('allocationTo');
  const builder = new GridifyQueryBuilder().setPage(url.page).setPageSize(url.pageSize);
  if (url.search) {
    builder
      .startGroup()
      .addCondition('employeeName', Operator.Contains, url.search, false)
      .or()
      .addCondition('employeeCode', Operator.Contains, url.search, false)
      .or()
      .addCondition('branchName', Operator.Contains, url.search, false)
      .or()
      .addCondition('componentName', Operator.Contains, url.search, false)
      .endGroup();
  }
  if (type && type !== 'all') builder.and(true).addCondition('componentType', Operator.Equal, type);
  if (from) builder.and(true).addCondition('segmentEnd', Operator.GreaterThanOrEqual, from);
  if (to) builder.and(true).addCondition('segmentStart', Operator.LessThanOrEqual, to);
  const query = useAllocations({
    ...builder.build(),
    orderBy: url.orderBy,
    payrollRunId: runId ?? undefined,
  });

  return (
    <>
      <FilterBar>
        <FilterSearch
          value={search}
          onValueChange={setSearch}
          placeholder="Search employees, branches, or components…"
        />
        <SearchSelect
          value={runId}
          onValueChange={(value) => url.setParam('allocationRun', value)}
          loadOptions={loadRunOptions}
          initialOption={
            runId
              ? { value: runId, label: selectedRun ? runLabel(selectedRun) : 'Selected run' }
              : null
          }
          defaultOption={{ value: null, label: 'All payroll runs' }}
          placeholder="All payroll runs"
          searchPlaceholder="Search runs by branch…"
          aria-label="Payroll run"
          triggerClassName="w-64"
        />
        <FilterSelect
          value={type || 'all'}
          options={typeOptions}
          aria-label="Component type"
          placeholder="All component types"
          onValueChange={(value) => url.setParam('allocationType', value)}
        />
        <FilterDateRange
          dateFrom={from}
          dateTo={to}
          placeholder="Segment date"
          onChange={(start, end) => url.setParams({ allocationFrom: start, allocationTo: end })}
        />
      </FilterBar>
      <EarnedTable
        query={query}
        url={url}
        empty="No run allocations found."
        columns={[
          { label: 'Branch', field: 'branchName', render: (row) => row.branchName || '—' },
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
          { label: 'Component', field: 'componentName', render: (row) => row.componentName || '—' },
          {
            label: 'Type',
            field: 'componentType',
            render: (row) =>
              getEnumLabel('PayrollAdjustments', 'adjustmentType', row.componentType ?? '') || '—',
          },
          {
            label: 'Segment start',
            field: 'segmentStart',
            render: (row) => row.segmentStart || '—',
          },
          { label: 'Segment end', field: 'segmentEnd', render: (row) => row.segmentEnd || '—' },
          {
            label: 'Amount',
            field: 'amount',
            render: (row) => formatSalaryAmount(row.amount, row.currency),
          },
        ]}
      />
    </>
  );
}
