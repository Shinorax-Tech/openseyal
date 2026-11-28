import { useEntityInspector } from '@/hooks/useEntityInspector';
import { TableActionButton } from '@/components/common/TableActionButton';

import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { SearchSelect } from '@/components/common/SearchSelect';
import { FilterBar, FilterSearch, IncludeDeletedToggle } from '@/components/common/filters';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { Pencil, RotateCcw, Trash2 } from '@/components/ui/icons';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import type { SeyalFeaturesAttendanceShiftsShiftResponse } from '@/api/models';

const { loadBranchOptions } = createLookupLoaders(LookupContext.ShiftFilter);
interface ShiftsPanelProps {
  shifts: SeyalFeaturesAttendanceShiftsShiftResponse[];
  search: string;
  onSearchChange: (value: string) => void;
  branchId: string;
  includeDeleted: boolean;
  onBranchChange: (value: string | null) => void;
  onIncludeDeletedChange: (checked: boolean) => void;
  sortField: string | null;
  sortDirection: 'asc' | 'desc';
  onSort: (field: string) => void;
  onRestore: (shift: SeyalFeaturesAttendanceShiftsShiftResponse) => void;
  onEdit: (shift: SeyalFeaturesAttendanceShiftsShiftResponse) => void;
  onDelete: (shift: SeyalFeaturesAttendanceShiftsShiftResponse) => void;
  page: number;
  pageSize: number;
  totalCount: number;
  onPageChange: (page: number) => void;
  onPageSizeChange: (size: number) => void;
}

export function ShiftsPanel(props: ShiftsPanelProps) {
  const { inspect, permitted } = useEntityInspector();
  const {
    shifts,
    search,
    onSearchChange,
    branchId,
    includeDeleted,
    onBranchChange,
    onIncludeDeletedChange,
    sortField,
    sortDirection,
    onSort,
    onRestore,
    onEdit,
    onDelete,
    page,
    pageSize,
    totalCount,
    onPageChange,
    onPageSizeChange,
  } = props;
  return (
    <div className="space-y-4">
      <FilterBar
        actions={
          <IncludeDeletedToggle
            id="show-deleted-shifts"
            checked={includeDeleted}
            onCheckedChange={(checked) => onIncludeDeletedChange(checked)}
          />
        }
      >
        <FilterSearch
          placeholder="Search shifts..."
          value={search}
          onValueChange={onSearchChange}
          className="w-56"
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
                    shifts.find((shift) => shift.branchId === branchId)?.branchName ||
                    'Selected branch',
                }
              : null
          }
          placeholder="Filter by branch"
          className="h-9 w-[200px]"
        />
      </FilterBar>
      <div className="overflow-hidden rounded-2xl border border-border bg-card shadow-xs">
        <Table className="w-full text-left text-xs">
          <TableHeader className="border-b border-border text-muted-foreground">
            <TableRow>
              <TableHead className="p-3 font-semibold">
                <SortableTableHead
                  field="name"
                  label="Shift"
                  sortField={sortField}
                  sortDirection={sortDirection}
                  onSort={onSort}
                  className="h-7 px-0 text-xs font-semibold"
                />{' '}
                /{' '}
                <SortableTableHead
                  field="branchName"
                  label="Branch"
                  sortField={sortField}
                  sortDirection={sortDirection}
                  onSort={onSort}
                  className="h-7 px-0 text-xs font-semibold"
                />
              </TableHead>
              <TableHead className="p-3 font-semibold">
                <SortableTableHead
                  field="startTime"
                  label="Start"
                  sortField={sortField}
                  sortDirection={sortDirection}
                  onSort={onSort}
                  className="h-7 px-0 text-xs font-semibold"
                />{' '}
                /{' '}
                <SortableTableHead
                  field="endTime"
                  label="End"
                  sortField={sortField}
                  sortDirection={sortDirection}
                  onSort={onSort}
                  className="h-7 px-0 text-xs font-semibold"
                />
              </TableHead>
              <TableHead className="p-3 font-semibold">Settings</TableHead>
              <TableHead className="p-3 font-semibold">Assigned Staff</TableHead>
              <TableHead className="p-3 text-right font-semibold">Actions</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody className="divide-y divide-border">
            {shifts.length === 0 ? (
              <TableRow>
                <TableCell colSpan={5} className="p-8 text-center text-muted-foreground">
                  No shifts found matching your query.
                </TableCell>
              </TableRow>
            ) : (
              shifts.map((s) => (
                <TableRow
                  onActivate={
                    s.id && permitted('shift') ? () => inspect('shift', s.id!) : undefined
                  }
                  key={s.id}
                  className="hover:bg-secondary/40"
                >
                  <TableCell className="p-3">
                    <div className="font-medium text-foreground">
                      <EntityLink type="shift" id={s.id} label={s.name} />
                    </div>
                    <div className="mt-1 text-[11px] text-muted-foreground">
                      {s.branchId ? (
                        <EntityLink type="branch" id={s.branchId} label={s.branchName} />
                      ) : (
                        'Organization-wide'
                      )}
                    </div>
                  </TableCell>
                  <TableCell className="p-3 font-mono text-foreground">
                    {s.startTime || '09:00:00'} <span className="text-muted-foreground">–</span>{' '}
                    {s.endTime || '18:00:00'}
                  </TableCell>
                  <TableCell className="p-3">
                    <div className="mb-1.5 text-muted-foreground">
                      {s.gracePeriodMinutes ?? 15} min grace
                    </div>
                    <div className="text-[11px] text-muted-foreground">
                      {[
                        s.isFlexibleHours && 'Flexible hours',
                        s.isRemoteAllowed && 'Remote allowed',
                      ]
                        .filter(Boolean)
                        .join(' · ') || 'Standard'}
                    </div>
                  </TableCell>
                  <TableCell className="p-3 font-mono font-medium text-foreground">
                    {s.employeeCount ?? 0} staff
                  </TableCell>
                  <TableCell className="p-3 text-right">
                    {s.deletedAt ? (
                      <div className="flex items-center justify-end gap-1">
                        <span className="mr-1 text-[11px] text-destructive">Inactive</span>
                        <TableActionButton
                          permission="attendance.manage"
                          target={{ branchId: s.branchId, global: !s.branchId }}
                          onClick={() => onRestore(s)}
                          title="Restore shift"
                          label="Restore shift"
                          tone="success"
                        >
                          <RotateCcw aria-hidden="true" />
                        </TableActionButton>
                      </div>
                    ) : (
                      <div className="flex items-center justify-end gap-1">
                        <TableActionButton
                          permission="attendance.manage"
                          target={{ branchId: s.branchId, global: !s.branchId }}
                          title="Edit shift"
                          onClick={() => onEdit(s)}
                          label="Edit shift"
                        >
                          <Pencil aria-hidden="true" />
                        </TableActionButton>
                        <TableActionButton
                          permission="attendance.manage"
                          target={{ branchId: s.branchId, global: !s.branchId }}
                          onClick={() => onDelete(s)}
                          title="Delete shift"
                          label="Delete shift"
                          tone="destructive"
                        >
                          <Trash2 aria-hidden="true" />
                        </TableActionButton>
                      </div>
                    )}
                  </TableCell>
                </TableRow>
              ))
            )}
          </TableBody>
        </Table>

        <GridifyPagination
          page={page}
          pageSize={pageSize}
          totalCount={totalCount}
          onPageChange={onPageChange}
          onPageSizeChange={onPageSizeChange}
          pageSizeOptions={[10, 20, 50, 100]}
          compact
        />
      </div>
    </div>
  );
}
