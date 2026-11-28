import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { NumberInput } from '@/components/common/NumberInput';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { ResignationPolicyRow } from './ResignationPolicyRow';
import { useMemo, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { Plus } from '@/components/ui/icons';
import {
  getSeyalFeaturesCoreHRResignationsPoliciesGetResignationPolicyEndpointQueryOptions,
  getSeyalFeaturesCoreHRResignationsPoliciesGetResignationPolicyEndpointQueryKey,
  getSeyalFeaturesCoreHRResignationsPoliciesGetResignationPoliciesEndpointQueryKey,
  seyalFeaturesCoreHRResignationsPoliciesCreateResignationPolicyEndpoint,
  seyalFeaturesCoreHRResignationsPoliciesDeleteResignationPolicyEndpoint,
  seyalFeaturesCoreHRResignationsPoliciesUpdateResignationPolicyEndpoint,
  useSeyalFeaturesCoreHRResignationsPoliciesGetResignationPoliciesEndpoint,
} from '@/api/endpoints/resignations/resignations';
import type { SeyalFeaturesCoreHRResignationsPoliciesResignationPolicyResponse } from '@/api/models';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { SearchSelect } from '@/components/common/SearchSelect';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { usePermissions } from '@/hooks/usePermissions';
import { Button } from '@/components/ui/button';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Label } from '@/components/ui/label';
import { toast } from '@/components/ui/toast';
import { FilterBar } from '@/components/common/filters';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { PageHeader } from '@/components/common/PageHeader';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { getErrorMessage } from '@/lib/errorUtils';

