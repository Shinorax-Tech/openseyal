import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import { TableActionButton } from '@/components/common/TableActionButton';
import { getErrorStatus } from '@/lib/errorUtils';
import { usePermissions } from '@/hooks/usePermissions';
import { PermissionButton } from '@/components/auth/PermissionButton';
import { ProfileAvatar } from '@/components/ui/avatar';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import React, { useState, useMemo, useEffect } from 'react';
import {
  Building2,
  Plus,
  Globe,
  Coins,
  Calendar,
  Users,
  MoreVertical,
  ShieldCheck,
  MapPin,
  Bell,
  Trash2,
  RotateCcw,
  Pencil,
  LayoutGrid,
  List,
  Loader2,
  Layers,
  Network,
} from '@/components/ui/icons';
import { useQueryClient } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import {
  useSeyalFeaturesCoreHRBranchesGetBranchesEndpoint,
  useSeyalFeaturesCoreHRBranchesDeleteBranchEndpoint,
  useSeyalFeaturesCoreHRBranchesRestoreBranchEndpoint,
  useSeyalFeaturesCoreHRBranchesUpdateBranchEndpoint,
  getSeyalFeaturesCoreHRBranchesGetBranchesEndpointQueryKey,
} from '@/api/endpoints/core-hr/core-hr';
import { SeyalFeaturesCoreHRBranchesBranchResponse } from '@/api/models';
import { Card, CardContent } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { FilterBar, FilterSearch, IncludeDeletedToggle } from '@/components/common/filters';
import { Badge } from '@/components/ui/badge';
import {
  DropdownMenu,
  DropdownMenuTrigger,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
} from '@/components/ui/dropdown-menu';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { BranchDialog } from './BranchDialog';
import { BranchAddressModal } from './BranchAddressModal';
import { BranchNotificationOverridesDialog } from './BranchNotificationOverridesDialog';
import { EmployeeReassignDialog } from '../reassign/EmployeeReassignDialog';
import { getTimezoneDisplay } from '@/lib/timezone';
import { evaluateCodePatternPreview } from '@/lib/employeeCodePattern';
import { setConcurrencyToken } from '@/api/axios-client';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { useDebounce } from '@/hooks/useDebounce';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { ViewModeToggle } from '@/components/common/ViewModeToggle';
import { PageHeaderActions } from '@/components/common/PageHeaderActions';
import { useAppStore } from '@/store';

interface BranchesTabProps {
  onNavigateToEmployees?: (branchId: string) => void;
}

