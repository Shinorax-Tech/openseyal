import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import type { SeyalDomainEntitiesApprovalsApprovalRequestType as RequestType } from '@/api/models';
import type { GridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { getFieldOptions } from '@/schema';
import {
  FilterBar,
  FilterSearch,
  FilterSelect,
  FilterDateRange,
} from '@/components/common/filters';
import { SearchSelect } from '@/components/common/SearchSelect';

const contexts: Record<RequestType, LookupContext> = {
  Leave: LookupContext.LeaveRequestFilter,
  Wfh: LookupContext.WfhRequestFilter,
  AttendanceRegularization: LookupContext.RegularizationFilter,
  ReimbursementClaim: LookupContext.ReimbursementClaimFilter,
  Resignation: LookupContext.ResignationFilter,
};
export function ApprovalInboxFilters({
  state,
  requestType,
  purpose,
  roundStatus,
}: {
  state: GridifyUrlParams;
  requestType?: RequestType;
  purpose?: string;
  roundStatus?: string;
}) {
  const params = state.searchParams;
  const [searchInput, setSearchInput] = useDebouncedUrlSearch();
  const typeOptions = getFieldOptions('Approvals', 'requestType');
  const branch = requestType ? params.get('branch') : null;
  const department = requestType ? params.get('department') : null;
  const lookups = requestType ? createLookupLoaders(contexts[requestType]) : null;
  const dateFrom = params.get('dateFrom');
  const dateTo = params.get('dateTo');
  return (
    <FilterBar>
      <FilterSearch
        value={searchInput}
        onValueChange={setSearchInput}
        placeholder="Search employee or request"
      />
      <FilterSelect
        value={requestType || 'all'}
        options={[{ value: 'all', label: 'All request types' }, ...typeOptions]}
        onValueChange={(value) =>
          state.setParams({ requestType: value, branch: null, department: null })
        }
      />
      <FilterSelect
        value={purpose || 'all'}
        options={[
          { value: 'all', label: 'All purposes' },
          ...getFieldOptions('Approvals', 'purpose'),
        ]}
        onValueChange={(value) => state.setParam('purpose', value)}
      />
      <FilterSelect
        value={roundStatus || 'all'}
        options={[
          { value: 'all', label: 'All round statuses' },
          ...getFieldOptions('Approvals', 'roundStatus'),
        ]}
        onValueChange={(value) => state.setParam('roundStatus', value)}
      />
      <FilterDateRange
        dateFrom={dateFrom}
        dateTo={dateTo}
        onChange={(from, to) => state.setParams({ dateFrom: from, dateTo: to })}
        placeholder="Submitted date"
      />
      {lookups && (
        <>
          <SearchSelect
            key={`branch-${requestType}`}
            value={branch}
            loadOptions={lookups.loadBranchOptions}
            initialOption={branch ? { value: branch, label: 'Selected branch' } : null}
            onValueChange={(value) => state.setParams({ branch: value, department: null })}
            defaultOption={{ value: null, label: 'All branches' }}
            placeholder="All branches"
            triggerClassName="w-44"
          />
          <SearchSelect
            key={`department-${requestType}-${branch}`}
            value={department}
            loadOptions={(search, signal) => lookups.loadDepartmentOptions(search, signal, branch)}
            initialOption={department ? { value: department, label: 'Selected department' } : null}
            onValueChange={(value) => state.setParams({ department: value })}
            defaultOption={{ value: null, label: 'All departments' }}
            placeholder="All departments"
            triggerClassName="w-44"
          />
        </>
      )}
    </FilterBar>
  );
}
