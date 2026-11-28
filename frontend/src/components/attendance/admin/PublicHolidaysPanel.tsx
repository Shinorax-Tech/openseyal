import { TableActionButton } from '@/components/common/TableActionButton';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { PermissionButton } from '@/components/auth/PermissionButton';
import { SearchSelect } from '@/components/common/SearchSelect';
import { FilterBar, FilterNumberInput, IncludeDeletedToggle } from '@/components/common/filters';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { Calendar, Pencil, RotateCcw, Trash2 } from '@/components/ui/icons';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { getEnumLabel } from '@/schema';
import type { SeyalFeaturesAttendancePublicHolidaysPublicHolidayResponse } from '@/api/models';

interface PublicHolidaysPanelProps {
  holidays: SeyalFeaturesAttendancePublicHolidaysPublicHolidayResponse[];
  includeDeleted: boolean;
  onIncludeDeletedChange: (checked: boolean) => void;
  branchFilter: string;
  onBranchFilterChange: (value: string) => void;
  year: string;
  onYearChange: (value: string) => void;
  viewMode: string;
  loadingDetail: boolean;
  onRestore: (holiday: SeyalFeaturesAttendancePublicHolidaysPublicHolidayResponse) => void;
  onEdit: (holiday: SeyalFeaturesAttendancePublicHolidaysPublicHolidayResponse) => void;
  onDelete: (holiday: SeyalFeaturesAttendancePublicHolidaysPublicHolidayResponse) => void;
}

