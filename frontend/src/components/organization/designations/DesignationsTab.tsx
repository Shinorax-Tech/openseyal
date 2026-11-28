import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import { TableActionButton } from '@/components/common/TableActionButton';
import { getErrorStatus } from '@/lib/errorUtils';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { PermissionButton } from '@/components/auth/PermissionButton';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { usePageSelection } from '@/hooks/usePageSelection';
import { ProfileAvatar } from '@/components/ui/avatar';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import React, { useState, useMemo, useRef, useEffect } from 'react';
import {
  Network,
  Plus,
  Pencil,
  Trash2,
  RotateCcw,
  GitFork,
  List,
  Loader2,
  AlertCircle,
  Users,
  Building2,
  Layers,
} from '@/components/ui/icons';
import { useQueryClient } from '@tanstack/react-query';
import {
  useSeyalFeaturesCoreHRDesignationsGetDesignationsEndpoint,
  useSeyalFeaturesCoreHRDesignationsGetDesignationsEndpointInfinite,
  useSeyalFeaturesCoreHRDesignationsGetDesignationHierarchyEndpoint,
  useSeyalFeaturesCoreHRDesignationsDeleteDesignationEndpoint,
  useSeyalFeaturesCoreHRDesignationsRestoreDesignationEndpoint,
  useSeyalFeaturesCoreHRDesignationsUpdateDesignationEndpoint,
  useSeyalFeaturesCoreHRDesignationsBatchDeleteDesignationEndpoint,
  useSeyalFeaturesCoreHRProfileImagesUpdateDesignationImageEndpoint,
  getSeyalFeaturesCoreHRDesignationsGetDesignationsEndpointQueryKey,
  getSeyalFeaturesCoreHRDesignationsGetDesignationHierarchyEndpointQueryKey,
} from '@/api/endpoints/core-hr/core-hr';
import { SeyalFeaturesCoreHRDesignationsDesignationResponse } from '@/api/models';
import { Badge } from '@/components/ui/badge';
import { Checkbox } from '@/components/ui/checkbox';
import { Alert, AlertDescription } from '@/components/ui/alert';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { SearchSelect } from '@/components/common/SearchSelect';
import {
  FilterBar,
  FilterNumberInput,
  FilterSearch,
  IncludeDeletedToggle,
} from '@/components/common/filters';
import { OrgChartView } from './OrgChartView';
import { DesignationModal } from './DesignationModal';
import { AddSubordinateModal } from './AddSubordinateModal';
import { EmployeeReassignDialog } from '../reassign/EmployeeReassignDialog';
import { BatchOperationsBar } from '../batch/BatchOperationsBar';
import { BatchDeleteModal, BatchDeleteItem } from '../batch/BatchDeleteModal';
import { wouldCreateCycle } from '@/lib/hierarchyCycleDetection';
import { setConcurrencyToken } from '@/api/axios-client';
import { DesignationDeleteDialog } from './DesignationDeleteDialog';

import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { buildDesignationsFilter } from './designationFilters';
import { useDebounce } from '@/hooks/useDebounce';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { usePermissions } from '@/hooks/usePermissions';
import { ViewModeToggle } from '@/components/common/ViewModeToggle';
import { useAppStore } from '@/store';
import { PageHeaderActions } from '@/components/common/PageHeaderActions';

const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
  LookupContext.DesignationFilter,
);

interface DesignationsTabProps {
  onNavigateToEmployees?: (desigId: string) => void;
}

