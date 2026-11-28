import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import { TableActionButton } from '@/components/common/TableActionButton';
import { getErrorStatus } from '@/lib/errorUtils';
import { PermissionButton } from '@/components/auth/PermissionButton';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { usePageSelection } from '@/hooks/usePageSelection';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import React, { useState, useMemo, useRef, useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  Layers,
  Plus,
  Pencil,
  Trash2,
  RotateCcw,
  Check,
  X,
  Loader2,
  LayoutGrid,
  List,
  AlertCircle,
  Camera,
  Users,
  Building2,
  Network,
} from '@/components/ui/icons';
import { useQueryClient } from '@tanstack/react-query';
import {
  useSeyalFeaturesCoreHRDepartmentsGetDepartmentsEndpoint,
  useSeyalFeaturesCoreHRDepartmentsDeleteDepartmentEndpoint,
  useSeyalFeaturesCoreHRDepartmentsRestoreDepartmentEndpoint,
  useSeyalFeaturesCoreHRDepartmentsUpdateDepartmentEndpoint,
  useSeyalFeaturesCoreHRDepartmentsBatchDeleteDepartmentEndpoint,
  useSeyalFeaturesCoreHRProfileImagesUpdateDepartmentImageEndpoint,
  useSeyalFeaturesCoreHRDesignationsGetDesignationsEndpoint,
  getSeyalFeaturesCoreHRDepartmentsGetDepartmentsEndpointQueryKey,
} from '@/api/endpoints/core-hr/core-hr';
import {
  SeyalFeaturesCoreHRDepartmentsDepartmentResponse,
  SeyalFeaturesCoreHRDesignationsDesignationResponse,
} from '@/api/models';
import { Card, CardContent } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Badge } from '@/components/ui/badge';
import { ProfileAvatar } from '@/components/ui/avatar';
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
import { DepartmentModal } from './DepartmentModal';
import { EmployeeReassignDialog } from '../reassign/EmployeeReassignDialog';
import { BatchOperationsBar } from '../batch/BatchOperationsBar';
import { BatchDeleteModal, BatchDeleteItem } from '../batch/BatchDeleteModal';
import { setConcurrencyToken } from '@/api/axios-client';
import { DepartmentDeleteDialog } from './DepartmentDeleteDialog';
import { DepartmentsFilterBar } from './DepartmentsFilterBar';

import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { buildDepartmentsFilter } from './departmentFilters';
import { useDebounce } from '@/hooks/useDebounce';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { usePermissions } from '@/hooks/usePermissions';
import { ViewModeToggle } from '@/components/common/ViewModeToggle';
import { PageHeaderActions } from '@/components/common/PageHeaderActions';
import { useAppStore } from '@/store';

interface DepartmentsTabProps {
  onNavigateToEmployees?: (deptId: string) => void;
}

