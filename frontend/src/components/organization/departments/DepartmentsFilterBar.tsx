import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { SearchSelect } from '@/components/common/SearchSelect';
import { FilterBar, FilterSearch, IncludeDeletedToggle } from '@/components/common/filters';
import { Building2 } from '@/components/ui/icons';

const { loadBranchOptions } = createLookupLoaders(LookupContext.DepartmentFilter);

interface DepartmentsFilterBarProps {
  includeDeleted: boolean;
  onIncludeDeletedChange: (checked: boolean) => void;
  search: string;
  onSearchChange: (value: string) => void;
  branchId: string | null;
  onBranchChange: (value: string | null) => void;
}

export function DepartmentsFilterBar(props: DepartmentsFilterBarProps) {
  const {
    includeDeleted,
    onIncludeDeletedChange,
    search,
    onSearchChange,
    branchId,
    onBranchChange,
  } = props;
  return (
    <FilterBar
      actions={
        <IncludeDeletedToggle
          id="show-deleted-departments"
          checked={includeDeleted}
          onCheckedChange={onIncludeDeletedChange}
        />
      }
    >
      <FilterSearch
        placeholder="Search departments..."
        value={search}
        onValueChange={onSearchChange}
      />
      <div className="w-[190px]">
        <SearchSelect
          value={branchId}
          onValueChange={onBranchChange}
          loadOptions={loadBranchOptions}
          placeholder="All Branches"
          defaultOption={{ value: null, label: 'All Branches' }}
          searchPlaceholder="Search branch..."
          emptyText="No branch found."
          icon={Building2}
          triggerClassName="w-44 text-xs"
        />
      </div>
    </FilterBar>
  );
}