export const DesignationsTab: React.FC<DesignationsTabProps> = ({ onNavigateToEmployees }) => {
  const { inspect, permitted } = useEntityInspector();
  const queryClient = useQueryClient();
  const { can, check } = usePermissions();
  const canManageDesignations = can('designations.manage');

  const {
    page,
    pageSize,
    orderBy,
    toggleSort,
    getSortDirection,
    search: searchQuery,
    setSearch,
    setPage,
    setPageSize,
    setParam,
    setParams,
    getParam,
  } = useGridifyUrlParams({
    defaultPageSize: 20,
    defaultOrderBy: 'title asc',
    allowedPageSizes: [10, 20, 50, 100],
    managedFilterKeys: ['branch', 'dept', 'level'],
  });
  const [searchInput, setSearchInput] = useState(searchQuery);
  const debouncedSearch = useDebounce(searchInput, 300);
  useEffect(() => setSearchInput(searchQuery), [searchQuery]);
  useEffect(() => {
    if (debouncedSearch === searchInput && debouncedSearch !== searchQuery)
      setSearch(debouncedSearch);
  }, [debouncedSearch, searchInput, searchQuery, setSearch]);
  const levelFilter = getParam('level') || 'all';
  const selectedBranchId = getParam('branch');
  const selectedDepartmentId = getParam('dept');
  const designationsFilter = useMemo(
    () => buildDesignationsFilter(selectedBranchId, selectedDepartmentId, levelFilter, searchQuery),
    [selectedBranchId, selectedDepartmentId, levelFilter, searchQuery],
  );
  const viewMode = useAppStore((state) => state.viewModes['organization.designations'] ?? 'list');
  const setViewMode = useAppStore((state) => state.setViewMode);
  const [includeDeleted, setIncludeDeleted] = useState(false);
  const chartPageSize = 100;
  const {
    data: fullDesignationsPages,
    isLoading: isLoadingFullDesignations,
    isError: isFullDesignationsError,
    hasNextPage: hasMoreDesignations,
    isFetchingNextPage: isFetchingMoreDesignations,
    fetchNextPage: fetchMoreDesignations,
  } = useSeyalFeaturesCoreHRDesignationsGetDesignationsEndpointInfinite(
    { page: 1, pageSize: chartPageSize, includeDeleted },
    {
      query: {
        enabled: viewMode === 'chart',
        initialPageParam: 1,
        getNextPageParam: (lastPage, pages) => {
          const totalCount = lastPage.count;
          return totalCount === undefined
            ? lastPage.data?.length === chartPageSize
              ? pages.length + 1
              : undefined
            : pages.length * chartPageSize < totalCount
              ? pages.length + 1
              : undefined;
        },
      },
    },
  );
  useEffect(() => {
    if (
      viewMode === 'chart' &&
      hasMoreDesignations &&
      !isFetchingMoreDesignations &&
      !isFullDesignationsError
    ) {
      void fetchMoreDesignations();
    }
  }, [
    viewMode,
    hasMoreDesignations,
    isFetchingMoreDesignations,
    isFullDesignationsError,
    fetchMoreDesignations,
  ]);

  const [batchDeleteOpen, setBatchDeleteOpen] = useState(false);
  const [targetDeleteDesignation, setTargetDeleteDesignation] =
    useState<SeyalFeaturesCoreHRDesignationsDesignationResponse | null>(null);

  // Standard modal state (Create Top-Level / Edit)
  const [modalOpen, setModalOpen] = useState(false);
  const [editingDesig, setEditingDesig] =
    useState<SeyalFeaturesCoreHRDesignationsDesignationResponse | null>(null);
  const [defaultParentId, setDefaultParentId] = useState<string | null>(null);
  const [defaultDepartmentId, setDefaultDepartmentId] = useState<string | null>(null);

  // Dedicated streamlined subordinate modal state
  const [subordinateModalOpen, setSubordinateModalOpen] = useState(false);
  const [parentForSubordinate, setParentForSubordinate] =
    useState<SeyalFeaturesCoreHRDesignationsDesignationResponse | null>(null);

  const [reassignDrawerOpen, setReassignDrawerOpen] = useState(false);
  const [reassignDesig, setReassignDesig] =
    useState<SeyalFeaturesCoreHRDesignationsDesignationResponse | null>(null);

  const [desigError, setDesigError] = useState<string | null>(null);

  const fileInputRef = useRef<HTMLInputElement | null>(null);
  const [activeUploadDesigId, setActiveUploadDesigId] = useState<string | null>(null);

  const { data: desigResponse, isLoading: isLoadingDesigs } =
    useSeyalFeaturesCoreHRDesignationsGetDesignationsEndpoint({
      page,
      pageSize,
      filter: designationsFilter,
      orderBy,
      includeDeleted,
    });

  const { data: hierarchyData } = useSeyalFeaturesCoreHRDesignationsGetDesignationHierarchyEndpoint(
    selectedBranchId ? { branchId: selectedBranchId } : undefined,
  );

  const designations = useMemo<SeyalFeaturesCoreHRDesignationsDesignationResponse[]>(
    () => desigResponse?.data ?? [],
    [desigResponse],
  );
  const allDesignationsForChart = (fullDesignationsPages?.pages.flatMap(
    (page) => page.data || [],
  ) || []) as SeyalFeaturesCoreHRDesignationsDesignationResponse[];

  const hierarchy: SeyalFeaturesCoreHRDesignationsDesignationResponse[] = hierarchyData ?? [];

  const deleteMutation = useSeyalFeaturesCoreHRDesignationsDeleteDesignationEndpoint();
  const restoreMutation = useSeyalFeaturesCoreHRDesignationsRestoreDesignationEndpoint();
  const updateMutation = useSeyalFeaturesCoreHRDesignationsUpdateDesignationEndpoint();
  const batchDeleteMutation = useSeyalFeaturesCoreHRDesignationsBatchDeleteDesignationEndpoint();
  const uploadImageMutation = useSeyalFeaturesCoreHRProfileImagesUpdateDesignationImageEndpoint();

  const refreshDesignations = async () => {
    const desigQk =
      typeof getSeyalFeaturesCoreHRDesignationsGetDesignationsEndpointQueryKey === 'function'
        ? getSeyalFeaturesCoreHRDesignationsGetDesignationsEndpointQueryKey()
        : ['designations'];
    await queryClient.invalidateQueries({ queryKey: desigQk });

    if (
      typeof getSeyalFeaturesCoreHRDesignationsGetDesignationHierarchyEndpointQueryKey ===
      'function'
    ) {
      await queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesCoreHRDesignationsGetDesignationHierarchyEndpointQueryKey(),
      });
    }
  };

  const handleBranchFilterChange = (branchId: string | null) => {
    setParams({ branch: branchId, dept: null });
  };

  const filteredDesignations = designations;

  const selection = usePageSelection(
    filteredDesignations,
    (row) => !row.deletedAt && check('designations.manage', row).allowed,
    JSON.stringify([page, pageSize, designationsFilter, includeDeleted, orderBy]),
  );
  const { selectedIds, setSelectedIds } = selection;
  const handleToggleSelect = selection.toggleRow;
  const handleSelectAll = selection.selectPage;

  const handleOpenAddSubordinate = (parent: SeyalFeaturesCoreHRDesignationsDesignationResponse) => {
    if (!check('designations.manage', parent).allowed) return;
    setParentForSubordinate(parent);
    setSubordinateModalOpen(true);
  };

  const handleDeleteDesignation = async (desigId: string, concurrencyToken?: string) => {
    const record =
      designations.find((item) => item.id === desigId) ??
      allDesignationsForChart.find((item) => item.id === desigId);
    if (!record || !check('designations.manage', record).allowed) return;
    setDesigError(null);
    if (concurrencyToken) {
      setConcurrencyToken(desigId, concurrencyToken);
    }
    try {
      await deleteMutation.mutateAsync({ id: desigId });
      await refreshDesignations();
      toast.add({
        title: 'Success',
        description: 'Designation deleted successfully.',
        type: 'success',
      });
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412) {
        await refreshDesignations();
        setDesigError(
          'Conflict: This item was updated elsewhere. Please refresh to view the latest changes.',
        );
      } else if (getErrorStatus(err) === 409) {
        setDesigError(
          'Cannot delete: Active employees hold this title or subordinate roles depend on it. Reassign them first.',
        );
      } else {
        setDesigError(getErrorMessage(err, 'Failed to remove designation.'));
      }
    }
  };

  const handleRestore = async (desig: SeyalFeaturesCoreHRDesignationsDesignationResponse) => {
    if (!check('designations.manage', desig).allowed) return;
    if (!desig.id) return;
    if (desig.concurrencyToken) setConcurrencyToken(desig.id, desig.concurrencyToken);
    try {
      await restoreMutation.mutateAsync({ id: desig.id });
      await queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesCoreHRDesignationsGetDesignationsEndpointQueryKey(),
      });
      await refreshDesignations();
      toast.add({ title: 'Designation restored', type: 'success' });
    } catch (err: unknown) {
      toast.add({
        title: 'Restore failed',
        description: getErrorMessage(err, 'Failed to restore designation.'),
        type: 'error',
      });
    }
  };

  const handleReparent = async (
    draggedId: string,
    targetParentId: string | null,
    concurrencyToken?: string,
  ) => {
    if (!draggedId) return;

    const draggedNode = allDesignationsForChart.find((d) => d.id === draggedId);
    if (!draggedNode || !check('designations.manage', draggedNode).allowed) return;
    if (!draggedNode.title?.trim()) {
      setDesigError('Cannot move this designation because its title is missing.');
      return;
    }
    const targetParentNode = targetParentId
      ? allDesignationsForChart.find((d) => d.id === targetParentId)
      : null;

    if (
      targetParentNode &&
      draggedNode?.departmentId &&
      targetParentNode.departmentId !== draggedNode.departmentId
    ) {
      setDesigError(
        'Cannot move role: A designation cannot report to a designation in a different department.',
      );
      return;
    }

    if (targetParentId && wouldCreateCycle(draggedId, targetParentId, allDesignationsForChart)) {
      setDesigError('Cannot move role: A designation cannot be a child of its own subordinate.');
      return;
    }

    if (concurrencyToken) {
      setConcurrencyToken(draggedId, concurrencyToken);
    }

    try {
      await updateMutation.mutateAsync({
        id: draggedId,
        data: {
          title: draggedNode.title,
          parentDesignationId: targetParentId,
        },
      });

      await refreshDesignations();
    } catch (err: unknown) {
      if (getErrorStatus(err) === 409) {
        setDesigError('Circular dependency detected: Role cannot be placed under its subordinate.');
      } else if (getErrorStatus(err) === 412) {
        await refreshDesignations();
        setDesigError('Role was modified elsewhere. Refreshed with latest data.');
      } else {
        setDesigError(getErrorMessage(err, 'Failed to re-parent designation.'));
      }
    }
  };

  const handleTriggerUpload = (desigId: string) => {
    const record =
      designations.find((item) => item.id === desigId) ??
      allDesignationsForChart.find((item) => item.id === desigId);
    if (!record || !check('designations.manage', record).allowed) return;
    setActiveUploadDesigId(desigId);
    fileInputRef.current?.click();
  };

  const handleFileChange = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file || !activeUploadDesigId) return;
    const record =
      designations.find((item) => item.id === activeUploadDesigId) ??
      allDesignationsForChart.find((item) => item.id === activeUploadDesigId);
    if (!record || !check('designations.manage', record).allowed) return;

    try {
      await uploadImageMutation.mutateAsync({
        id: activeUploadDesigId,
        data: { file },
      });
      await refreshDesignations();
    } catch {
      toast.add({ title: 'Upload Failed', description: 'Failed to upload image.', type: 'error' });
    } finally {
      setActiveUploadDesigId(null);
      if (e.target) e.target.value = '';
    }
  };

  const selectedItemsForBatch: BatchDeleteItem[] = useMemo(() => {
    return Array.from(selectedIds)
      .map((id) => {
        const item = designations.find((d) => d.id === id);
        return item
          ? {
              id: item.id!,
              name: item.title || 'Title missing',
              concurrencyToken: item.concurrencyToken,
            }
          : null;
      })
      .filter(Boolean) as BatchDeleteItem[];
  }, [selectedIds, designations]);

  return (
    <div className="space-y-6 pb-20">
      <input
        type="file"
        ref={fileInputRef}
        onChange={handleFileChange}
        accept="image/*"
        className="hidden"
      />

      <PageHeaderActions>
        <>
          <ViewModeToggle
            value={viewMode}
            onChange={(mode) => setViewMode('organization.designations', mode)}
            options={[
              { value: 'list', label: 'List', icon: List },
              { value: 'chart', label: 'Org Chart', icon: GitFork },
            ]}
          />

          {
            <PageHeaderButton
              permission="designations.manage"
              onClick={() => {
                setEditingDesig(null);
                setDefaultParentId(null);
                setDefaultDepartmentId(selectedDepartmentId);
                setModalOpen(true);
              }}
            >
              <Plus />
              <span>Add Designation</span>
            </PageHeaderButton>
          }
        </>
      </PageHeaderActions>

      {desigError && (
        <Alert variant="destructive">
          <AlertCircle className="size-4" />
          <AlertDescription>{desigError}</AlertDescription>
        </Alert>
      )}

      {/* Filter Toolbar */}
      <FilterBar
        actions={
          <IncludeDeletedToggle
            id="show-deleted-designations"
            checked={includeDeleted}
            onCheckedChange={setIncludeDeleted}
          />
        }
      >
        <FilterSearch
          placeholder="Search designation title..."
          value={searchInput}
          onValueChange={setSearchInput}
        />

        <div className="flex flex-wrap items-center gap-2.5">
          {/* Branch SearchSelect Filter */}
          <div className="w-44">
            <SearchSelect
              value={selectedBranchId}
              onValueChange={handleBranchFilterChange}
              loadOptions={loadBranchOptions}
              initialOption={
                selectedBranchId
                  ? {
                      value: selectedBranchId,
                      label:
                        designations.find(
                          (designation) => designation.branchId === selectedBranchId,
                        )?.branchName || 'Selected branch',
                    }
                  : null
              }
              placeholder="All Branches"
              defaultOption={{ value: null, label: 'All Branches' }}
              searchPlaceholder="Search branch..."
              emptyText="No branch found."
              icon={Building2}
              triggerClassName="text-xs"
            />
          </div>

          {/* Department SearchSelect Filter */}
          <div className="w-44">
            <SearchSelect
              value={selectedDepartmentId}
              onValueChange={(value) => setParam('dept', value)}
              loadOptions={(query, signal) =>
                loadDepartmentOptions(query, signal, selectedBranchId)
              }
              initialOption={
                selectedDepartmentId
                  ? {
                      value: selectedDepartmentId,
                      label:
                        designations.find(
                          (designation) => designation.departmentId === selectedDepartmentId,
                        )?.departmentName || 'Selected department',
                    }
                  : null
              }
              placeholder="All Departments"
              defaultOption={{ value: null, label: 'All Departments' }}
              searchPlaceholder="Search department..."
              emptyText={
                selectedBranchId ? 'No departments in this branch.' : 'No departments found.'
              }
              icon={Layers}
              triggerClassName="text-xs"
            />
          </div>

          <FilterNumberInput
            value={levelFilter === 'all' ? '' : levelFilter}
            onValueChange={(value) => setParam('level', value || null)}
            placeholder="All levels"
            aria-label="Level"
            className="w-40"
            step="1"
          />
        </div>
      </FilterBar>

      {/* Main Presentation */}
      {viewMode === 'chart' && isLoadingDesigs ? (
        <div className="flex flex-col items-center justify-center gap-2 py-20 text-muted-foreground">
          <Loader2 className="h-7 w-7 animate-spin text-primary" />
          <p className="text-xs">Loading organizational hierarchy...</p>
        </div>
      ) : viewMode === 'chart' && designations.length === 0 ? (
        <div className="flex flex-col items-center justify-center rounded-2xl border border-dashed border-border bg-card p-6 py-16 text-center">
          <Network className="mb-3 h-12 w-12 text-muted-foreground/30" />
          <h4 className="text-sm font-bold text-foreground">No Designations Configured</h4>
          <p className="mt-1 max-w-sm text-xs text-muted-foreground">
            Add designations to departments to configure roles and internal reporting ladders.
          </p>
          {
            <PermissionButton
              permission="designations.manage"
              size="sm"
              onClick={() => {
                setEditingDesig(null);
                setDefaultParentId(null);
                setDefaultDepartmentId(selectedDepartmentId);
                setModalOpen(true);
              }}
              className="mt-4 cursor-pointer gap-1.5 text-xs font-semibold"
            >
              <Plus className="h-3.5 w-3.5" />
              <span>Create First Role</span>
            </PermissionButton>
          }
        </div>
      ) : viewMode === 'chart' &&
        (isLoadingFullDesignations || hasMoreDesignations || isFetchingMoreDesignations) ? (
        <div className="flex items-center justify-center py-20 text-muted-foreground">
          <Loader2 className="h-6 w-6 animate-spin" />
        </div>
      ) : viewMode === 'chart' && isFullDesignationsError ? (
        <Alert variant="destructive">
          <AlertDescription>
            Unable to load all designations for the org chart. Retry by switching views and opening
            the chart again.
          </AlertDescription>
        </Alert>
      ) : viewMode === 'chart' ? (
        <OrgChartView
          hierarchy={hierarchy}
          allDesignations={allDesignationsForChart}
          selectedDepartmentId={selectedDepartmentId}
          onAddChild={(parent) => handleOpenAddSubordinate(parent)}
          onEdit={(desig) => {
            setEditingDesig(desig);
            setModalOpen(true);
          }}
          onDelete={(desig) =>
            desig.id && handleDeleteDesignation(desig.id, desig.concurrencyToken)
          }
          onReparent={handleReparent}
          onTriggerImageUpload={handleTriggerUpload}
        />
      ) : (
        <div className="overflow-hidden rounded-xl border border-border bg-card shadow-xs">
          <Table>
            <TableHeader>
              <TableRow className="bg-muted/40 text-[11px] font-semibold text-muted-foreground uppercase">
                <TableHead className="w-10">
                  <Checkbox
                    checked={selection.allSelected}
                    indeterminate={selection.someSelected}
                    disabled={!selection.hasEligibleRows}
                    onCheckedChange={(c) => handleSelectAll(Boolean(c))}
                    aria-label="Select all designations"
                    className="cursor-pointer"
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="title"
                    label="Designation Title"
                    sortField={getSortDirection('title') ? 'title' : null}
                    sortDirection={getSortDirection('title')}
                    onSort={toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="departmentName"
                    label="Department"
                    sortField={getSortDirection('departmentName') ? 'departmentName' : null}
                    sortDirection={getSortDirection('departmentName')}
                    onSort={toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="branchName"
                    label="Branch / Location"
                    sortField={getSortDirection('branchName') ? 'branchName' : null}
                    sortDirection={getSortDirection('branchName')}
                    onSort={toggleSort}
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="parentDesignationTitle"
                    label="Reports To"
                    sortField={
                      getSortDirection('parentDesignationTitle') ? 'parentDesignationTitle' : null
                    }
                    sortDirection={getSortDirection('parentDesignationTitle')}
                    onSort={toggleSort}
                  />
                </TableHead>
                <TableHead>Workforce</TableHead>
                <TableHead className="text-right">Actions</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {isLoadingDesigs ? (
                <TableRow>
                  <TableCell colSpan={7}>
                    <div className="flex flex-col items-center justify-center gap-2 py-20 text-muted-foreground">
                      <Loader2 className="h-7 w-7 animate-spin text-primary" />
                      <p className="text-xs">Loading organizational hierarchy...</p>
                    </div>
                  </TableCell>
                </TableRow>
              ) : designations.length === 0 ? (
                <TableRow>
                  <TableCell colSpan={7} className="space-x-1 text-right">
                    <div className="flex flex-col items-center justify-center rounded-2xl border border-dashed border-border bg-card p-6 py-16 text-center">
                      <Network className="mb-3 h-12 w-12 text-muted-foreground/30" />
                      <h4 className="text-sm font-bold text-foreground">
                        No Designations Configured
                      </h4>
                      <p className="mt-1 max-w-sm text-xs text-muted-foreground">
                        Add designations to departments to configure roles and internal reporting
                        ladders.
                      </p>
                      {
                        <TableActionButton
                          permission="designations.manage"
                          onClick={() => {
                            setEditingDesig(null);
                            setDefaultParentId(null);
                            setDefaultDepartmentId(selectedDepartmentId);
                            setModalOpen(true);
                          }}
                          label="Create First Role"
                        >
                          <Plus aria-hidden="true" />
                        </TableActionButton>
                      }
                    </div>
                  </TableCell>
                </TableRow>
              ) : null}

              {filteredDesignations.map((desig) => {
                const isSelected = desig.id ? selectedIds.has(desig.id) : false;
                const parent = designations.find((d) => d.id === desig.parentDesignationId);
                const title = desig.title || 'Title missing';
                const isArchived = Boolean(desig.deletedAt);
                const branchDisplayName = desig.branchName || '-';
                const deptDisplayName = desig.departmentName || 'Unassigned';

                return (
                  <TableRow
                    onActivate={
                      desig.id && permitted('designation')
                        ? () => inspect('designation', desig.id!)
                        : undefined
                    }
                    key={desig.id}
                    className="text-xs transition-colors hover:bg-muted/40"
                  >
                    <TableCell>
                      <Checkbox
                        checked={isSelected}
                        disabled={Boolean(desig.deletedAt)}
                        onCheckedChange={() => desig.id && handleToggleSelect(desig.id)}
                        aria-label={`Select ${title}`}
                        className="cursor-pointer"
                      />
                    </TableCell>
                    <TableCell className="font-bold text-foreground">
                      <div className="flex items-center gap-3">
                        <ProfileAvatar
                          src={desig.profileImageUrl}
                          className="size-8 rounded-lg after:rounded-lg"
                        />
                        <EntityLink type="designation" id={desig.id} label={title} />{' '}
                        {isArchived && (
                          <Badge variant="outline" className="ml-2 text-[10px]">
                            Archived
                          </Badge>
                        )}
                      </div>
                    </TableCell>
                    <TableCell>
                      <Badge
                        variant="secondary"
                        className="gap-1 border border-primary/20 bg-primary/10 px-1.5 py-0 text-[10px] font-medium text-primary"
                      >
                        <Layers className="h-3 w-3 shrink-0 text-primary" />
                        <EntityLink
                          type="department"
                          id={desig.departmentId}
                          label={deptDisplayName}
                        />
                      </Badge>
                    </TableCell>
                    <TableCell>
                      <Badge
                        variant="secondary"
                        className="gap-1 border border-border bg-muted/60 px-1.5 py-0 text-[10px] font-medium"
                      >
                        <Building2 className="h-3 w-3 shrink-0 text-muted-foreground" />
                        <EntityLink type="branch" id={desig.branchId} label={branchDisplayName} />
                      </Badge>
                    </TableCell>
                    <TableCell className="text-muted-foreground">
                      {desig.parentDesignationId ? (
                        <EntityLink
                          type="designation"
                          id={desig.parentDesignationId}
                          label={desig.parentDesignationTitle || parent?.title}
                        />
                      ) : (
                        'Department Root'
                      )}
                    </TableCell>
                    <TableCell className="space-x-1 text-right">
                      {onNavigateToEmployees && desig.id ? (
                        <TableActionButton
                          type="button"
                          onClick={() => onNavigateToEmployees(desig.id!)}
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
                        {
                          <TableActionButton
                            permission="designations.manage"
                            target={desig}
                            type="button"
                            onClick={() => handleOpenAddSubordinate(desig)}
                            disabled={isArchived}
                            title="Add Subordinate Child in Department"
                            label="Add Subordinate Child in Department"
                          >
                            <Plus aria-hidden="true" />
                          </TableActionButton>
                        }
                        {canManageDesignations &&
                          (isArchived ? (
                            <TableActionButton
                              permission="designations.manage"
                              target={desig}
                              type="button"
                              onClick={() => handleRestore(desig)}
                              title="Restore Designation"
                              label="Restore Designation"
                              tone="success"
                            >
                              <RotateCcw aria-hidden="true" />
                            </TableActionButton>
                          ) : (
                            <TableActionButton
                              permission="designations.manage"
                              target={desig}
                              type="button"
                              onClick={() => {
                                setEditingDesig(desig);
                                setModalOpen(true);
                              }}
                              title="Edit Designation"
                              label="Edit Designation"
                            >
                              <Pencil aria-hidden="true" />
                            </TableActionButton>
                          ))}
                        {canManageDesignations && !isArchived && (
                          <TableActionButton
                            permission="designations.manage"
                            target={desig}
                            type="button"
                            onClick={() => setTargetDeleteDesignation(desig)}
                            title="Remove Designation"
                            label="Remove Designation"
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
            totalCount={desigResponse?.count || 0}
            onPageChange={setPage}
            onPageSizeChange={setPageSize}
            pageSizeOptions={[10, 20, 50, 100]}
          />
        </div>
      )}

      {/* Floating Multi-Select Toolbar */}
      {canManageDesignations && (
        <BatchOperationsBar
          selectedCount={selection.selectedIds.size}
          entityNamePlural="designations"
          onClearSelection={selection.clearSelection}
          onOpenBatchDelete={() => setBatchDeleteOpen(true)}
        />
      )}

      {/* Batch Delete Modal */}
      <BatchDeleteModal
        open={batchDeleteOpen}
        onOpenChange={setBatchDeleteOpen}
        entityTypeLabel="Designations"
        items={selectedItemsForBatch}
        onExecuteBatchDelete={async (items) => {
          return await batchDeleteMutation.mutateAsync({
            data: { items },
          });
        }}
        onSuccess={async () => {
          await refreshDesignations();
          setSelectedIds(new Set());
        }}
      />

      {/* Create / Edit Designation Modal (Standard) */}
      <DesignationModal
        open={modalOpen}
        onOpenChange={setModalOpen}
        designation={editingDesig}
        defaultParentId={defaultParentId}
        defaultDepartmentId={defaultDepartmentId || selectedDepartmentId}
        allDesignations={allDesignationsForChart.length ? allDesignationsForChart : designations}
        defaultBranchId={selectedBranchId || undefined}
        defaultBranchName={
          designations.find((designation) => designation.branchId === selectedBranchId)?.branchName
        }
        onSuccess={refreshDesignations}
      />

      {/* Dedicated Add Subordinate Role Modal */}
      <AddSubordinateModal
        open={subordinateModalOpen}
        onOpenChange={setSubordinateModalOpen}
        parentDesignation={parentForSubordinate}
        branchName={parentForSubordinate?.branchName}
        departmentName={parentForSubordinate?.departmentName}
        onSuccess={refreshDesignations}
      />

      {/* Employee Reassignment Drawer */}
      {reassignDesig && (
        <EmployeeReassignDialog
          open={reassignDrawerOpen}
          onOpenChange={setReassignDrawerOpen}
          entityType="designation"
          sourceEntityId={reassignDesig.id!}
          sourceEntityName={reassignDesig.title || 'Title missing'}
          availableTargets={designations}
          onSuccess={async () => {
            await refreshDesignations();
            setReassignDesig(null);
          }}
        />
      )}
      <DesignationDeleteDialog
        open={Boolean(targetDeleteDesignation)}
        designationTitle={targetDeleteDesignation?.title}
        onOpenChange={(open) => !open && setTargetDeleteDesignation(null)}
        onConfirm={async () => {
          if (targetDeleteDesignation?.id) {
            await handleDeleteDesignation(
              targetDeleteDesignation.id,
              targetDeleteDesignation.concurrencyToken,
            );
            setTargetDeleteDesignation(null);
          }
        }}
      />
    </div>
  );
};
