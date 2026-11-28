import { PermissionButton } from '@/components/auth/PermissionButton';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { SearchSelect } from '@/components/common/SearchSelect';
import { FilterBar, FilterSearch, IncludeDeletedToggle } from '@/components/common/filters';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { BatchOperationsBar } from '@/components/organization/batch/BatchOperationsBar';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { Checkbox } from '@/components/ui/checkbox';
import { RotateCcw, Trash2 } from '@/components/ui/icons';
import type { SeyalFeaturesAttendanceWorkWeekProfilesWorkWeekProfileResponse } from '@/api/models';

interface WorkWeekSelection {
  allSelected: boolean;
  someSelected: boolean;
  hasEligibleRows: boolean;
  selectPage: (selected: boolean) => void;
  toggleRow: (id: string, selected: boolean) => void;
  clearSelection: () => void;
}
interface WorkWeeksPanelProps {
  profiles: SeyalFeaturesAttendanceWorkWeekProfilesWorkWeekProfileResponse[];
  count: number;
  includeDeleted: boolean;
  onIncludeDeletedChange: (checked: boolean) => void;
  search: string;
  onSearchChange: (value: string) => void;
  branchId: string;
  onBranchChange: (value: string | null) => void;
  selection: WorkWeekSelection;
  selectedIds: Set<string>;
  onRestore: (profile: SeyalFeaturesAttendanceWorkWeekProfilesWorkWeekProfileResponse) => void;
  onDeleteProfile: (
    profile: SeyalFeaturesAttendanceWorkWeekProfilesWorkWeekProfileResponse,
  ) => void;
  page: number;
  pageSize: number;
  onPageChange: (page: number) => void;
  onPageSizeChange: (size: number) => void;
  batchDeleteOpen: boolean;
  onBatchDeleteOpenChange: (open: boolean) => void;
  batchDeletePending: boolean;
  onBatchDelete: () => Promise<void>;
}
const { loadBranchOptions } = createLookupLoaders(LookupContext.WorkWeekProfileFilter);
export function WorkWeeksPanel(props: WorkWeeksPanelProps) {
  const {
    profiles,
    count,
    includeDeleted,
    onIncludeDeletedChange,
    search,
    onSearchChange,
    branchId,
    onBranchChange,
    selection,
    selectedIds,
    onRestore,
    onDeleteProfile,
    page,
    pageSize,
    onPageChange,
    onPageSizeChange,
    batchDeleteOpen,
    onBatchDeleteOpenChange,
    batchDeletePending,
    onBatchDelete,
  } = props;
  return (
    <div className="space-y-4">
      <FilterBar
        actions={
          <IncludeDeletedToggle
            id="show-deleted-work-weeks"
            checked={includeDeleted}
            onCheckedChange={(checked) => onIncludeDeletedChange(checked)}
          />
        }
      >
        <FilterSearch
          placeholder="Search profiles..."
          value={search}
          onValueChange={onSearchChange}
        />
        <SearchSelect
          value={branchId}
          onValueChange={onBranchChange}
          defaultOption={{ value: 'all', label: 'All branches' }}
          loadOptions={loadBranchOptions}
          initialOption={
            branchId !== 'all'
              ? {
                  value: branchId,
                  label:
                    profiles.find((profile) => profile.branchId === branchId)?.branchName ||
                    'Selected branch',
                }
              : null
          }
          placeholder="Filter by branch"
          className="h-8 w-50"
        />
      </FilterBar>
      {/* Existing profiles */}
      <div className="space-y-3">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="flex items-center gap-3">
            <h4 className="text-xs font-semibold tracking-wider text-muted-foreground uppercase">
              Configured Profiles ({count})
            </h4>
            <Checkbox
              aria-label="Select eligible profiles on this page"
              checked={selection.allSelected}
              indeterminate={selection.someSelected}
              disabled={!selection.hasEligibleRows}
              onCheckedChange={(checked) => selection.selectPage(checked === true)}
            />
          </div>
        </div>

        {profiles.length === 0 ? (
          <div className="rounded-2xl border border-dashed border-border bg-card p-8 text-center text-xs text-muted-foreground">
            No work week profiles found matching your query.
          </div>
        ) : (
          <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
            {profiles.map((p) => (
              <div
                key={p.id}
                className="flex items-center justify-between gap-3 rounded-xl border border-border bg-card p-3 transition-colors hover:bg-secondary/30"
              >
                <Checkbox
                  checked={Boolean(p.id && selectedIds.has(p.id))}
                  disabled={!p.id || Boolean(p.deletedAt) || !p.concurrencyToken}
                  onCheckedChange={(checked) => p.id && selection.toggleRow(p.id, checked === true)}
                  aria-label={`Select ${p.name || 'work-week profile'}`}
                />
                <div className="min-w-0 flex-1 text-left">
                  <h5 className="truncate text-sm font-medium text-foreground">
                    <EntityLink type="workWeekProfile" id={p.id} label={p.name} />
                  </h5>
                  <p className="mt-0.5 truncate text-xs text-muted-foreground">
                    <EntityLink
                      type="branch"
                      id={p.branchId}
                      label={p.branchId ? p.branchName || '-' : 'Organization-wide'}
                    />
                    {p.description ? ` · ${p.description}` : ''}
                    {p.deletedAt ? ' · Inactive' : ''}
                  </p>
                </div>

                {p.deletedAt ? (
                  <PermissionButton
                    permission="attendance.manage"
                    target={{ branchId: p.branchId, global: !p.branchId }}
                    size="sm"
                    variant="outline"
                    onClick={() => onRestore(p)}
                    className="flex h-7 cursor-pointer items-center gap-1 border-primary/30 text-xs text-primary hover:bg-primary-soft"
                    title="Restore profile"
                  >
                    <RotateCcw className="h-3 w-3" />
                    Restore
                  </PermissionButton>
                ) : (
                  <div className="flex items-center">
                    <PermissionButton
                      permission="attendance.manage"
                      target={{ branchId: p.branchId, global: !p.branchId }}
                      variant="ghost"
                      size="icon"
                      onClick={() => onDeleteProfile(p)}
                      className="h-8 w-8 cursor-pointer text-muted-foreground hover:text-destructive"
                      title="Delete profile"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                    </PermissionButton>
                  </div>
                )}
              </div>
            ))}
          </div>
        )}

        <GridifyPagination
          page={page}
          pageSize={pageSize}
          totalCount={count}
          onPageChange={onPageChange}
          onPageSizeChange={onPageSizeChange}
          pageSizeOptions={[10, 20, 50, 100]}
          compact
        />
      </div>

      <BatchOperationsBar
        selectedCount={selectedIds.size}
        entityNamePlural="profiles"
        onClearSelection={selection.clearSelection}
        onOpenBatchDelete={() => onBatchDeleteOpenChange(true)}
      />

      <ConfirmDialog
        open={batchDeleteOpen}
        onOpenChange={onBatchDeleteOpenChange}
        title="Delete selected profiles"
        description={
          <>
            Delete {selectedIds.size} selected profile
            {selectedIds.size === 1 ? '' : 's'}? Profiles assigned to branches or employees will
            remain available.
          </>
        }
        confirmLabel="Delete selected"
        isLoading={batchDeletePending}
        onConfirm={onBatchDelete}
      />
    </div>
  );
}