const { loadBranchOptions } = createLookupLoaders(LookupContext.PublicHolidayFilter);
export function PublicHolidaysPanel(props: PublicHolidaysPanelProps) {
  const {
    holidays,
    includeDeleted,
    onIncludeDeletedChange,
    branchFilter,
    onBranchFilterChange,
    year,
    onYearChange,
    viewMode,
    loadingDetail,
    onRestore,
    onEdit,
    onDelete,
  } = props;
  return (
    <div className="space-y-5">
      <FilterBar
        actions={
          <IncludeDeletedToggle
            id="show-deleted-public-holidays"
            checked={includeDeleted}
            onCheckedChange={(checked) => onIncludeDeletedChange(checked)}
          />
        }
      >
        <div className="flex items-center gap-2">
          <label className="text-xs font-medium text-muted-foreground">Filter Scope:</label>
          <SearchSelect
            value={branchFilter}
            onValueChange={(val) => onBranchFilterChange(val || 'all')}
            defaultOption={{ value: 'all', label: 'All Holidays' }}
            options={[{ value: 'organization', label: 'Organization-Wide Only' }]}
            loadOptions={loadBranchOptions}
            initialOption={
              branchFilter !== 'all' && branchFilter !== 'organization'
                ? {
                    value: branchFilter,
                    label:
                      holidays.find((holiday) => holiday.branchId === branchFilter)?.branchName ||
                      'Selected branch',
                  }
                : null
            }
            placeholder="Filter Scope..."
            className="h-9 w-[210px]"
          />
        </div>

        <FilterNumberInput
          value={year}
          onValueChange={(value) => onYearChange(value)}
          placeholder="Year"
          aria-label="Year"
          className="w-24"
          step="1"
        />
      </FilterBar>

      {holidays.length === 0 ? (
        <div className="rounded-2xl border border-dashed border-border bg-card p-8 text-center text-xs text-muted-foreground">
          No holidays found for the selected scope filter.
        </div>
      ) : viewMode === 'list' ? (
        <div className="overflow-hidden rounded-2xl border border-border bg-card">
          <Table>
            <TableHeader className="">
              <TableRow className="text-[11px] font-semibold tracking-wider text-muted-foreground uppercase">
                <TableHead className="font-semibold">Holiday</TableHead>
                <TableHead className="font-semibold">Date</TableHead>
                <TableHead className="font-semibold">Type</TableHead>
                <TableHead className="font-semibold">Branch</TableHead>
                <TableHead className="font-semibold">Status</TableHead>
                <TableHead className="text-right font-semibold">Actions</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {holidays.map((holiday) => {
                const isDeleted = Boolean(holiday.deletedAt);
                return (
                  <TableRow
                    className="text-xs transition-colors hover:bg-muted/50"
                    key={holiday.id}
                  >
                    <TableCell className="py-3 font-semibold text-foreground">
                      {holiday.name}
                    </TableCell>
                    <TableCell className="py-3 font-mono text-muted-foreground">
                      {holiday.date}
                    </TableCell>
                    <TableCell className="py-3">
                      {getEnumLabel('PublicHolidays', 'type', holiday.type || 'Mandatory')}
                    </TableCell>
                    <TableCell className="py-3">
                      <EntityLink
                        type="branch"
                        id={holiday.branchId}
                        label={holiday.branchName || 'All branches'}
                      />
                    </TableCell>
                    <TableCell className="py-3">
                      {isDeleted ? <span className="text-destructive">Inactive</span> : 'Active'}
                    </TableCell>
                    <TableCell className="space-x-1 py-3 text-right">
                      {isDeleted ? (
                        <TableActionButton
                          permission="public_holidays.manage"
                          onClick={() => onRestore(holiday)}
                          title="Restore holiday"
                          label="Restore holiday"
                          tone="success"
                        >
                          <RotateCcw aria-hidden="true" />
                        </TableActionButton>
                      ) : (
                        <div className="flex justify-end gap-1">
                          <TableActionButton
                            permission="public_holidays.manage"
                            title="Edit holiday"
                            disabled={loadingDetail}
                            onClick={() => {
                              void onEdit(holiday);
                            }}
                            label="Edit holiday"
                          >
                            <Pencil aria-hidden="true" />
                          </TableActionButton>
                          <TableActionButton
                            permission="public_holidays.manage"
                            title="Delete holiday"
                            onClick={() => onDelete(holiday)}
                            label="Delete holiday"
                            tone="destructive"
                          >
                            <Trash2 aria-hidden="true" />
                          </TableActionButton>
                        </div>
                      )}
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
        </div>
      ) : (
        <div className="grid grid-cols-1 gap-4 md:grid-cols-2 lg:grid-cols-3">
          {holidays.map((h) => (
            <div
              key={h.id}
              className="flex flex-col justify-between gap-3 rounded-2xl border border-border bg-card p-4 shadow-xs transition-colors hover:border-border/80"
            >
              <div className="flex items-start justify-between gap-2.5">
                <div className="flex min-w-0 flex-1 items-center gap-3">
                  <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl border border-primary/20 bg-primary-soft text-primary">
                    <Calendar className="h-5 w-5" />
                  </div>
                  <div className="min-w-0 flex-1">
                    <h5
                      className="truncate font-serif text-sm font-semibold text-foreground"
                      title={h.name}
                    >
                      {h.name}
                    </h5>
                    <p className="mt-0.5 font-mono text-xs text-muted-foreground">{h.date}</p>
                  </div>
                </div>

                {h.deletedAt ? (
                  <div className="flex shrink-0 items-center gap-1.5">
                    <span className="text-[11px] text-destructive">Inactive</span>
                    <PermissionButton
                      permission="public_holidays.manage"
                      target={{ branchId: h.branchId, global: !h.branchId }}
                      size="sm"
                      variant="outline"
                      onClick={() => onRestore(h)}
                      className="flex h-7 cursor-pointer items-center gap-1 border-primary/30 text-xs text-primary hover:bg-primary-soft"
                      title="Restore holiday"
                    >
                      <RotateCcw className="h-3 w-3" />
                      Restore
                    </PermissionButton>
                  </div>
                ) : (
                  <div className="flex items-center">
                    <PermissionButton
                      permission="public_holidays.manage"
                      target={{ branchId: h.branchId, global: !h.branchId }}
                      variant="ghost"
                      size="icon"
                      title="Edit holiday"
                      disabled={loadingDetail}
                      onClick={() => {
                        void onEdit(h);
                      }}
                    >
                      <Pencil className="size-3.5" />
                    </PermissionButton>
                    <PermissionButton
                      permission="public_holidays.manage"
                      target={{ branchId: h.branchId, global: !h.branchId }}
                      variant="ghost"
                      size="icon"
                      onClick={() => onDelete(h)}
                      className="-mt-1 -mr-1 h-8 w-8 shrink-0 cursor-pointer rounded-lg text-muted-foreground hover:bg-destructive-soft hover:text-destructive"
                      title="Delete holiday"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                    </PermissionButton>
                  </div>
                )}
              </div>

              <div className="flex flex-wrap items-center gap-2 border-t border-border/60 pt-2.5">
                <span className="text-[11px] font-medium text-foreground">
                  {getEnumLabel('PublicHolidays', 'type', h.type || 'Mandatory')}
                </span>
                <span className="truncate text-[11px] text-muted-foreground">
                  <EntityLink
                    type="branch"
                    id={h.branchId}
                    label={h.branchName ? `(${h.branchName})` : 'All Branches'}
                  />
                </span>
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