export const DepartmentsTab: React.FC<DepartmentsTabProps> = ({ onNavigateToEmployees }) => {
  const { inspect, permitted } = useEntityInspector();
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const { can, canAny, check, screen } = usePermissions();
  const canManageDepartments = can('departments.manage');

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
    getParam,
  } = useGridifyUrlParams({
    defaultPageSize: 20,
    defaultOrderBy: 'name asc',
    allowedPageSizes: [10, 20, 50, 100],
    managedFilterKeys: ['branch'],
  });
  const [searchInput, setSearchInput] = useState(searchQuery);
  const debouncedSearch = useDebounce(searchInput, 300);
  useEffect(() => setSearchInput(searchQuery), [searchQuery]);
  useEffect(() => {
    if (debouncedSearch === searchInput && debouncedSearch !== searchQuery)
      setSearch(debouncedSearch);
  }, [debouncedSearch, searchInput, searchQuery, setSearch]);
  const viewMode = useAppStore((state) => state.viewModes['organization.departments'] ?? 'list');
  const setViewMode = useAppStore((state) => state.setViewMode);
  const [includeDeleted, setIncludeDeleted] = useState(false);

  const [batchDeleteOpen, setBatchDeleteOpen] = useState(false);
  const [targetDeleteDepartment, setTargetDeleteDepartment] =
    useState<SeyalFeaturesCoreHRDepartmentsDepartmentResponse | null>(null);

  const [modalOpen, setModalOpen] = useState(false);
  const [editingDept, setEditingDept] =
    useState<SeyalFeaturesCoreHRDepartmentsDepartmentResponse | null>(null);

  const [reassignDrawerOpen, setReassignDrawerOpen] = useState(false);
  const [reassignDept, setReassignDept] =
    useState<SeyalFeaturesCoreHRDepartmentsDepartmentResponse | null>(null);

  const [deptError, setDeptError] = useState<string | null>(null);

  const [inlineEditingId, setInlineEditingId] = useState<string | null>(null);
  const [inlineName, setInlineName] = useState('');
  const [isInlineSaving, setIsInlineSaving] = useState(false);

  const fileInputRef = useRef<HTMLInputElement | null>(null);
  const [activeUploadDeptId, setActiveUploadDeptId] = useState<string | null>(null);

  // null = All Branches
  const selectedBranchId = getParam('branch') || null;
  const departmentsFilter = useMemo(
    () => buildDepartmentsFilter(selectedBranchId, searchQuery),
    [selectedBranchId, searchQuery],
  );

  const { data: deptData, isLoading: isLoadingDepts } =
    useSeyalFeaturesCoreHRDepartmentsGetDepartmentsEndpoint({
      page,
      pageSize,
      filter: departmentsFilter,
      orderBy,
      includeDeleted,
    });

  const { data: desigsData } = useSeyalFeaturesCoreHRDesignationsGetDesignationsEndpoint(
    {
      page: 1,
      pageSize: 200,
      includeDeleted: false,
    },
    { query: { enabled: canAny(['employees.read', 'designations.manage']) } },
  );

  const designations: SeyalFeaturesCoreHRDesignationsDesignationResponse[] = useMemo(() => {
    return desigsData?.data ?? [];
  }, [desigsData]);

  // Map of departmentId -> designation count
  const designationsPerDeptMap = useMemo(() => {
    const map = new Map<string, number>();
    for (const d of designations) {
      if (d.departmentId) {
        map.set(d.departmentId, (map.get(d.departmentId) || 0) + 1);
      }
    }
    return map;
  }, [designations]);

  const departments = useMemo<SeyalFeaturesCoreHRDepartmentsDepartmentResponse[]>(
    () => deptData?.data ?? [],
    [deptData],
  );

  const deleteMutation = useSeyalFeaturesCoreHRDepartmentsDeleteDepartmentEndpoint();
  const restoreMutation = useSeyalFeaturesCoreHRDepartmentsRestoreDepartmentEndpoint();
  const updateMutation = useSeyalFeaturesCoreHRDepartmentsUpdateDepartmentEndpoint();
  const batchDeleteMutation = useSeyalFeaturesCoreHRDepartmentsBatchDeleteDepartmentEndpoint();
  const uploadImageMutation = useSeyalFeaturesCoreHRProfileImagesUpdateDepartmentImageEndpoint();

  const refreshDepartments = async () => {
    const qk =
      typeof getSeyalFeaturesCoreHRDepartmentsGetDepartmentsEndpointQueryKey === 'function'
        ? getSeyalFeaturesCoreHRDepartmentsGetDepartmentsEndpointQueryKey()
        : ['departments'];
    await queryClient.invalidateQueries({ queryKey: qk });
  };

  const processedDepartments = departments;

  const selection = usePageSelection(
    processedDepartments,
    (row) =>
      !row.deletedAt &&
      check('departments.manage', { branchId: row.branchId, departmentId: row.id }).allowed,
    JSON.stringify([page, pageSize, departmentsFilter, includeDeleted, orderBy]),
  );
  const { selectedIds, setSelectedIds } = selection;
  const handleToggleSelect = selection.toggleRow;
  const handleSelectAll = selection.selectPage;

  const handleStartInlineEdit = (dept: SeyalFeaturesCoreHRDepartmentsDepartmentResponse) => {
    if (!check('departments.manage', { branchId: dept.branchId, departmentId: dept.id }).allowed)
      return;
    setInlineEditingId(dept.id!);
    setInlineName(dept.name || '');
  };

  const handleCancelInlineEdit = () => {
    setInlineEditingId(null);
    setInlineName('');
  };

  const handleSaveInlineEdit = async (dept: SeyalFeaturesCoreHRDepartmentsDepartmentResponse) => {
    if (!check('departments.manage', { branchId: dept.branchId, departmentId: dept.id }).allowed)
      return;
    const trimmed = inlineName.trim();
    if (!dept.id || !trimmed) return;
    if (trimmed === dept.name) {
      setInlineEditingId(null);
      return;
    }

    const isDup = departments.some(
      (other) =>
        other.id !== dept.id &&
        other.branchId === dept.branchId &&
        other.name?.toLowerCase() === trimmed.toLowerCase(),
    );
    if (isDup) {
      setDeptError(`A department named "${trimmed}" already exists in this branch.`);
      return;
    }

    setIsInlineSaving(true);
    setDeptError(null);

    if (dept.concurrencyToken) {
      setConcurrencyToken(dept.id, dept.concurrencyToken);
    }

    try {
      await updateMutation.mutateAsync({
        id: dept.id,
        data: { name: trimmed },
      });

      await refreshDepartments();
      setInlineEditingId(null);
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412) {
        await refreshDepartments();
        setDeptError(
          'Department was modified by another administrator. Refreshed with latest data.',
        );
      } else {
        setDeptError(getErrorMessage(err, 'Failed to rename department.'));
      }
    } finally {
      setIsInlineSaving(false);
    }
  };

  const handleDeleteDepartment = async (deptId: string, concurrencyToken?: string) => {
    setDeptError(null);
    if (concurrencyToken) {
      setConcurrencyToken(deptId, concurrencyToken);
    }
    try {
      await deleteMutation.mutateAsync({ id: deptId });
      await refreshDepartments();
      toast.add({
        title: 'Success',
        description: 'Department deleted successfully.',
        type: 'success',
      });
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412) {
        await refreshDepartments();
        setDeptError(
          'Conflict: This item was updated elsewhere. Please refresh to view the latest changes.',
        );
      } else if (getErrorStatus(err) === 409) {
        setDeptError(
          'Cannot delete: Active employees or designations are currently assigned to this department. Reassign them first.',
        );
      } else {
        setDeptError(getErrorMessage(err, 'Failed to remove department.'));
      }
    }
  };

  const handleRestore = async (dept: SeyalFeaturesCoreHRDepartmentsDepartmentResponse) => {
    if (!check('departments.manage', { branchId: dept.branchId, departmentId: dept.id }).allowed)
      return;
    if (!dept.id) return;
    if (dept.concurrencyToken) setConcurrencyToken(dept.id, dept.concurrencyToken);
    try {
      await restoreMutation.mutateAsync({ id: dept.id });
      await queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesCoreHRDepartmentsGetDepartmentsEndpointQueryKey(),
      });
      toast.add({ title: 'Department restored', type: 'success' });
    } catch (err: unknown) {
      toast.add({
        title: 'Restore failed',
        description: getErrorMessage(err, 'Failed to restore department.'),
        type: 'error',
      });
    }
  };

  const handleTriggerUpload = (deptId: string) => {
    const record = departments.find((item) => item.id === deptId);
    if (
      !record ||
      !check('departments.manage', { branchId: record.branchId, departmentId: record.id }).allowed
    )
      return;
    setActiveUploadDeptId(deptId);
    fileInputRef.current?.click();
  };

  const handleFileChange = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file || !activeUploadDeptId) return;
    const record = departments.find((item) => item.id === activeUploadDeptId);
    if (
      !record ||
      !check('departments.manage', { branchId: record.branchId, departmentId: record.id }).allowed
    )
      return;

    try {
      await uploadImageMutation.mutateAsync({
        id: activeUploadDeptId,
        data: { file },
      });
      await refreshDepartments();
    } catch {
      toast.add({ title: 'Upload Failed', description: 'Failed to upload image.', type: 'error' });
    } finally {
      setActiveUploadDeptId(null);
      if (e.target) e.target.value = '';
    }
  };

  const selectedItemsForBatch: BatchDeleteItem[] = useMemo(() => {
    return Array.from(selectedIds)
      .map((id) => {
        const item = departments.find((d) => d.id === id);
        return item
          ? {
              id: item.id!,
              name: item.name || 'Department',
              concurrencyToken: item.concurrencyToken,
            }
          : null;
      })
      .filter(Boolean) as BatchDeleteItem[];
  }, [selectedIds, departments]);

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
            onChange={(mode) => setViewMode('organization.departments', mode)}
            options={[
              { value: 'list', label: 'List', icon: List },
              { value: 'cards', label: 'Cards', icon: LayoutGrid },
            ]}
          />
          {
            <PageHeaderButton
              permission="departments.manage"
              onClick={() => {
                setEditingDept(null);
                setModalOpen(true);
              }}
            >
              <Plus />
              <span>Add Department</span>
            </PageHeaderButton>
          }
        </>
      </PageHeaderActions>

      {deptError && (
        <Alert variant="destructive">
          <AlertCircle className="size-4" />
          <AlertDescription>{deptError}</AlertDescription>
        </Alert>
      )}

      <DepartmentsFilterBar
        includeDeleted={includeDeleted}
        onIncludeDeletedChange={setIncludeDeleted}
        search={searchInput}
        onSearchChange={setSearchInput}
        branchId={selectedBranchId}
        onBranchChange={(value) => setParam('branch', value || null)}
      />

      {/* Main Content */}
      {viewMode === 'cards' && isLoadingDepts ? (
        <div className="flex flex-col items-center justify-center gap-2 py-20 text-muted-foreground">
          <Loader2 className="h-7 w-7 animate-spin text-primary" />
          <p className="text-xs">Loading departments...</p>
        </div>
      ) : viewMode === 'cards' && processedDepartments.length === 0 ? (
        <div className="flex flex-col items-center justify-center rounded-2xl border border-dashed border-border bg-card p-6 py-16 text-center">
          <Layers className="mb-3 h-12 w-12 text-muted-foreground/30" />
          <h4 className="text-sm font-bold text-foreground">No Departments Found</h4>
          <p className="mt-1 max-w-sm text-xs text-muted-foreground">
            {searchQuery
              ? 'No department matches your search criteria.'
              : 'Create organizational business units like Engineering, Operations, and Sales.'}
          </p>
          <PermissionButton
            permission="departments.manage"
            size="sm"
            onClick={() => {
              setEditingDept(null);
              setModalOpen(true);
            }}
            className="mt-4 cursor-pointer gap-1.5 text-xs font-semibold"
          >
            <Plus className="h-3.5 w-3.5" />
            <span>Create First Department</span>
          </PermissionButton>
        </div>
      ) : viewMode === 'cards' ? (
        <div className="grid grid-cols-1 gap-4 md:grid-cols-2 lg:grid-cols-3">
          {processedDepartments.map((dept) => {
            const isSelected = dept.id ? selectedIds.has(dept.id) : false;
            const headcount = dept.employeeCount || 0;
            const desigCount = (dept.id && designationsPerDeptMap.get(dept.id)) || 0;
            const isEditingThis = inlineEditingId === dept.id;
            const isArchived = Boolean(dept.deletedAt);
            const branchDisplayName = dept.branchName || 'Unassigned Branch';

            return (
              <Card
                key={dept.id}
                className={`relative flex flex-col justify-between border-border bg-card shadow-xs transition-all duration-200 hover:border-primary/40 ${
                  isSelected ? 'border-transparent ring-2 ring-primary' : ''
                }`}
              >
                <CardContent className="flex flex-1 flex-col justify-between gap-4 p-5">
                  <div className="flex items-start gap-3">
                    <Checkbox
                      checked={isSelected}
                      disabled={Boolean(dept.deletedAt)}
                      onCheckedChange={() => dept.id && handleToggleSelect(dept.id)}
                      aria-label={`Select ${dept.name}`}
                      className="mt-1 cursor-pointer"
                    />

                    <div className="group relative shrink-0">
                      <ProfileAvatar
                        src={dept.profileImageUrl}
                        name={dept.name}
                        className="size-11 rounded-xl after:rounded-xl"
                      />
                      <button
                        type="button"
                        onClick={() => dept.id && handleTriggerUpload(dept.id)}
                        disabled={isArchived}
                        className="absolute inset-0 flex cursor-pointer items-center justify-center rounded-xl bg-black/60 text-white opacity-0 transition-opacity group-hover:opacity-100"
                        title="Upload Custom Icon"
                      >
                        <Camera className="h-4 w-4" />
                      </button>
                    </div>

                    <div className="min-w-0 flex-1">
                      {isEditingThis ? (
                        <div className="flex items-center gap-1.5">
                          <Input
                            value={inlineName}
                            onChange={(e) => setInlineName(e.target.value)}
                            className="h-8 text-xs font-semibold"
                            autoFocus
                            onKeyDown={(e) => {
                              if (e.key === 'Enter') handleSaveInlineEdit(dept);
                              if (e.key === 'Escape') handleCancelInlineEdit();
                            }}
                            onBlur={() => {
                              if (inlineName.trim() && inlineName.trim() !== dept.name) {
                                handleSaveInlineEdit(dept);
                              } else {
                                handleCancelInlineEdit();
                              }
                            }}
                          />
                          {canManageDepartments && (
                            <Button
                              type="button"
                              variant="ghost"
                              size="icon-xs"
                              onClick={() => handleSaveInlineEdit(dept)}
                              disabled={isInlineSaving}
                              className="h-7 w-7 cursor-pointer text-success hover:text-success/80"
                            >
                              <Check className="h-3.5 w-3.5" />
                            </Button>
                          )}
                          <Button
                            type="button"
                            variant="ghost"
                            size="icon-xs"
                            onClick={handleCancelInlineEdit}
                            className="h-7 w-7 cursor-pointer text-muted-foreground hover:text-foreground"
                          >
                            <X className="h-3.5 w-3.5" />
                          </Button>
                        </div>
                      ) : (
                        <div className="flex items-center gap-1.5">
                          <h4 className="truncate text-sm font-bold text-foreground">
                            <EntityLink type="department" id={dept.id} label={dept.name} />
                          </h4>
                          {isArchived && (
                            <Badge variant="outline" className="text-[10px]">
                              Archived
                            </Badge>
                          )}
                          {
                            <PermissionButton
                              permission="departments.manage"
                              target={{ branchId: dept.branchId, departmentId: dept.id }}
                              type="button"
                              variant="ghost"
                              size="icon-xs"
                              onClick={() => handleStartInlineEdit(dept)}
                              disabled={isArchived}
                              className="h-6 w-6 shrink-0 cursor-pointer text-muted-foreground opacity-60 hover:text-foreground hover:opacity-100"
                              title="Quick Rename"
                              aria-label={`Quick rename ${dept.name}`}
                            >
                              <Pencil className="h-3 w-3" />
                            </PermissionButton>
                          }
                        </div>
                      )}

                      <div className="mt-1 flex items-center gap-1.5">
                        <Badge
                          variant="secondary"
                          className="max-w-full gap-1 truncate border border-border bg-muted/60 px-1.5 py-0 text-[10px] font-medium"
                          title={branchDisplayName}
                        >
                          <Building2 className="h-3 w-3 shrink-0 text-muted-foreground" />
                          <EntityLink
                            type="branch"
                            id={dept.branchId}
                            label={branchDisplayName}
                            className="truncate"
                          />
                        </Badge>
                      </div>
                    </div>
                  </div>

                  {/* Allocation Stats */}
                  <div className="flex items-center justify-between gap-2 border-t border-border pt-3">
                    {!isArchived && (
                      <Button
                        type="button"
                        variant="ghost"
                        size="xs"
                        onClick={() => dept.id && onNavigateToEmployees?.(dept.id)}
                        className="flex h-6 cursor-pointer items-center gap-1.5 px-1 text-xs font-bold text-primary hover:underline"
                      >
                        <Users className="h-3.5 w-3.5 text-primary" />
                        <span>
                          {headcount} {headcount === 1 ? 'Staff' : 'Staff'}
                        </span>
                      </Button>
                    )}

                    <Button
                      type="button"
                      variant="ghost"
                      size="xs"
                      access={screen('/organization/designations')}
                      onClick={() => navigate('/organization/designations')}
                      className="flex h-6 cursor-pointer items-center gap-1 px-1 text-xs font-semibold text-muted-foreground hover:text-foreground"
                    >
                      <Network className="h-3.5 w-3.5 text-primary" />
                      <span>
                        {desigCount} {desigCount === 1 ? 'Role' : 'Roles'}
                      </span>
                    </Button>
                  </div>

                  {/* Action Buttons */}
                  <div className="flex items-center justify-between border-t border-border pt-2">
                    {
                      <PermissionButton
                        permission="departments.manage"
                        target={{ branchId: dept.branchId, departmentId: dept.id }}
                        type="button"
                        variant="ghost"
                        size="xs"
                        disabled={isArchived}
                        onClick={() => {
                          setEditingDept(dept);
                          setModalOpen(true);
                        }}
                        className="h-7 cursor-pointer text-xs text-muted-foreground hover:text-foreground"
                      >
                        <Pencil className="mr-1 h-3 w-3" />
                        <span>Edit Details</span>
                      </PermissionButton>
                    }

                    {canManageDepartments &&
                      (isArchived ? (
                        <PermissionButton
                          permission="departments.manage"
                          target={{ branchId: dept.branchId, departmentId: dept.id }}
                          type="button"
                          variant="ghost"
                          size="icon-xs"
                          onClick={() => handleRestore(dept)}
                          title="Restore Department"
                          className="h-7 w-7 cursor-pointer text-success hover:text-success/80"
                        >
                          <RotateCcw className="h-4 w-4" />
                        </PermissionButton>
                      ) : (
                        <PermissionButton
                          permission="departments.manage"
                          target={{ branchId: dept.branchId, departmentId: dept.id }}
                          type="button"
                          variant="ghost"
                          size="icon-xs"
                          onClick={() => setTargetDeleteDepartment(dept)}
                          title="Remove Department"
                          className="h-7 w-7 cursor-pointer text-muted-foreground hover:text-destructive"
                        >
                          <Trash2 className="h-4 w-4" />
                        </PermissionButton>
                      ))}
                  </div>
                </CardContent>
              </Card>
            );
          })}
        </div>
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
                    aria-label="Select all departments"
                    className="cursor-pointer"
                  />
                </TableHead>
                <TableHead>
                  <SortableTableHead
                    field="name"
                    label="Department Name"
                    sortField={getSortDirection('name') ? 'name' : null}
                    sortDirection={getSortDirection('name')}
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
                <TableHead>Designation Roles</TableHead>
                <TableHead>
                  <SortableTableHead
                    field="employeeCount"
                    label="Staff Allocation"
                    sortField={getSortDirection('employeeCount') ? 'employeeCount' : null}
                    sortDirection={getSortDirection('employeeCount')}
                    onSort={toggleSort}
                  />
                </TableHead>
                <TableHead className="text-right">Actions</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {isLoadingDepts ? (
                <TableRow>
                  <TableCell colSpan={6}>
                    <div className="flex flex-col items-center justify-center gap-2 py-20 text-muted-foreground">
                      <Loader2 className="h-7 w-7 animate-spin text-primary" />
                      <p className="text-xs">Loading departments...</p>
                    </div>
                  </TableCell>
                </TableRow>
              ) : processedDepartments.length === 0 ? (
                <TableRow>
                  <TableCell colSpan={6} className="space-x-1 text-right">
                    <div className="flex flex-col items-center justify-center rounded-2xl border border-dashed border-border bg-card p-6 py-16 text-center">
                      <Layers className="mb-3 h-12 w-12 text-muted-foreground/30" />
                      <h4 className="text-sm font-bold text-foreground">No Departments Found</h4>
                      <p className="mt-1 max-w-sm text-xs text-muted-foreground">
                        {searchQuery
                          ? 'No department matches your search criteria.'
                          : 'Create organizational business units like Engineering, Operations, and Sales.'}
                      </p>
                      <TableActionButton
                        permission="departments.manage"
                        onClick={() => {
                          setEditingDept(null);
                          setModalOpen(true);
                        }}
                        label="Create First Department"
                      >
                        <Plus aria-hidden="true" />
                      </TableActionButton>
                    </div>
                  </TableCell>
                </TableRow>
              ) : null}

              {processedDepartments.map((dept) => {
                const isSelected = dept.id ? selectedIds.has(dept.id) : false;
                const isArchived = Boolean(dept.deletedAt);
                const headcount = dept.employeeCount || 0;
                const desigCount = (dept.id && designationsPerDeptMap.get(dept.id)) || 0;
                const branchDisplayName = dept.branchName || '-';

                return (
                  <TableRow
                    onActivate={
                      dept.id && permitted('department')
                        ? () => inspect('department', dept.id!)
                        : undefined
                    }
                    key={dept.id}
                    className="text-xs transition-colors hover:bg-muted/40"
                  >
                    <TableCell>
                      <Checkbox
                        checked={isSelected}
                        disabled={Boolean(dept.deletedAt)}
                        onCheckedChange={() => dept.id && handleToggleSelect(dept.id)}
                        aria-label={`Select ${dept.name}`}
                        className="cursor-pointer"
                      />
                    </TableCell>
                    <TableCell className="font-bold text-foreground">
                      <div className="flex items-center gap-3">
                        <ProfileAvatar
                          src={dept.profileImageUrl}
                          name={dept.name}
                          className="size-8 rounded-lg after:rounded-lg"
                        />
                        <EntityLink type="department" id={dept.id} label={dept.name} />
                        {isArchived && (
                          <Badge variant="outline" className="text-[10px]">
                            Archived
                          </Badge>
                        )}
                      </div>
                    </TableCell>
                    <TableCell>
                      <Badge
                        variant="secondary"
                        className="gap-1 border border-border bg-muted/60 px-1.5 py-0 text-[10px] font-medium"
                      >
                        <Building2 className="h-3 w-3 shrink-0 text-muted-foreground" />
                        <EntityLink type="branch" id={dept.branchId} label={branchDisplayName} />
                      </Badge>
                    </TableCell>
                    <TableCell>
                      <Badge
                        variant="secondary"
                        className="gap-1 px-2 py-0.5 text-[10px] font-semibold"
                      >
                        <Network className="h-3 w-3 text-primary" />
                        <span>{desigCount} Roles</span>
                      </Badge>
                    </TableCell>
                    <TableCell>
                      <Badge variant="outline" className="text-[10px] font-bold text-primary">
                        {headcount} Employees
                      </Badge>
                    </TableCell>
                    <TableCell className="text-right">
                      <div className="flex items-center justify-end gap-1">
                        {canManageDepartments && (
                          <TableActionButton
                            permission="departments.manage"
                            target={{ branchId: dept.branchId, departmentId: dept.id }}
                            type="button"
                            onClick={() => {
                              setEditingDept(dept);
                              setModalOpen(true);
                            }}
                            disabled={isArchived}
                            title="Edit Department Details"
                            label="Edit Department Details"
                          >
                            <Pencil aria-hidden="true" />
                          </TableActionButton>
                        )}
                        {canManageDepartments &&
                          (isArchived ? (
                            <TableActionButton
                              permission="departments.manage"
                              target={{ branchId: dept.branchId, departmentId: dept.id }}
                              type="button"
                              onClick={() => handleRestore(dept)}
                              title="Restore Department"
                              label="Restore Department"
                              tone="success"
                            >
                              <RotateCcw aria-hidden="true" />
                            </TableActionButton>
                          ) : (
                            <TableActionButton
                              permission="departments.manage"
                              target={{ branchId: dept.branchId, departmentId: dept.id }}
                              type="button"
                              onClick={() => setTargetDeleteDepartment(dept)}
                              title="Remove Department"
                              label="Remove Department"
                              tone="destructive"
                            >
                              <Trash2 aria-hidden="true" />
                            </TableActionButton>
                          ))}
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
            totalCount={deptData?.count || 0}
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
          totalCount={deptData?.count || 0}
          onPageChange={setPage}
          onPageSizeChange={setPageSize}
          pageSizeOptions={[10, 20, 50, 100]}
        />
      )}

      {/* Floating Multi-Select Toolbar */}
      <BatchOperationsBar
        selectedCount={selection.selectedIds.size}
        entityNamePlural="departments"
        onClearSelection={selection.clearSelection}
        onOpenBatchDelete={() => setBatchDeleteOpen(true)}
      />

      {/* Batch Delete Modal */}
      <BatchDeleteModal
        open={batchDeleteOpen}
        onOpenChange={setBatchDeleteOpen}
        entityTypeLabel="Departments"
        items={selectedItemsForBatch}
        onExecuteBatchDelete={async (items) => {
          return await batchDeleteMutation.mutateAsync({
            data: { items },
          });
        }}
        onSuccess={async () => {
          await refreshDepartments();
          setSelectedIds(new Set());
        }}
      />

      {/* Create / Edit Department Modal */}
      <DepartmentModal
        open={modalOpen}
        onOpenChange={setModalOpen}
        department={editingDept}
        defaultBranchId={selectedBranchId || undefined}
        defaultBranchName={
          departments.find((department) => department.branchId === selectedBranchId)?.branchName
        }
        existingDepartments={departments}
        existingNames={departments.map((d) => d.name || '')}
        onSuccess={refreshDepartments}
      />

      {/* Employee Reassignment Drawer */}
      {reassignDept && (
        <EmployeeReassignDialog
          open={reassignDrawerOpen}
          onOpenChange={setReassignDrawerOpen}
          entityType="department"
          sourceEntityId={reassignDept.id!}
          sourceEntityName={reassignDept.name || 'Department'}
          availableTargets={departments}
          onSuccess={async () => {
            await refreshDepartments();
            setReassignDept(null);
          }}
        />
      )}
      <DepartmentDeleteDialog
        open={Boolean(targetDeleteDepartment)}
        departmentName={targetDeleteDepartment?.name}
        onOpenChange={(open) => !open && setTargetDeleteDepartment(null)}
        onConfirm={async () => {
          if (targetDeleteDepartment?.id) {
            await handleDeleteDepartment(
              targetDeleteDepartment.id,
              targetDeleteDepartment.concurrencyToken,
            );
            setTargetDeleteDepartment(null);
          }
        }}
      />
    </div>
  );
};