export function ResignationPoliciesView() {
  const { check } = usePermissions();
  const client = useQueryClient();
  const url = useGridifyUrlParams({
    defaultPageSize: 15,
    allowedPageSizes: [10, 15, 25, 50],
    defaultOrderBy: 'branchName asc',
  });
  const branchId = url.getParam('branch') || '';
  const [editing, setEditing] =
    useState<SeyalFeaturesCoreHRResignationsPoliciesResignationPolicyResponse | null>(null);
  const [dialogOpen, setDialogOpen] = useState(false);
  const [deleteTarget, setDeleteTarget] =
    useState<SeyalFeaturesCoreHRResignationsPoliciesResignationPolicyResponse | null>(null);
  const [requiredNoticeDays, setRequiredNoticeDays] = useState('');
  const [policyBranchId, setPolicyBranchId] = useState<string | null>(null);
  const [policyBranchName, setPolicyBranchName] = useState('');
  const builder = useMemo(() => {
    const query = createResourceQueryBuilder('ResignationPolicies');
    if (branchId) query.addResourceCondition('branchId', ConditionalOperator.Equal, branchId);
    return query.build().filter;
  }, [branchId]);
  const query = useSeyalFeaturesCoreHRResignationsPoliciesGetResignationPoliciesEndpoint({
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy || undefined,
    filter: builder,
  });
  const [isSaving, setIsSaving] = useState(false);
  const [loadingEdit, setLoadingEdit] = useState<string | null>(null);
  const changeView = (update: () => void) => {
    if (loadingEdit || isSaving) return;
    setEditing(null);
    update();
  };

  const refresh = (id?: string) =>
    Promise.all([
      client.invalidateQueries({
        queryKey:
          getSeyalFeaturesCoreHRResignationsPoliciesGetResignationPoliciesEndpointQueryKey(),
      }),
      ...(id
        ? [
            client.invalidateQueries({
              queryKey:
                getSeyalFeaturesCoreHRResignationsPoliciesGetResignationPolicyEndpointQueryKey(id),
            }),
          ]
        : []),
    ]);
  const startCreate = () => {
    setEditing(null);
    setRequiredNoticeDays('');
    setPolicyBranchId(null);
    setPolicyBranchName('');
    setDialogOpen(true);
  };
  const startEdit = async (
    selectedPolicy: SeyalFeaturesCoreHRResignationsPoliciesResignationPolicyResponse,
  ) => {
    if (
      !selectedPolicy.id ||
      loadingEdit ||
      editing ||
      isSaving ||
      !check('resignations.manage', {
        branchId: selectedPolicy.branchId,
        global: !selectedPolicy.branchId,
      }).allowed
    )
      return;
    setLoadingEdit(selectedPolicy.id);
    try {
      const policy = await client.fetchQuery(
        getSeyalFeaturesCoreHRResignationsPoliciesGetResignationPolicyEndpointQueryOptions(
          selectedPolicy.id,
          { query: { staleTime: 0 } },
        ),
      );
      setEditing(policy);
      setRequiredNoticeDays(String(policy.requiredNoticeDays ?? 0));
      setPolicyBranchId(policy.branchId || null);
      setPolicyBranchName(policy.branchName || '');
    } catch (error) {
      toast.add({
        title: 'Could not load policy',
        description: getErrorMessage(error),
        type: 'error',
      });
    } finally {
      setLoadingEdit(null);
    }
  };

  const save = async () => {
    if (
      isSaving ||
      !requiredNoticeDays.trim() ||
      (editing &&
        (!editing.id ||
          !editing.concurrencyToken ||
          !check('resignations.manage', {
            branchId: editing.branchId,
            global: !editing.branchId,
          }).allowed)) ||
      !check('resignations.manage', { branchId: policyBranchId, global: !policyBranchId }).allowed
    )
      return;
    const days = Number(requiredNoticeDays);
    if (!Number.isInteger(days) || days < 0 || days > 3650) return;
    setIsSaving(true);
    try {
      const data = { branchId: policyBranchId, requiredNoticeDays: days };
      if (editing?.id)
        await seyalFeaturesCoreHRResignationsPoliciesUpdateResignationPolicyEndpoint(
          editing.id,
          data,
          { headers: { 'If-Match': editing.concurrencyToken || '' } },
        );
      else await seyalFeaturesCoreHRResignationsPoliciesCreateResignationPolicyEndpoint(data);
      await refresh(editing?.id);
      setDialogOpen(false);
      setEditing(null);
      toast.add({ title: 'Policy saved', description: 'Notice policy updated.', type: 'success' });
    } catch (error: unknown) {
      toast.add({
        title: 'Could not save policy',
        description: getErrorMessage(error, 'Please try again.'),
        type: 'error',
      });
    } finally {
      setIsSaving(false);
    }
  };
  const remove = async () => {
    if (
      !check('resignations.manage', {
        branchId: deleteTarget?.branchId,
        global: !deleteTarget?.branchId,
      }).allowed
    )
      return;
    if (!deleteTarget?.id || !deleteTarget.concurrencyToken) return false;
    try {
      await seyalFeaturesCoreHRResignationsPoliciesDeleteResignationPolicyEndpoint(
        deleteTarget.id,
        { headers: { 'If-Match': deleteTarget.concurrencyToken || '' } },
      );
      await refresh(deleteTarget.id);
      setDeleteTarget(null);
      toast.add({
        title: 'Policy deleted',
        description: 'Notice policy removed.',
        type: 'success',
      });
    } catch (error: unknown) {
      toast.add({
        title: 'Could not delete policy',
        description: getErrorMessage(error, 'Please try again.'),
        type: 'error',
      });
      return false;
    }
  };
  const rows = query.data?.data ?? [];
  const invalidNoticeDays =
    !requiredNoticeDays.trim() ||
    !Number.isInteger(Number(requiredNoticeDays)) ||
    Number(requiredNoticeDays) < 0 ||
    Number(requiredNoticeDays) > 3650;

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      requiredNoticeDays !== (editing ? String(editing.requiredNoticeDays ?? 0) : '') ||
      policyBranchId !== (editing?.branchId || null),
    disabled: isSaving,
    onClose: () => setDialogOpen(false),
    active: dialogOpen,
  });
  return (
    <div className="flex flex-1 flex-col gap-5">
      <PageHeader
        title="Resignation Policies"
        actions={
          <PageHeaderButton
            disabled={Boolean(loadingEdit) || Boolean(editing) || isSaving}
            onClick={startCreate}
          >
            <Plus />
            Add policy
          </PageHeaderButton>
        }
      />
      <FilterBar>
        <SearchSelect
          value={branchId || null}
          onValueChange={(value) => changeView(() => url.setParam('branch', value))}
          disabled={Boolean(loadingEdit) || isSaving}
          loadOptions={createLookupLoaders(LookupContext.ResignationPolicyFilter).loadBranchOptions}
          initialOption={
            branchId
              ? {
                  value: branchId,
                  label:
                    rows.find((row) => row.branchId === branchId)?.branchName || 'Selected branch',
                }
              : null
          }
          placeholder="All branches"
          defaultOption={{ value: null, label: 'All branches' }}
          searchPlaceholder="Search branches…"
          triggerClassName="w-44"
        />
      </FilterBar>
      {query.isError ? (
        <p role="alert" className="text-sm text-destructive">
          Could not load resignation policies.
        </p>
      ) : null}
      <div className="overflow-x-auto rounded-xl border border-border bg-card">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>
                <SortableTableHead
                  field="branchName"
                  label="Scope"
                  sortField={url.getSortDirection('branchName') ? 'branchName' : null}
                  sortDirection={url.getSortDirection('branchName')}
                  onSort={(field, multiSort) => changeView(() => url.toggleSort(field, multiSort))}
                />
              </TableHead>
              <TableHead>
                <SortableTableHead
                  field="requiredNoticeDays"
                  label="Required notice"
                  sortField={
                    url.getSortDirection('requiredNoticeDays') ? 'requiredNoticeDays' : null
                  }
                  sortDirection={url.getSortDirection('requiredNoticeDays')}
                  onSort={(field, multiSort) => changeView(() => url.toggleSort(field, multiSort))}
                />
              </TableHead>
              <TableHead className="text-right">Actions</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {query.isLoading && (
              <TableRow>
                <TableCell
                  colSpan={3}
                  className="py-10 text-center text-muted-foreground"
                  role="status"
                >
                  Loading notice policies…
                </TableCell>
              </TableRow>
            )}
            {rows.map((row) => (
              <ResignationPolicyRow
                key={row.id}
                policy={row}
                editor={
                  editing && editing.id === row.id
                    ? {
                        policy: editing,
                        branchId: policyBranchId,
                        branchName: policyBranchName,
                        noticeDays: requiredNoticeDays,
                        isSaving,
                        invalidNoticeDays,
                        onBranchChange: (value) => {
                          setPolicyBranchId(value);
                          setPolicyBranchName(value ? 'Selected branch' : '');
                        },
                        onNoticeDaysChange: setRequiredNoticeDays,
                        onSave: () => void save(),
                        onCancel: () => setEditing(null),
                      }
                    : null
                }
                loading={loadingEdit === row.id}
                disabled={Boolean(loadingEdit) || Boolean(editing) || isSaving}
                onEdit={() => void startEdit(row)}
                onDelete={() => setDeleteTarget(row)}
              />
            ))}
            {!rows.length && !query.isLoading ? (
              <TableRow>
                <TableCell colSpan={3} className="py-10 text-center text-muted-foreground">
                  No notice policies found.
                </TableCell>
              </TableRow>
            ) : null}
          </TableBody>
        </Table>
        <GridifyPagination
          page={url.page}
          pageSize={url.pageSize}
          totalCount={query.data?.count ?? 0}
          onPageChange={(page) => changeView(() => url.setPage(page))}
          onPageSizeChange={(pageSize) => changeView(() => url.setPageSize(pageSize))}
          pageSizeOptions={[10, 15, 25, 50]}
        />
      </div>
      <Dialog open={dialogOpen} onOpenChange={handleOpenChange}>
        <DialogContent layout="two-column">
          <DialogHeader>
            <DialogTitle>Add notice policy</DialogTitle>
            <DialogDescription>Set the required notice period in days.</DialogDescription>
          </DialogHeader>
          <DialogBody>
            <div className="space-y-4">
              <div className="space-y-2">
                <Label>Branch</Label>
                <SearchSelect
                  value={policyBranchId}
                  onValueChange={(value) => {
                    setPolicyBranchId(value);
                    setPolicyBranchName(value ? 'Selected branch' : '');
                  }}
                  loadOptions={
                    createLookupLoaders(LookupContext.ResignationPolicyTarget).loadBranchOptions
                  }
                  initialOption={
                    policyBranchId ? { value: policyBranchId, label: policyBranchName } : null
                  }
                  placeholder="Organization default"
                  defaultOption={{ value: null, label: 'Organization default' }}
                  searchPlaceholder="Search branches…"
                  triggerClassName="w-full"
                  disabled={isSaving}
                />
              </div>
              <div className="space-y-2">
                <Label htmlFor="required-notice-days">Required notice days</Label>
                <NumberInput
                  id="required-notice-days"
                  min={0}
                  max={3650}
                  value={requiredNoticeDays}
                  disabled={isSaving}
                  onChange={(event) => setRequiredNoticeDays(event.target.value)}
                />
              </div>
            </div>
          </DialogBody>
          <DialogFooter>
            <Button variant="outline" onClick={requestClose} disabled={isSaving}>
              Cancel
            </Button>
            <Button
              disabled={isSaving || invalidNoticeDays}
              access={check('resignations.manage', {
                branchId: policyBranchId,
                global: !policyBranchId,
              })}
              onClick={() => void save()}
            >
              {isSaving ? 'Saving…' : 'Save policy'}
            </Button>
          </DialogFooter>
          {discardDialog}
        </DialogContent>
      </Dialog>
      <ConfirmDialog
        open={Boolean(deleteTarget)}
        onOpenChange={(open) => !open && setDeleteTarget(null)}
        title="Delete notice policy?"
        description={`Remove the notice policy for ${deleteTarget?.branchName || 'the organization default'}?`}
        confirmLabel="Delete policy"
        onConfirm={remove}
      />
    </div>
  );
}
