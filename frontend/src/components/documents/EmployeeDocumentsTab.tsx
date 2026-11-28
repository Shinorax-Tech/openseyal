import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { allAccess, capability, unknown, type AccessDecision } from '@/lib/access/permissions';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { useSearchParams } from 'react-router-dom';
import { useTabState } from '@/hooks/useTabState';
import { useDebouncedUrlSearch } from '@/hooks/useDebouncedUrlSearch';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import {
  Table,
  TableHeader,
  TableBody,
  TableRow,
  TableHead,
  TableCell,
} from '@/components/ui/table';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { useMemo, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { FileText, Upload } from '@/components/ui/icons';
import { addDays, format } from 'date-fns';
import {
  seyalFeaturesFilesAttachmentsBatchDeleteFilesEndpoint,
  seyalFeaturesFilesAttachmentsBatchVerifyDocumentEndpoint,
  useSeyalFeaturesFilesAttachmentsGetFilesEndpoint,
} from '@/api/endpoints/file-management/file-management';
import type { SeyalFeaturesFilesAttachmentsFileResponse } from '@/api/models/seyalFeaturesFilesAttachmentsFileResponse';
import type { SeyalDomainEnumsVerificationStatus } from '@/api/models/seyalDomainEnumsVerificationStatus';
import { usePageSelection } from '@/hooks/usePageSelection';
import { Checkbox } from '@/components/ui/checkbox';
import { Spinner } from '@/components/ui/spinner';
import { Empty, EmptyDescription } from '@/components/ui/empty';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { PageHeader } from '@/components/common/PageHeader';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';
import { getEnumLabel, getFieldOptions } from '@/schema';
import { PageHeaderActions } from '@/components/common/PageHeaderActions';
import { PageTabs } from '@/components/common/PageTabs';
import {
  FilterBar,
  FilterDateRange,
  FilterSearch,
  FilterSelect,
  IncludeDeletedToggle,
} from '@/components/common/filters';
import { SearchSelect } from '@/components/common/SearchSelect';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { BatchOperationsBar } from '@/components/organization/batch/BatchOperationsBar';
import { Button } from '@/components/ui/button';
import { Card, CardContent } from '@/components/ui/card';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { toast } from '@/components/ui/toast';
import { usePermissions } from '@/hooks/usePermissions';
import { DeleteAttachmentAction } from './DeleteAttachmentAction';
import {
  DocumentPreviewDialog,
  DocumentUploadDialog,
  purposeOptions,
  StatusBadge,
} from './EmployeeDocumentDialogs';

import { EmployeeDocumentChecklist } from './EmployeeDocumentChecklist';
import { invalidateDocuments } from './documentQueries';

const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(LookupContext.FileFilter);

const statusOptions = getFieldOptions('Files', 'verificationStatus');
const pageSizes = [10, 20, 50, 100];

function buildFilesFilter(values: {
  search?: string;
  branch?: string;
  department?: string;
  purpose?: string;
  status?: string;
  createdFrom?: string;
  createdTo?: string;
  employeeId?: string;
  expiryFrom?: string;
  expiryTo?: string;
  queue?: boolean;
}) {
  const builder = createResourceQueryBuilder('Files');
  let hasCondition = false;
  const add = (
    field:
      | 'employeeId'
      | 'branchId'
      | 'departmentId'
      | 'purpose'
      | 'verificationStatus'
      | 'createdAt'
      | 'expiryDate',
    op: ConditionalOperator,
    value: string,
  ) => {
    if (hasCondition) builder.and();
    builder.addResourceCondition(field, op, value, false);
    hasCondition = true;
  };
  const search = values.search?.trim();
  if (search) {
    builder
      .startGroup()
      .addResourceCondition('name', ConditionalOperator.Contains, search, false)
      .or()
      .addResourceCondition('employeeName', ConditionalOperator.Contains, search, false)
      .or()
      .addResourceCondition('employeeCode', ConditionalOperator.Contains, search, false)
      .endGroup();
    hasCondition = true;
  }
  if (values.employeeId) add('employeeId', ConditionalOperator.Equal, values.employeeId);
  if (values.branch) add('branchId', ConditionalOperator.Equal, values.branch);
  if (values.department) add('departmentId', ConditionalOperator.Equal, values.department);
  if (values.purpose) add('purpose', ConditionalOperator.Equal, values.purpose);
  if (values.status) add('verificationStatus', ConditionalOperator.Equal, values.status);
  if (values.createdFrom)
    add('createdAt', ConditionalOperator.GreaterThanOrEqual, values.createdFrom);
  if (values.createdTo)
    add('createdAt', ConditionalOperator.LessThanOrEqual, `${values.createdTo}T23:59:59`);
  if (values.expiryFrom)
    add('expiryDate', ConditionalOperator.GreaterThanOrEqual, values.expiryFrom);
  if (values.expiryTo) add('expiryDate', ConditionalOperator.LessThanOrEqual, values.expiryTo);
  if (values.queue) {
    if (hasCondition) builder.and();
    builder.addResourceCondition('verificationStatus', ConditionalOperator.Equal, 'Unverified');
  }
  return builder.build().filter;
}

function fileRows(data: unknown): SeyalFeaturesFilesAttachmentsFileResponse[] {
  return Array.isArray(data) ? (data as SeyalFeaturesFilesAttachmentsFileResponse[]) : [];
}

interface DocumentsListProps {
  employeeId?: string;
  employeeName?: string;
  allowUpload?: boolean;
  uploadAccess?: AccessDecision;
  selfService?: boolean;
  compact?: boolean;
  stickyPagination?: boolean;
}

export function EmployeeDocumentsList({
  employeeId,
  employeeName,
  allowUpload = false,
  uploadAccess,
  selfService = false,
  compact = false,
  stickyPagination = false,
}: DocumentsListProps) {
  const queryClient = useQueryClient();
  const { check } = usePermissions();
  const effectiveUploadAccess =
    uploadAccess ??
    (selfService ? { allowed: true, status: 'allowed' as const } : check('employees.manage'));
  const [, setSearchParams] = useSearchParams();
  const state = useGridifyUrlParams({
    defaultPageSize: 20,
    defaultOrderBy: 'createdAt desc',
    allowedPageSizes: pageSizes,
    searchKey: 'q',
    managedFilterKeys: [
      'branch',
      'dept',
      'purpose',
      'status',
      'from',
      'to',
      'expiryDays',
      'includeDeleted',
    ],
  });
  const branchId = state.getParam('branch') || '';
  const departmentId = state.getParam('dept') || '';
  const purpose = state.getParam('purpose') || '';
  const status = state.getParam('status') || '';
  const includeDeleted = state.getParam('includeDeleted') === 'true';
  const activeTab = useTabState({
    storageKey: 'employee-documents',
    tabs: ['queue', 'all', 'expiring'],
    defaultTab: selfService || compact ? 'all' : 'queue',
    enabled: !selfService && !compact,
  });
  const expiryDays = Number(state.getParam('expiryDays') || 30);
  const [searchInput, setSearchInput] = useDebouncedUrlSearch('q');
  const [uploadOpen, setUploadOpen] = useState(false);
  const [previewFile, setPreviewFile] = useState<SeyalFeaturesFilesAttachmentsFileResponse | null>(
    null,
  );
  const [deleteOpen, setDeleteOpen] = useState(false);
  const [batchNotes, setBatchNotes] = useState('');
  const [batchRejectOpen, setBatchRejectOpen] = useState(false);
  const [batchBusy, setBatchBusy] = useState(false);
  const [from, to] = [state.getParam('from') || '', state.getParam('to') || ''];
  const isQueueTab = !selfService && !compact && activeTab === 'queue';

  const dateToday = format(new Date(), 'yyyy-MM-dd');
  const expirationEnd = format(addDays(new Date(), expiryDays), 'yyyy-MM-dd');
  const filter = useMemo(
    () =>
      buildFilesFilter({
        search: state.search,
        branch: branchId,
        department: departmentId,
        purpose,
        status: isQueueTab ? undefined : status,
        createdFrom: from,
        createdTo: to,
        employeeId,
        queue: isQueueTab,
        expiryFrom: !selfService && !compact && activeTab === 'expiring' ? dateToday : undefined,
        expiryTo: !selfService && !compact && activeTab === 'expiring' ? expirationEnd : undefined,
      }),
    [
      state.search,
      branchId,
      departmentId,
      purpose,
      status,
      from,
      to,
      employeeId,
      selfService,
      compact,
      activeTab,
      isQueueTab,
      dateToday,
      expirationEnd,
    ],
  );
  const query = useSeyalFeaturesFilesAttachmentsGetFilesEndpoint({
    page: state.page,
    pageSize: state.pageSize,
    includeDeleted,
    filter: filter || undefined,
    orderBy: state.orderBy || 'createdAt desc',
  });
  const rows = fileRows(query.data?.data);
  const canReview = !selfService;
  const selection = usePageSelection(
    rows,
    (row) =>
      Boolean(
        row.id &&
        row.concurrencyToken &&
        !row.deletedAt &&
        (row.canVerify || row.canReject || row.canDelete),
      ),
    JSON.stringify([
      employeeId,
      selfService,
      compact,
      activeTab,
      state.page,
      state.pageSize,
      filter,
      state.orderBy,
      includeDeleted,
    ]),
  );
  const selected = selection.selectedRows;
  const selectedCurrent = selected;
  const verifyAccess = allAccess(
    selectedCurrent.map((row) =>
      row ? capability(row.canVerify, row.verifyDenialReason) : unknown(),
    ),
  );
  const rejectAccess = allAccess(
    selectedCurrent.map((row) =>
      row ? capability(row.canReject, row.rejectDenialReason) : unknown(),
    ),
  );
  const deleteAccess = allAccess(
    selectedCurrent.map((row) =>
      row ? capability(row.canDelete, row.deleteDenialReason) : unknown(),
    ),
  );
  const onFileDeleted = (id: string) => {
    selection.toggleRow(id, false);
    setPreviewFile((current) => (current?.id === id ? null : current));
  };

  const reviewBatch = async (statusValue: 'Verified' | 'Rejected', notes?: string) => {
    if (!(statusValue === 'Verified' ? verifyAccess : rejectAccess).allowed) return;
    const items = selectedCurrent.filter(
      (item): item is SeyalFeaturesFilesAttachmentsFileResponse =>
        Boolean(item?.id && item.concurrencyToken),
    );
    if (items.length !== selected.length) return;
    if (!items.length) return;
    setBatchBusy(true);
    try {
      const response = await seyalFeaturesFilesAttachmentsBatchVerifyDocumentEndpoint({
        items: items.map((item) => ({
          id: item.id,
          ifMatch: item.concurrencyToken,
          status: statusValue as SeyalDomainEnumsVerificationStatus,
          verificationNotes: statusValue === 'Rejected' ? notes : undefined,
        })),
      });
      const failedCount = response.failed?.length || 0;
      toast.add({
        title: failedCount ? 'Some documents need another review' : 'Documents updated',
        description: failedCount
          ? `${failedCount} of ${items.length} documents could not be updated.`
          : undefined,
        type: failedCount ? 'warning' : 'success',
      });
      selection.clearSelection();
      setBatchRejectOpen(false);
      setBatchNotes('');
      await invalidateDocuments(queryClient);
    } catch {
      toast.add({
        title: 'Batch review failed',
        description: 'Refresh the list and try again.',
        type: 'error',
      });
    } finally {
      setBatchBusy(false);
    }
  };

  const deleteBatch = async () => {
    if (!deleteAccess.allowed) return;
    const items = selectedCurrent.filter(
      (item): item is SeyalFeaturesFilesAttachmentsFileResponse =>
        Boolean(item?.id && item.concurrencyToken),
    );
    if (items.length !== selected.length) return;
    if (!items.length) return;
    setBatchBusy(true);
    try {
      const response = await seyalFeaturesFilesAttachmentsBatchDeleteFilesEndpoint({
        items: items.map((item) => ({ id: item.id, ifMatch: item.concurrencyToken })),
      });
      const failedCount = response.failed?.length || 0;
      toast.add({
        title: failedCount ? 'Some documents were not deleted' : 'Documents deleted',
        description: failedCount
          ? `${failedCount} of ${items.length} documents could not be deleted.`
          : undefined,
        type: failedCount ? 'warning' : 'success',
      });
      selection.clearSelection();
      setDeleteOpen(false);
      await invalidateDocuments(queryClient);
    } catch {
      toast.add({
        title: 'Delete failed',
        description: 'Refresh the list and try again.',
        type: 'error',
      });
    } finally {
      setBatchBusy(false);
    }
  };

  const changeTab = (value: string) => {
    setSearchParams(
      (previous) => {
        const next = new URLSearchParams(previous);
        next.set('tab', value);
        next.set('page', '1');
        if (value === 'queue') next.delete('status');
        return next;
      },
      { replace: true },
    );
  };
  return (
    <div className="flex flex-1 flex-col gap-5">
      {selfService || compact ? (
        <PageHeader
          title="Documents"
          actions={
            <PageHeaderButton access={effectiveUploadAccess} onClick={() => setUploadOpen(true)}>
              <Upload />
              Upload document
            </PageHeaderButton>
          }
        />
      ) : (
        <PageHeaderActions>
          <PageHeaderButton access={effectiveUploadAccess} onClick={() => setUploadOpen(true)}>
            <Upload />
            Upload document
          </PageHeaderButton>
        </PageHeaderActions>
      )}
      {employeeId && (
        <EmployeeDocumentChecklist
          employeeId={employeeId}
          employeeName={employeeName}
          selfService={selfService}
        />
      )}
      {!selfService && !compact && (
        <PageTabs
          value={activeTab}
          onValueChange={changeTab}
          tabs={[
            { value: 'queue', label: 'Approval queue' },
            { value: 'all', label: 'All Documents' },
            { value: 'expiring', label: 'Expiring Documents' },
          ]}
        />
      )}
      <FilterBar
        actions={
          !selfService &&
          !compact && (
            <IncludeDeletedToggle
              id="include-deleted-files"
              checked={includeDeleted}
              onCheckedChange={(checked) =>
                state.setParam('includeDeleted', checked ? 'true' : null)
              }
            />
          )
        }
      >
        <FilterSearch
          value={searchInput}
          onValueChange={setSearchInput}
          placeholder="Search documents or employees..."
        />
        {!selfService && !compact && (
          <>
            <SearchSelect
              value={branchId || null}
              onValueChange={(value) => state.setParams({ branch: value, dept: null })}
              loadOptions={loadBranchOptions}
              placeholder="All branches"
              defaultOption={{ value: null, label: 'All branches' }}
              triggerClassName="w-44"
            />
            <SearchSelect
              value={departmentId || null}
              onValueChange={(value) => state.setParam('dept', value)}
              loadOptions={(text, signal) => loadDepartmentOptions(text, signal, branchId || null)}
              placeholder="All departments"
              defaultOption={{ value: null, label: 'All departments' }}
              disabled={!branchId}
              triggerClassName="w-44"
            />
          </>
        )}
        <FilterSelect
          value={purpose || 'all'}
          onValueChange={(value) => state.setParam('purpose', value === 'all' ? null : value)}
          options={[{ value: 'all', label: 'All categories' }, ...purposeOptions]}
          placeholder="Category"
          aria-label="Document category"
        />
        {!isQueueTab && (
          <FilterSelect
            value={status || 'all'}
            onValueChange={(value) => state.setParam('status', value === 'all' ? null : value)}
            options={[{ value: 'all', label: 'All statuses' }, ...statusOptions]}
            placeholder="Status"
            aria-label="Verification status"
          />
        )}
        {!selfService && !compact && activeTab === 'expiring' && (
          <FilterSelect
            value={String(expiryDays)}
            onValueChange={(value) => state.setParam('expiryDays', value)}
            options={[
              { value: '30', label: 'Next 30 days' },
              { value: '60', label: 'Next 60 days' },
              { value: '90', label: 'Next 90 days' },
            ]}
            aria-label="Expiry range"
          />
        )}
        <FilterDateRange
          dateFrom={from || null}
          dateTo={to || null}
          onChange={(dateFrom, dateTo) => state.setParams({ from: dateFrom, to: dateTo })}
          placeholder="Upload date"
        />
      </FilterBar>
      <Card className={stickyPagination ? 'overflow-clip' : undefined}>
        <CardContent className="p-0">
          <Table className="w-full text-sm">
            <TableHeader>
              <TableRow className="border-b text-left text-xs text-muted-foreground">
                {canReview && (
                  <TableHead className="w-10 p-3">
                    <Checkbox
                      aria-label="Select all documents"
                      checked={selection.allSelected}
                      indeterminate={selection.someSelected}
                      disabled={!selection.hasEligibleRows}
                      onCheckedChange={selection.selectPage}
                    />
                  </TableHead>
                )}
                <TableHead className="p-3">
                  <SortableTableHead
                    field="name"
                    label="Document"
                    sortField={state.getSortDirection('name') ? 'name' : null}
                    sortDirection={state.getSortDirection('name')}
                    onSort={state.toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                {!selfService && (
                  <TableHead className="p-3">
                    <SortableTableHead
                      field="employeeName"
                      label="Employee"
                      sortField={state.getSortDirection('employeeName') ? 'employeeName' : null}
                      sortDirection={state.getSortDirection('employeeName')}
                      onSort={state.toggleSort}
                      className="h-7 px-0 text-xs font-semibold"
                    />
                  </TableHead>
                )}
                <TableHead className="p-3">
                  <SortableTableHead
                    field="purpose"
                    label="Category"
                    sortField={state.getSortDirection('purpose') ? 'purpose' : null}
                    sortDirection={state.getSortDirection('purpose')}
                    onSort={state.toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="p-3">
                  <SortableTableHead
                    field="verificationStatus"
                    label="Status"
                    sortField={
                      state.getSortDirection('verificationStatus') ? 'verificationStatus' : null
                    }
                    sortDirection={state.getSortDirection('verificationStatus')}
                    onSort={state.toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="p-3">
                  <SortableTableHead
                    field="createdAt"
                    label="Uploaded"
                    sortField={state.getSortDirection('createdAt') ? 'createdAt' : null}
                    sortDirection={state.getSortDirection('createdAt')}
                    onSort={state.toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="p-3">
                  <SortableTableHead
                    field="expiryDate"
                    label="Expiry"
                    sortField={state.getSortDirection('expiryDate') ? 'expiryDate' : null}
                    sortDirection={state.getSortDirection('expiryDate')}
                    onSort={state.toggleSort}
                    className="h-7 px-0 text-xs font-semibold"
                  />
                </TableHead>
                <TableHead className="p-3 text-right">Actions</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {query.isPending || query.isError || rows.length === 0 ? (
                <TableRow>
                  <TableCell colSpan={6 + Number(canReview) + Number(!selfService)}>
                    {query.isPending ? (
                      <div role="status" className="flex items-center justify-center gap-2 p-6">
                        <Spinner />
                        Loading documents…
                      </div>
                    ) : query.isError ? (
                      <Alert variant="destructive">
                        <AlertDescription>Could not load documents.</AlertDescription>
                      </Alert>
                    ) : (
                      <Empty>
                        <EmptyDescription>No documents found.</EmptyDescription>
                      </Empty>
                    )}
                  </TableCell>
                </TableRow>
              ) : (
                rows.map((row) => {
                  const expired = row.expiryDate && row.expiryDate < dateToday;
                  return (
                    <TableRow
                      key={row.id}
                      className="border-b last:border-0"
                      onActivate={() => setPreviewFile(row)}
                    >
                      {canReview && (
                        <TableCell className="p-3">
                          <Checkbox
                            aria-label={`Select ${row.name}`}
                            checked={Boolean(row.id && selection.selectedIds.has(row.id))}
                            disabled={
                              !row.id ||
                              !row.concurrencyToken ||
                              Boolean(row.deletedAt) ||
                              !(row.canVerify || row.canReject || row.canDelete)
                            }
                            onCheckedChange={(checked) =>
                              row.id && selection.toggleRow(row.id, checked)
                            }
                          />
                        </TableCell>
                      )}
                      <TableCell className="max-w-56 p-3">
                        <span className="flex max-w-full items-center gap-2 text-left">
                          <FileText className="size-4 shrink-0 text-muted-foreground" />
                          <span className="truncate">{row.name}</span>
                        </span>
                        {row.requirementName && (
                          <p className="mt-1 text-xs text-muted-foreground">
                            {row.requirementName}
                          </p>
                        )}
                        {row.verificationNotes && row.verificationStatus === 'Rejected' && (
                          <p className="mt-1 text-xs text-destructive">{row.verificationNotes}</p>
                        )}
                      </TableCell>
                      {!selfService && (
                        <TableCell className="p-3">
                          <EntityLink
                            type="employee"
                            id={row.employeeId}
                            label={row.employeeName || '-'}
                          />
                          <span className="block text-xs text-muted-foreground">
                            <EntityLink
                              type="employee"
                              id={row.employeeId}
                              label={row.employeeCode}
                            />
                          </span>
                        </TableCell>
                      )}
                      <TableCell className="p-3">
                        {row.purpose ? getEnumLabel('Files', 'purpose', row.purpose) : '-'}
                      </TableCell>
                      <TableCell className="p-3">
                        <StatusBadge status={row.verificationStatus} />
                      </TableCell>
                      <TableCell className="p-3">
                        {row.createdAt ? format(new Date(row.createdAt), 'PP') : '-'}
                      </TableCell>
                      <TableCell className={`p-3 ${expired ? 'font-medium text-destructive' : ''}`}>
                        {row.expiryDate || '-'}
                        {expired ? ' · Expired' : ''}
                      </TableCell>
                      <TableCell className="p-3 text-right">
                        <DeleteAttachmentAction file={row} onDeleted={onFileDeleted} />
                      </TableCell>
                    </TableRow>
                  );
                })
              )}
            </TableBody>
          </Table>
          <GridifyPagination
            sticky={stickyPagination}
            className={stickyPagination ? 'bg-card' : undefined}
            page={state.page}
            pageSize={state.pageSize}
            totalCount={query.data?.count || 0}
            onPageChange={state.setPage}
            onPageSizeChange={state.setPageSize}
          />
        </CardContent>
      </Card>
      <BatchOperationsBar
        selectedCount={selected.length}
        onClearSelection={() => selection.clearSelection()}
        deleteAccess={deleteAccess}
        onOpenBatchDelete={() => setDeleteOpen(true)}
        entityNamePlural="documents"
        customActions={
          <>
            <Button
              size="xs"
              variant="secondary"
              disabled={batchBusy}
              access={verifyAccess}
              onClick={() => void reviewBatch('Verified')}
            >
              Verify selected
            </Button>
            <Button
              size="xs"
              variant="outline"
              disabled={batchBusy}
              access={rejectAccess}
              onClick={() => setBatchRejectOpen(true)}
            >
              Reject selected
            </Button>
          </>
        }
      />
      <DocumentUploadDialog
        open={uploadOpen && effectiveUploadAccess.allowed}
        onOpenChange={setUploadOpen}
        employeeId={employeeId}
        employeeName={employeeName}
        selfService={selfService}
        allowEmployeeSelection={!selfService && allowUpload && !employeeId}
        onUploaded={() => void invalidateDocuments(queryClient)}
      />
      <DocumentPreviewDialog
        file={previewFile}
        onOpenChange={(open) => !open && setPreviewFile(null)}
        canReview={canReview}
        onReviewed={() => void query.refetch()}
        onDeleted={onFileDeleted}
      />
      <Dialog open={deleteOpen} onOpenChange={setDeleteOpen}>
        <DialogContent layout="one-column">
          <DialogHeader>
            <DialogTitle>Delete selected documents?</DialogTitle>
          </DialogHeader>
          <DialogBody>
            <p className="text-sm text-muted-foreground">
              This will remove {selected.length} selected document records.
            </p>
          </DialogBody>
          <DialogFooter>
            <Button variant="outline" onClick={() => setDeleteOpen(false)}>
              Cancel
            </Button>
            <Button
              variant="destructive"
              disabled={batchBusy}
              access={deleteAccess}
              onClick={() => void deleteBatch()}
            >
              {batchBusy ? 'Deleting…' : 'Delete documents'}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
      <Dialog open={batchRejectOpen} onOpenChange={setBatchRejectOpen}>
        <DialogContent layout="one-column">
          <DialogHeader>
            <DialogTitle>Reject selected documents</DialogTitle>
          </DialogHeader>
          <DialogBody>
            <div className="space-y-2">
              <Label htmlFor="batch-rejection-note">Reason</Label>
              <Textarea
                id="batch-rejection-note"
                value={batchNotes}
                onChange={(event) => setBatchNotes(event.target.value)}
                maxLength={1024}
              />
            </div>
          </DialogBody>
          <DialogFooter>
            <Button variant="outline" onClick={() => setBatchRejectOpen(false)}>
              Cancel
            </Button>
            <Button
              variant="destructive"
              disabled={batchBusy || !batchNotes.trim()}
              access={rejectAccess}
              onClick={() => void reviewBatch('Rejected', batchNotes.trim())}
            >
              Reject documents
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}

export function MyDocumentsPanel({ employeeId }: { employeeId: string }) {
  return <EmployeeDocumentsList employeeId={employeeId} allowUpload selfService />;
}

export function EmployeeDocumentsSubTab({
  employeeId,
  employeeName,
  uploadAccess,
}: {
  employeeId: string;
  employeeName?: string;
  uploadAccess?: AccessDecision;
}) {
  const permissions = usePermissions();
  return (
    <EmployeeDocumentsList
      employeeId={employeeId}
      employeeName={employeeName}
      uploadAccess={uploadAccess}
      allowUpload={permissions.can('employees.manage')}
      compact
      stickyPagination
    />
  );
}

export function EmployeeDocumentsTab() {
  const permissions = usePermissions();
  return <EmployeeDocumentsList allowUpload={permissions.can('employees.manage')} />;
}
