import {
  useSeyalFeaturesPayrollSalariesGetSalariesEndpoint as useSalaries,
  useSeyalFeaturesPayrollSalariesGetSalaryEndpoint as useSalary,
} from '@/api/endpoints/salaries-compensation/salaries-compensation';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { FilterBar, FilterSearch, IncludeDeletedToggle } from '@/components/common/filters';
import { PageHeader } from '@/components/common/PageHeader';
import { SearchSelect } from '@/components/common/SearchSelect';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { EarnedTable } from '@/components/leaves/earned/EarnedTable';
import { Sheet, SheetBody, SheetContent, SheetHeader, SheetTitle } from '@/components/ui/sheet';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';
import { getErrorMessage } from '@/lib/errorUtils';
import { formatSalaryAmount, SalaryDetails } from './SalaryDetails';

const lookups = createLookupLoaders(LookupContext.SalaryFilter);
export function SalariesPage() {
  const url = useGridifyUrlParams({ defaultOrderBy: 'effectiveFrom desc' });
  const [search, setSearch] = useDebouncedUrlSearch();
  const branchId = url.getParam('branch');
  const departmentId = url.getParam('department');
  const salaryId = url.getParam('salary');
  const builder = createResourceQueryBuilder('Salaries');
  if (url.search)
    builder.addResourceCondition('employeeName', ConditionalOperator.Contains, url.search, false);
  if (branchId)
    builder.and(true).addResourceCondition('branchId', ConditionalOperator.Equal, branchId);
  if (departmentId)
    builder.and(true).addResourceCondition('departmentId', ConditionalOperator.Equal, departmentId);
  const query = useSalaries({
    includeDeleted: url.getParam('deleted') === 'true',
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy,
    filter: builder.build().filter,
  });
  const rows = query.data?.data ?? [];
  const branch = rows.find((row) => row.branchId === branchId);
  const department = rows.find((row) => row.departmentId === departmentId);
  return (
    <div className="flex flex-col gap-6">
      <PageHeader title="Salaries" />
      <FilterBar
        actions={
          <IncludeDeletedToggle
            id="salary-deleted"
            checked={url.getParam('deleted') === 'true'}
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
      </FilterBar>
      <EarnedTable
        query={query}
        url={url}
        empty="No salaries found."
        canOpen={(row) => !row.deletedAt}
        onOpen={(row) => {
          if (!row.deletedAt && row.id) url.setParam('salary', row.id, false);
        }}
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
            label: 'Annual CTC',
            field: 'annualCtc',
            render: (row) => formatSalaryAmount(row.annualCtc, row.currency),
          },
          {
            label: 'Effective from',
            field: 'effectiveFrom',
            render: (row) => row.effectiveFrom || '-',
          },
          { label: 'Effective to', field: 'effectiveTo', render: (row) => row.effectiveTo || '-' },
        ]}
      />
      {salaryId && (
        <SalarySheet id={salaryId} onClose={() => url.setParam('salary', null, false)} />
      )}
    </div>
  );
}
function SalarySheet({ id, onClose }: { id: string; onClose: () => void }) {
  const query = useSalary(id, { query: { retry: false } });
  return (
    <Sheet
      open
      onOpenChange={(open) => {
        if (!open) onClose();
      }}
    >
      <SheetContent aria-describedby={undefined}>
        <SheetHeader>
          <SheetTitle>Salary details</SheetTitle>
        </SheetHeader>
        <SheetBody>
          {query.isPending ? (
            <p className="text-sm text-muted-foreground">Loading salary…</p>
          ) : query.isError ? (
            <p role="alert" className="text-sm text-destructive">
              {getErrorMessage(query.error, 'Could not load salary.')}
            </p>
          ) : (
            query.data && <SalaryDetails salary={query.data} />
          )}
        </SheetBody>
      </SheetContent>
    </Sheet>
  );
}