export const BranchesTab: React.FC<BranchesTabProps> = ({ onNavigateToEmployees }) => {
  const { inspect, permitted } = useEntityInspector();
  const queryClient = useQueryClient();
  const { check } = usePermissions();
  const navigate = useNavigate();

  const createBranch = () => {
    if (!check('organization.manage', { global: true }).allowed) return;
    setEditingBranch(null);
    setSheetOpen(true);
  };

  // Search & Filter State
  const {
    page,
    pageSize,
    search: searchQuery,
    setSearch,
    setPage,
    setPageSize,
  } = useGridifyUrlParams({ defaultPageSize: 20, allowedPageSizes: [10, 20, 50, 100] });
  const [searchInput, setSearchInput] = useState(searchQuery);
  const debouncedSearch = useDebounce(searchInput, 300);
  useEffect(() => setSearchInput(searchQuery), [searchQuery]);
  useEffect(() => {
    if (debouncedSearch === searchInput && debouncedSearch !== searchQuery)
      setSearch(debouncedSearch);
  }, [debouncedSearch, searchInput, searchQuery, setSearch]);
  const [includeDeleted, setIncludeDeleted] = useState(false);
  const viewMode = useAppStore((state) => state.viewModes['organization.branches'] ?? 'list');
  const setViewMode = useAppStore((state) => state.setViewMode);

  // Dialog & Drawer States
  const [sheetOpen, setSheetOpen] = useState(false);
  const [editingBranch, setEditingBranch] =
    useState<SeyalFeaturesCoreHRBranchesBranchResponse | null>(null);

  const [addressModalOpen, setAddressModalOpen] = useState(false);
  const [addressBranch, setAddressBranch] =
    useState<SeyalFeaturesCoreHRBranchesBranchResponse | null>(null);

  const [overridesDrawerOpen, setOverridesDrawerOpen] = useState(false);
  const [overridesBranch, setOverridesBranch] =
    useState<SeyalFeaturesCoreHRBranchesBranchResponse | null>(null);

  const [reassignDrawerOpen, setReassignDrawerOpen] = useState(false);
  const [reassignBranch, setReassignBranch] =
    useState<SeyalFeaturesCoreHRBranchesBranchResponse | null>(null);

  // Deletion / HQ Alert Guard State
  const [deleteTarget, setDeleteTarget] =
    useState<SeyalFeaturesCoreHRBranchesBranchResponse | null>(null);
  const [deleteError, setDeleteError] = useState<string | null>(null);
  const [hqSwitchTarget, setHqSwitchTarget] =
    useState<SeyalFeaturesCoreHRBranchesBranchResponse | null>(null);

  // Queries
  const branchesFilter = useMemo(() => {
    if (!searchQuery.trim()) return undefined;
    return createResourceQueryBuilder('Branches')
      .startGroup()
      .addResourceCondition('name', ConditionalOperator.Contains, searchQuery.trim(), false)
      .or()
      .addResourceCondition('code', ConditionalOperator.Contains, searchQuery.trim(), false)
      .endGroup()
      .build().filter;
  }, [searchQuery]);
  const { data: branchesData, isLoading } = useSeyalFeaturesCoreHRBranchesGetBranchesEndpoint({
    page,
    pageSize,
    filter: branchesFilter,
    orderBy: 'name asc',
    includeDeleted,
  });

  const branches = useMemo<SeyalFeaturesCoreHRBranchesBranchResponse[]>(
    () => branchesData?.data ?? [],
    [branchesData],
  );

  // Mutations
  const deleteMutation = useSeyalFeaturesCoreHRBranchesDeleteBranchEndpoint();
  const restoreMutation = useSeyalFeaturesCoreHRBranchesRestoreBranchEndpoint();
  const updateMutation = useSeyalFeaturesCoreHRBranchesUpdateBranchEndpoint();

  const currentHqBranch = useMemo(
    () => branches.find((b) => b.isHq && !b.address?.concurrencyToken?.includes('deleted')),
    [branches],
  );

  const filteredBranches = branches;

  const refreshBranches = async () => {
    await queryClient.invalidateQueries({
      queryKey: getSeyalFeaturesCoreHRBranchesGetBranchesEndpointQueryKey(),
    });
  };

  const handleInitiateDelete = (branch: SeyalFeaturesCoreHRBranchesBranchResponse) => {
    if (!check('organization.manage', { branchId: branch.id }).allowed) return;
    setDeleteError(null);

    const activeBranches = branches.filter((b) => b.id !== branch.id);
    if (branch.isHq && activeBranches.length > 0) {
      setDeleteError(
        'The Headquarters (HQ) branch cannot be deleted while secondary branches exist. Please promote another branch to HQ first.',
      );
      setDeleteTarget(branch);
      return;
    }

    setDeleteTarget(branch);
  };

  const handleConfirmDelete = async () => {
    if (!deleteTarget?.id) return false;
    if (deleteTarget.concurrencyToken) {
      setConcurrencyToken(deleteTarget.id, deleteTarget.concurrencyToken);
    }
    try {
      await deleteMutation.mutateAsync({ id: deleteTarget.id });
      await refreshBranches();
      setDeleteTarget(null);
      toast.add({ title: 'Success', description: 'Branch deleted successfully.', type: 'success' });
    } catch (err: unknown) {
      const detail = getErrorMessage(err, '');
      if (getErrorStatus(err) === 409) {
        setDeleteError(
          detail ||
            'Cannot delete branch: Active employees, departments, or designations are currently assigned to this office. Please reassign or delete them first.',
        );
      } else {
        setDeleteError(detail || 'Failed to delete branch.');
      }
      return false;
    }
  };

  const handleRestore = async (branch: SeyalFeaturesCoreHRBranchesBranchResponse) => {
    if (!check('organization.manage', { branchId: branch.id }).allowed) return;
    if (!branch.id) return;
    if (branch.concurrencyToken) {
      setConcurrencyToken(branch.id, branch.concurrencyToken);
    }
    try {
      await restoreMutation.mutateAsync({ id: branch.id });
      await refreshBranches();
      toast.add({
        title: 'Success',
        description: 'Branch restored successfully.',
        type: 'success',
      });
    } catch (err: unknown) {
      toast.add({
        title: 'Restore failed',
        description: getErrorMessage(err, 'Failed to restore branch.'),
        type: 'error',
      });
    }
  };

  const handleConfirmPromoteHq = async () => {
    if (!hqSwitchTarget?.id) return false;
    if (hqSwitchTarget.concurrencyToken) {
      setConcurrencyToken(hqSwitchTarget.id, hqSwitchTarget.concurrencyToken);
    }
    try {
      await updateMutation.mutateAsync({
        id: hqSwitchTarget.id,
        data: {
          name: hqSwitchTarget.name || '',
          code: hqSwitchTarget.code || '',
          isHq: true,
          timezone: hqSwitchTarget.timezone,
          currency: hqSwitchTarget.currency,
          employeeCodePattern: hqSwitchTarget.employeeCodePattern,
          workWeekProfileId: hqSwitchTarget.workWeekProfileId,
        },
      });
      await refreshBranches();
      setHqSwitchTarget(null);
      toast.add({ title: 'Success', description: 'Headquarters branch updated.', type: 'success' });
    } catch (err: unknown) {
      toast.add({
        title: 'Update failed',
        description: getErrorMessage(err, 'Failed to switch headquarters.'),
        type: 'error',
      });
      return false;
    }
  };

  return (
    <div className="space-y-6">
      <PageHeaderActions>
        <>
          <ViewModeToggle
            value={viewMode}
            onChange={(mode) => setViewMode('organization.branches', mode)}
            options={[
              { value: 'list', label: 'List', icon: List },
              { value: 'cards', label: 'Cards', icon: LayoutGrid },
            ]}
          />

          <PageHeaderButton
            access={check('organization.manage', { global: true })}
            onClick={createBranch}
          >
            <Plus />
            <span>New Branch</span>
          </PageHeaderButton>
        </>
      </PageHeaderActions>

      {/* Filter & View Toolbar */}
      <FilterBar
        actions={
          <IncludeDeletedToggle
            id="show-deleted-branches"
            checked={includeDeleted}
            onCheckedChange={setIncludeDeleted}
          />
        }
      >
        <FilterSearch
          placeholder="Search by branch name or code..."
          value={searchInput}
          onValueChange={setSearchInput}
        />
      </FilterBar>

      {/* Main Content Presentation */}
      {isLoading ? (
        <div className="flex flex-col items-center justify-center gap-2 py-20 text-muted-foreground">
          <Loader2 className="h-7 w-7 animate-spin text-primary" />
          <p className="text-xs">Loading branch locations...</p>
        </div>
      ) : filteredBranches.length === 0 ? (
        <div className="flex flex-col items-center justify-center rounded-2xl border border-dashed border-border bg-card p-6 py-16 text-center">
          <Building2 className="mb-3 h-12 w-12 text-muted-foreground/30" />
          <h4 className="text-sm font-bold text-foreground">No Branches Found</h4>
          <p className="mt-1 max-w-sm text-xs text-muted-foreground">
            {searchQuery
              ? 'No branch matched your search criteria.'
              : 'Add your primary organization headquarters or regional office locations to get started.'}
          </p>
          <PermissionButton
            permission="organization.manage"
            size="sm"
            access={check('organization.manage', { global: true })}
            onClick={createBranch}
            className="mt-4 cursor-pointer gap-1.5 text-xs font-semibold"
          >
            <Plus className="h-3.5 w-3.5" />
            <span>Create First Branch</span>
          </PermissionButton>
        </div>
      ) : viewMode === 'cards' ? (
        /* 1. CARDS / GRID VIEW */
        <div className="grid grid-cols-1 gap-4 md:grid-cols-2 lg:grid-cols-3">
          {filteredBranches.map((b) => {
            const patternSample = evaluateCodePatternPreview(
              b.employeeCodePattern || '{BRANCH_CODE}-{YYYY}-{SEQ:4}',
              { branchCode: b.code || 'NYC' },
            );

            return (
              <Card
                key={b.id}
                className="relative flex flex-col justify-between border-border bg-card shadow-xs transition-all duration-200 hover:border-primary/40"
              >
                <CardContent className="flex flex-1 flex-col justify-between gap-4 p-5">
                  {/* Top Bar: Badges + Menu */}
                  <div>
                    <div className="mb-3 flex items-start justify-between gap-2">
                      <div className="flex items-center gap-2">
                        <span className="rounded border border-border bg-muted/50 px-1.5 py-0.5 font-mono text-xs font-bold text-foreground">
                          <EntityLink type="branch" id={b.id} label={b.code || 'CODE'} />
                        </span>
                        {b.isHq && (
                          <Badge
                            variant="default"
                            className="gap-1 bg-primary px-1.5 py-0 text-[10px] font-bold text-primary-foreground hover:bg-[var(--primary-hover)]"
                          >
                            <ShieldCheck className="h-3 w-3" />
                            <span>HQ Office</span>
                          </Badge>
                        )}
                      </div>

                      <DropdownMenu>
                        <DropdownMenuTrigger className="inline-flex h-7 w-7 cursor-pointer items-center justify-center rounded-md text-muted-foreground transition-colors hover:bg-accent hover:text-foreground">
                          <MoreVertical className="h-4 w-4" />
                        </DropdownMenuTrigger>
                        <DropdownMenuContent align="end" className="text-xs">
                          <DropdownMenuItem
                            access={check('organization.manage', { branchId: b.id })}
                            onClick={() => {
                              setEditingBranch(b);
                              setSheetOpen(true);
                            }}
                            className="cursor-pointer gap-2"
                          >
                            <Pencil className="h-3.5 w-3.5" />
                            <span>Edit Profile</span>
                          </DropdownMenuItem>

                          <DropdownMenuItem
                            access={check('organization.manage', { branchId: b.id })}
                            onClick={() => {
                              setAddressBranch(b);
                              setAddressModalOpen(true);
                            }}
                            className="cursor-pointer gap-2"
                          >
                            <MapPin className="h-3.5 w-3.5" />
                            <span>Edit Address & Geofence</span>
                          </DropdownMenuItem>

                          <DropdownMenuItem
                            access={check('branch_notifications.manage', { branchId: b.id })}
                            onClick={() => {
                              setOverridesBranch(b);
                              setOverridesDrawerOpen(true);
                            }}
                            className="cursor-pointer gap-2"
                          >
                            <Bell className="h-3.5 w-3.5" />
                            <span>Notification Overrides</span>
                          </DropdownMenuItem>

                          {!b.isHq && (
                            <DropdownMenuItem
                              onClick={() => setHqSwitchTarget(b)}
                              className="cursor-pointer gap-2 text-warning"
                            >
                              <ShieldCheck className="h-3.5 w-3.5" />
                              <span>Make Primary HQ</span>
                            </DropdownMenuItem>
                          )}

                          <DropdownMenuSeparator />

                          {b.deletedAt ? (
                            <DropdownMenuItem
                              onClick={() => handleRestore(b)}
                              className="cursor-pointer gap-2 text-success"
                            >
                              <RotateCcw className="h-3.5 w-3.5" />
                              <span>Restore Branch</span>
                            </DropdownMenuItem>
                          ) : (
                            <DropdownMenuItem
                              access={check('organization.manage', { branchId: b.id })}
                              onClick={() => handleInitiateDelete(b)}
                              className="cursor-pointer gap-2 text-destructive"
                            >
                              <Trash2 className="h-3.5 w-3.5" />
                              <span>Delete Branch</span>
                            </DropdownMenuItem>
                          )}
                        </DropdownMenuContent>
                      </DropdownMenu>
                    </div>

                    {/* Branch Title & City */}
                    <div>
                      <h4 className="text-sm font-bold tracking-tight text-foreground">
                        <EntityLink type="branch" id={b.id} label={b.name} />
                      </h4>
                      <p className="mt-0.5 flex items-center gap-1 text-[11px] text-muted-foreground">
                        <MapPin className="h-3 w-3 shrink-0 text-primary" />
                        <span>
                          {b.address?.city
                            ? `${b.address.city}${b.address.country ? `, ${b.address.country}` : ''}`
                            : 'No physical address configured'}
                        </span>
                      </p>
                    </div>
                  </div>

                  {/* Metadata Specs Grid */}
                  <div className="space-y-2 border-t border-border pt-2 text-xs">
                    <div className="flex items-center justify-between text-muted-foreground">
                      <span className="flex items-center gap-1.5 text-[11px]">
                        <Globe className="h-3.5 w-3.5 text-primary" />
                        <span>Timezone:</span>
                      </span>
                      <span
                        className="max-w-[170px] truncate font-mono text-[11px] text-foreground"
                        title={b.timezone || 'UTC'}
                      >
                        {getTimezoneDisplay(b.timezone)}
                      </span>
                    </div>

                    <div className="flex items-center justify-between text-muted-foreground">
                      <span className="flex items-center gap-1.5 text-[11px]">
                        <Coins className="h-3.5 w-3.5 text-primary" />
                        <span>Currency:</span>
                      </span>
                      <span className="font-mono text-[11px] font-semibold text-foreground">
                        {b.currency || 'USD'}
                      </span>
                    </div>

                    <div className="flex items-center justify-between text-muted-foreground">
                      <span className="text-[11px]">Pattern:</span>
                      <span className="rounded bg-muted/60 px-1.5 py-0.5 font-mono text-[10px] font-bold text-foreground">
                        {patternSample}
                      </span>
                    </div>

                    <div className="flex items-center justify-between text-muted-foreground">
                      <span className="flex items-center gap-1.5 text-[11px]">
                        <Calendar className="h-3.5 w-3.5 text-primary" />
                        <span>Work Week:</span>
                      </span>
                      <span className="max-w-[160px] truncate text-[11px] text-foreground">
                        {b.workWeekProfileName || 'Standard Mon-Fri'}
                      </span>
                    </div>

                    <div className="flex items-center justify-between pt-1 text-muted-foreground">
                      <span className="flex items-center gap-1.5 text-[11px]">
                        <Users className="h-3.5 w-3.5 text-primary" />
                        <span>Workforce:</span>
                      </span>
                      {onNavigateToEmployees && b.id ? (
                        <Button
                          type="button"
                          variant="ghost"
                          size="xs"
                          onClick={() => onNavigateToEmployees(b.id!)}
                          className="h-6 cursor-pointer gap-1 px-1.5 text-[11px] font-semibold text-primary hover:underline"
                        >
                          <span>View Directory</span>
                        </Button>
                      ) : (
                        <span className="text-[11px] text-muted-foreground">Active Office</span>
                      )}
                    </div>
                  </div>

                  {/* Card Bottom Quick Action Buttons */}
                  <div className="flex items-center gap-2 border-t border-border pt-2">
                    <Button
                      type="button"
                      variant="outline"
                      size="xs"
                      onClick={() => {
                        setEditingBranch(b);
                        setSheetOpen(true);
                      }}
                      access={check('organization.manage', { branchId: b.id })}
                      className="h-7 flex-1 cursor-pointer text-xs"
                    >
                      <Pencil className="mr-1 h-3 w-3" />
                      <span>Edit</span>
                    </Button>

                    <Button
                      type="button"
                      variant="outline"
                      size="xs"
                      onClick={() => {
                        setOverridesBranch(b);
                        setOverridesDrawerOpen(true);
                      }}
                      access={check('branch_notifications.manage', { branchId: b.id })}
                      title="Manage Notification Overrides"
                      className="h-7 cursor-pointer px-2.5 text-xs"
                    >
                      <Bell className="h-3.5 w-3.5 text-primary" />
                    </Button>

                    <Button
                      type="button"
                      variant="outline"
                      size="xs"
                      onClick={() => {
                        setAddressBranch(b);
                        setAddressModalOpen(true);
                      }}
                      access={check('organization.manage', { branchId: b.id })}
                      title="Manage Address & Geofence"
                      className="h-7 cursor-pointer px-2.5 text-xs"
                    >
                      <MapPin className="h-3.5 w-3.5 text-primary" />
                    </Button>
                  </div>
                </CardContent>
              </Card>
            );
          })}
        </div>
      ) : (
        /* 2. COMPACT TABLE VIEW */
        <div className="overflow-hidden rounded-xl border border-border bg-card shadow-xs">
          <Table>
            <TableHeader>
              <TableRow className="bg-muted/40 text-[11px] font-semibold text-muted-foreground uppercase">
                <TableHead>Branch / Location</TableHead>
                <TableHead>Code</TableHead>
                <TableHead>Timezone</TableHead>
                <TableHead>Currency</TableHead>
                <TableHead>Employee ID Pattern</TableHead>
                <TableHead>Workforce</TableHead>
                <TableHead className="text-right">Actions</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {filteredBranches.map((b) => {
                return (
                  <TableRow
                    onActivate={
                      b.id && permitted('branch') ? () => inspect('branch', b.id!) : undefined
                    }
                    key={b.id}
                    className="text-xs transition-colors hover:bg-muted/40"
                  >
                    <TableCell>
                      <div className="flex items-center gap-3">
                        <ProfileAvatar
                          name={b.name}
                          className="size-8 rounded-lg after:rounded-lg"
                        />
                        <div>
                          <div className="flex items-center gap-2">
                            <EntityLink
                              type="branch"
                              id={b.id}
                              label={b.name}
                              className="font-bold text-foreground"
                            />
                            {b.isHq && (
                              <Badge
                                variant="default"
                                className="bg-primary px-1 py-0 text-[9px] font-bold text-primary-foreground"
                              >
                                HQ
                              </Badge>
                            )}
                          </div>
                          <p className="text-[10px] text-muted-foreground">
                            {b.address?.city || 'No address registered'}
                          </p>
                        </div>
                      </div>
                    </TableCell>
                    <TableCell>
                      <Badge variant="outline" className="font-mono text-[10px] font-bold">
                        <EntityLink type="branch" id={b.id} label={b.code || 'N/A'} />
                      </Badge>
                    </TableCell>
                    <TableCell className="font-mono text-[11px]">{b.timezone || 'UTC'}</TableCell>
                    <TableCell className="font-mono font-semibold">{b.currency || 'USD'}</TableCell>
                    <TableCell className="font-mono text-[11px] text-muted-foreground">
                      {b.employeeCodePattern || 'N/A'}
                    </TableCell>
                    <TableCell className="space-x-1 text-right">
                      {onNavigateToEmployees && b.id ? (
                        <TableActionButton
                          type="button"
                          onClick={() => onNavigateToEmployees(b.id!)}
                          label="View Directory"
                        >
                          <Users aria-hidden="true" />
                        </TableActionButton>
                      ) : (
                        <span className="text-xs text-muted-foreground">-</span>
                      )}
                    </TableCell>
                    <TableCell className="text-right">
                      <div className="flex items-center justify-end gap-1">
                        <TableActionButton
                          type="button"
                          onClick={() => {
                            setEditingBranch(b);
                            setSheetOpen(true);
                          }}
                          access={check('organization.manage', { branchId: b.id })}
                          title="Edit Branch"
                          label="Edit Branch"
                        >
                          <Pencil aria-hidden="true" />
                        </TableActionButton>
                        <TableActionButton
                          permission="organization.manage"
                          target={{ branchId: b.id }}
                          type="button"
                          onClick={() => {
                            setOverridesBranch(b);
                            setOverridesDrawerOpen(true);
                          }}
                          title="Notification Overrides"
                          label="Notification Overrides"
                        >
                          <Bell aria-hidden="true" />
                        </TableActionButton>
                        {b.deletedAt ? (
                          <TableActionButton
                            target={{ branchId: b.id }}
                            permission="organization.manage"
                            type="button"
                            onClick={() => handleRestore(b)}
                            title="Restore Branch"
                            label="Restore Branch"
                            tone="success"
                          >
                            <RotateCcw aria-hidden="true" />
                          </TableActionButton>
                        ) : (
                          <TableActionButton
                            permission="organization.manage"
                            type="button"
                            access={check('organization.manage', { branchId: b.id })}
                            onClick={() => handleInitiateDelete(b)}
                            title="Delete Branch"
                            label="Delete Branch"
                            tone="destructive"
                          >
                            <Trash2 aria-hidden="true" />
                          </TableActionButton>
                        )}
                      </div>
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
          <GridifyPagination
            page={page}
            pageSize={pageSize}
            totalCount={branchesData?.count || 0}
            onPageChange={setPage}
            onPageSizeChange={setPageSize}
            pageSizeOptions={[10, 20, 50, 100]}
          />
        </div>
      )}

      {viewMode === 'cards' && (
        <GridifyPagination
          page={page}
          pageSize={pageSize}
          totalCount={branchesData?.count || 0}
          onPageChange={setPage}
          onPageSizeChange={setPageSize}
          pageSizeOptions={[10, 20, 50, 100]}
        />
      )}

      {/* Branch Create/Edit Slide-over Sheet */}
      <BranchDialog
        open={sheetOpen}
        onOpenChange={setSheetOpen}
        branch={editingBranch}
        existingHqBranch={currentHqBranch}
        onSuccess={refreshBranches}
      />

      {/* Address & Geofence Modal */}
      <BranchAddressModal
        open={addressModalOpen}
        onOpenChange={setAddressModalOpen}
        branch={addressBranch}
        onSuccess={refreshBranches}
      />

      {/* Notification Overrides Matrix Drawer */}
      <BranchNotificationOverridesDialog
        open={overridesDrawerOpen}
        onOpenChange={setOverridesDrawerOpen}
        branch={overridesBranch}
      />

      {/* Employee Reassignment Drawer */}
      {reassignBranch && (
        <EmployeeReassignDialog
          open={reassignDrawerOpen}
          onOpenChange={setReassignDrawerOpen}
          entityType="branch"
          sourceEntityId={reassignBranch.id!}
          sourceEntityName={reassignBranch.name || 'Branch'}
          availableTargets={branches}
          onSuccess={async () => {
            await refreshBranches();
            setReassignBranch(null);
          }}
        />
      )}

      {/* Single Delete Confirmation & Reassignment Alert */}
      <ConfirmDialog
        open={Boolean(deleteTarget)}
        onOpenChange={(open) => !open && setDeleteTarget(null)}
        title={deleteError ? 'Branch Deletion Blocked' : 'Confirm Branch Deletion'}
        description={
          <>
            {deleteError ? (
              <p>{deleteError}</p>
            ) : (
              <p>
                Are you sure you want to delete{' '}
                <strong className="text-foreground">'{deleteTarget?.name}'</strong>? This location
                will be archived.
              </p>
            )}
            {deleteError && (
              <div className="flex flex-wrap items-center gap-2">
                {deleteError.toLowerCase().includes('employee') && (
                  <Button
                    size="sm"
                    onClick={() => {
                      setReassignBranch(deleteTarget);
                      setDeleteTarget(null);
                      setReassignDrawerOpen(true);
                    }}
                    className="cursor-pointer gap-1.5 text-xs font-semibold"
                  >
                    <Users className="h-3.5 w-3.5" />
                    <span>Reassign Employees</span>
                  </Button>
                )}
                {deleteError.toLowerCase().includes('department') && (
                  <Button
                    size="sm"
                    variant="outline"
                    onClick={() => {
                      setDeleteTarget(null);
                      navigate('/organization/departments');
                    }}
                    className="cursor-pointer gap-1.5 text-xs font-semibold"
                  >
                    <Layers className="h-3.5 w-3.5 text-primary" />
                    <span>Manage Departments</span>
                  </Button>
                )}
                {deleteError.toLowerCase().includes('designation') && (
                  <Button
                    size="sm"
                    variant="outline"
                    onClick={() => {
                      setDeleteTarget(null);
                      navigate('/organization/designations');
                    }}
                    className="cursor-pointer gap-1.5 text-xs font-semibold"
                  >
                    <Network className="h-3.5 w-3.5 text-primary" />
                    <span>Manage Designations</span>
                  </Button>
                )}
              </div>
            )}
          </>
        }
        confirmLabel="Delete Branch"
        confirmDisabled={Boolean(deleteError)}
        isLoading={deleteMutation.isPending}
        onConfirm={handleConfirmDelete}
      />

      {/* Headquarters Switch Alert */}
      <ConfirmDialog
        open={Boolean(hqSwitchTarget)}
        onOpenChange={(open) => !open && setHqSwitchTarget(null)}
        title="Promote to Primary Headquarters"
        description={
          <>
            Switching HQ from{' '}
            <strong className="text-foreground">'{currentHqBranch?.name || 'Current HQ'}'</strong>{' '}
            to <strong className="text-foreground">'{hqSwitchTarget?.name}'</strong> will re-align
            organization-wide attendance and timezone defaults. Do you want to proceed?
          </>
        }
        variant="default"
        confirmLabel="Promote to HQ"
        isLoading={updateMutation.isPending}
        onConfirm={handleConfirmPromoteHq}
      />
    </div>
  );
};
