import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { TableActionButton } from '@/components/common/TableActionButton';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { NumberInput } from '@/components/common/NumberInput';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { PermissionButton } from '@/components/auth/PermissionButton';
import { WfhPolicyDetailSheet } from './WfhPolicyDetailSheet';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import React, { useMemo, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useQueryClient } from '@tanstack/react-query';
import { LayoutGrid, List, Pencil, Plus, RotateCcw, Trash2 } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import { Switch } from '@/components/ui/switch';
import {
  DialogBody,
  DialogGrid,
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { SearchSelect } from '@/components/common/SearchSelect';

import { getEnumLabel, getFieldOptions } from '@/schema';
import { setConcurrencyToken } from '@/api/axios-client';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { MONTH_OPTIONS } from '@/lib/dateOptions';
import { invalidateWfhBalances } from './wfhBalanceUtils';
import { usePermissions } from '@/hooks/usePermissions';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { ViewModeToggle } from '@/components/common/ViewModeToggle';
import { PageHeaderActions } from '@/components/common/PageHeaderActions';
import { FilterBar, FilterSelect, IncludeDeletedToggle } from '@/components/common/filters';
import { useAppStore } from '@/store';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import {
  getSeyalFeaturesAttendanceWfhGetWfhPolicyEndpointQueryOptions,
  getSeyalFeaturesAttendanceWfhGetWfhPolicyEndpointQueryKey,
  useSeyalFeaturesAttendanceWfhRestoreWfhPolicyEndpoint,
  getSeyalFeaturesAttendanceWfhListWfhPoliciesEndpointQueryKey,
  useSeyalFeaturesAttendanceWfhListWfhPoliciesEndpoint,
  useSeyalFeaturesAttendanceWfhCreateWfhPolicyEndpoint,
  useSeyalFeaturesAttendanceWfhUpdateWfhPolicyEndpoint,
  useSeyalFeaturesAttendanceWfhDeleteWfhPolicyEndpoint,
} from '@/api/endpoints/attendance-wfh/attendance-wfh';
import type { SeyalFeaturesAttendanceWfhWfhPolicyResponse } from '@/api/models/seyalFeaturesAttendanceWfhWfhPolicyResponse';

const { loadBranchOptions } = createLookupLoaders(LookupContext.WfhPolicyFilter);

type PolicyForm = {
  branchId: string | null;
  isEnabled: boolean;
  period: string;
  resetMonth: string;
  allottedDays: string;
  allowHalfDay: boolean;
  minimumNoticeDays: string;
  allowConsecutiveDaysLimit: string;
  requireManagerApproval: boolean;
};
const emptyForm: PolicyForm = {
  branchId: null,
  isEnabled: true,
  period: 'Monthly',
  resetMonth: '1',
  allottedDays: '0',
  allowHalfDay: true,
  minimumNoticeDays: '0',
  allowConsecutiveDaysLimit: '',
  requireManagerApproval: true,
};

export const WfhPoliciesTab: React.FC = () => {
  const [searchParams, setSearchParams] = useSearchParams();
  const queryClient = useQueryClient();
  const { can, check } = usePermissions();
  const canManage = can('attendance.manage');
  const periods = useMemo(() => getFieldOptions('WfhPolicies', 'period'), []);
  const setViewMode = useAppStore((state) => state.setViewMode);
  const viewMode = useAppStore((state) => state.viewModes['attendance.wfh-policies'] ?? 'list');
  const page = Math.max(1, Number(searchParams.get('wfhPage')) || 1);
  const pageSize = [10, 20, 50, 100].includes(Number(searchParams.get('wfhPageSize')))
    ? Number(searchParams.get('wfhPageSize'))
    : 20;
  const branchFilter = searchParams.get('wfhBranch') || '';
  const branchScope = searchParams.get('wfhBranchScope') || 'all';
  const enabledFilter = searchParams.get('wfhEnabled') || 'all';
  const includeDeleted = searchParams.get('wfhIncludeDeleted') === 'true';
  const periodFilter = searchParams.get('wfhPeriod') || 'all';
  const updateParam = (key: string, value: string) => {
    setSearchParams((previous) => {
      const next = new URLSearchParams(previous);
      if (key !== 'wfhPage') next.delete('wfhPage');
      if (value === 'all') next.delete(key);
      else next.set(key, value);
      return next;
    });
  };
  const filter = useMemo(() => {
    const builder = createResourceQueryBuilder('WfhPolicies');
    let hasCondition = false;
    const and = () => {
      if (hasCondition) builder.and();
      hasCondition = true;
    };
    if (branchScope === 'organization') {
      builder.addResourceCondition('branchId', ConditionalOperator.Equal, 'null');
      hasCondition = true;
    } else if (branchScope === 'branch' && branchFilter) {
      builder.addResourceCondition('branchId', ConditionalOperator.Equal, branchFilter);
      hasCondition = true;
    }
    if (enabledFilter !== 'all') {
      and();
      builder.addResourceCondition(
        'isEnabled',
        ConditionalOperator.Equal,
        enabledFilter === 'enabled',
      );
    }
    if (periodFilter !== 'all') {
      and();
      builder.addResourceCondition('period', ConditionalOperator.Equal, periodFilter);
    }
    return builder.build().filter;
  }, [branchFilter, branchScope, enabledFilter, periodFilter]);
  const { data, isLoading, isError, refetch } =
    useSeyalFeaturesAttendanceWfhListWfhPoliciesEndpoint({
      includeDeleted,
      page,
      pageSize,
      orderBy: 'branchName asc',
      filter,
    });
  const create = useSeyalFeaturesAttendanceWfhCreateWfhPolicyEndpoint();
  const update = useSeyalFeaturesAttendanceWfhUpdateWfhPolicyEndpoint();
  const remove = useSeyalFeaturesAttendanceWfhDeleteWfhPolicyEndpoint();
  const restore = useSeyalFeaturesAttendanceWfhRestoreWfhPolicyEndpoint();
  const [restoring, setRestoring] = useState<SeyalFeaturesAttendanceWfhWfhPolicyResponse | null>(
    null,
  );
  const [open, setOpen] = useState(false);
  const [editing, setEditing] = useState<SeyalFeaturesAttendanceWfhWfhPolicyResponse | null>(null);
  const [deleting, setDeleting] = useState<SeyalFeaturesAttendanceWfhWfhPolicyResponse | null>(
    null,
  );
  const [initialForm, setInitialForm] = useState<PolicyForm>(emptyForm);
  const [form, setForm] = useState<PolicyForm>(emptyForm);
  const [saving, setSaving] = useState(false);
  const policies = data?.data ?? [];
  const reload = () => {
    const [path] = getSeyalFeaturesAttendanceWfhListWfhPoliciesEndpointQueryKey();
    return Promise.all([
      queryClient.invalidateQueries({
        predicate: ({ queryKey: [key] }) =>
          typeof key === 'string' && (key === path || key.startsWith(`${path}/`)),
      }),
      invalidateWfhBalances(queryClient),
    ]);
  };
  const [loadingEdit, setLoadingEdit] = useState(false);
  const openPolicy = (id: string) =>
    setSearchParams((previous) => {
      const next = new URLSearchParams(previous);
      next.set('wfhPolicy', id);
      return next;
    });
  const beginEdit = async (selectedPolicy?: SeyalFeaturesAttendanceWfhWfhPolicyResponse) => {
    if (
      !check(
        'attendance.manage',
        selectedPolicy
          ? { branchId: selectedPolicy.branchId, global: !selectedPolicy.branchId }
          : undefined,
      ).allowed
    )
      return;
    let policy = selectedPolicy;
    if (selectedPolicy?.id) {
      setLoadingEdit(true);
      try {
        policy = await queryClient.fetchQuery(
          getSeyalFeaturesAttendanceWfhGetWfhPolicyEndpointQueryOptions(
            selectedPolicy.id,
            { includeDeleted: false },
            {
              query: { staleTime: 0 },
            },
          ),
        );
      } catch (error) {
        toast.add({
          title: 'Could not load policy',
          description: getErrorMessage(error),
          type: 'error',
        });
        return;
      } finally {
        setLoadingEdit(false);
      }
    }
    setEditing(policy ?? null);
    const initial = policy
      ? {
          branchId: policy.branchId ?? null,
          isEnabled: policy.isEnabled ?? true,
          period: policy.period ?? 'Monthly',
          resetMonth: String(policy.resetMonth ?? 1),
          allottedDays: String(policy.allottedDays ?? 0),
          allowHalfDay: policy.allowHalfDay ?? true,
          minimumNoticeDays: String(policy.minimumNoticeDays ?? 0),
          allowConsecutiveDaysLimit:
            policy.allowConsecutiveDaysLimit == null
              ? ''
              : String(policy.allowConsecutiveDaysLimit),
          requireManagerApproval: policy.requireManagerApproval ?? true,
        }
      : { ...emptyForm };
    setInitialForm(initial);
    setForm(initial);
    setOpen(true);
  };
  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!MONTH_OPTIONS.some((month) => month.value === form.resetMonth)) return;
    const payload = {
      branchId: form.branchId,
      isEnabled: form.isEnabled,
      period: form.period as 'Monthly' | 'Yearly',
      resetMonth: Number(form.resetMonth),
      allottedDays: Number(form.allottedDays),
      allowHalfDay: form.allowHalfDay,
      minimumNoticeDays: Number(form.minimumNoticeDays),
      allowConsecutiveDaysLimit: form.allowConsecutiveDaysLimit
        ? Number(form.allowConsecutiveDaysLimit)
        : null,
      requireManagerApproval: form.requireManagerApproval,
    };
    setSaving(true);
    try {
      if (editing?.id) {
        setConcurrencyToken(editing.id, editing.concurrencyToken);
        await update.mutateAsync({ id: editing.id, data: payload });
      } else await create.mutateAsync({ data: payload });
      await reload();
      setOpen(false);
      toast.add({
        title: editing ? 'Policy updated' : 'Policy created',
        description: 'WFH policy settings were saved.',
        type: 'success',
      });
    } catch (error) {
      toast.add({
        title: 'Could not save policy',
        description: getErrorMessage(error),
        type: 'error',
      });
    } finally {
      setSaving(false);
    }
  };
  const deletePolicy = async () => {
    if (!deleting?.id) return;
    setConcurrencyToken(deleting.id, deleting.concurrencyToken);
    try {
      await remove.mutateAsync({ id: deleting.id });
      await reload();
      setDeleting(null);
      toast.add({
        title: 'Policy removed',
        description: 'The WFH policy was removed.',
        type: 'success',
      });
    } catch (error) {
      toast.add({
        title: 'Could not remove policy',
        description: getErrorMessage(error),
        type: 'error',
      });
    }
  };
  const restorePolicy = async () => {
    if (!restoring?.id || !restoring.concurrencyToken) return;
    const id = restoring.id;
    setConcurrencyToken(id, restoring.concurrencyToken);
    try {
      await restore.mutateAsync({ id });
      setRestoring(null);
      await Promise.all([
        reload(),
        queryClient.invalidateQueries({
          queryKey: getSeyalFeaturesAttendanceWfhGetWfhPolicyEndpointQueryKey(id),
        }),
      ]);
      toast.add({
        title: 'Policy restored',
        description: 'The WFH policy is available again.',
        type: 'success',
      });
    } catch (error) {
      toast.add({
        title: 'Could not restore policy',
        description: getErrorMessage(error),
        type: 'error',
      });
      await Promise.all([
        reload(),
        queryClient.invalidateQueries({
          queryKey: getSeyalFeaturesAttendanceWfhGetWfhPolicyEndpointQueryKey(id),
        }),
      ]);
    }
  };
  const policyActions = (policy: SeyalFeaturesAttendanceWfhWfhPolicyResponse) => {
    return policy.deletedAt ? (
      <TableActionButton
        permission="attendance.manage"
        target={{ branchId: policy.branchId, global: !policy.branchId }}
        disabled={!policy.id || !policy.concurrencyToken || restore.isPending}
        onClick={() => setRestoring(policy)}
        label="Restore"
        tone="success"
      >
        <RotateCcw aria-hidden="true" />
      </TableActionButton>
    ) : (
      <>
        <TableActionButton
          disabled={loadingEdit}
          access={check('attendance.manage', {
            branchId: policy.branchId,
            global: !policy.branchId,
          })}
          onClick={() => beginEdit(policy)}
          label="Edit policy"
        >
          <Pencil aria-hidden="true" />
        </TableActionButton>
        <TableActionButton
          permission="attendance.manage"
          target={{ branchId: policy.branchId, global: !policy.branchId }}
          onClick={() => setDeleting(policy)}
          label="Delete policy"
          tone="destructive"
        >
          <Trash2 aria-hidden="true" />
        </TableActionButton>
      </>
    );
  };
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: JSON.stringify(form) !== JSON.stringify(initialForm),
    disabled: saving,
    onClose: () => setOpen(false),
    active: open,
  });
  return (
    <div className="space-y-4">
      <PageHeaderActions>
        <ViewModeToggle
          value={viewMode}
          onChange={(mode) => setViewMode('attendance.wfh-policies', mode)}
          options={[
            { value: 'list', label: 'List', icon: List },
            { value: 'cards', label: 'Cards', icon: LayoutGrid },
          ]}
        />
        {
          <PageHeaderButton
            permission="attendance.manage"
            disabled={loadingEdit}
            onClick={() => beginEdit()}
          >
            <Plus />
            Add Policy
          </PageHeaderButton>
        }
      </PageHeaderActions>
      <FilterBar
        className="gap-3"
        actions={
          <IncludeDeletedToggle
            id="show-deleted-wfh-policies"
            checked={includeDeleted}
            onCheckedChange={(checked) =>
              updateParam('wfhIncludeDeleted', checked ? 'true' : 'all')
            }
          />
        }
      >
        <FilterSelect
          value={branchScope}
          onValueChange={(value) => updateParam('wfhBranchScope', value)}
          options={[
            { value: 'all', label: 'All branches' },
            { value: 'organization', label: 'Organization-wide' },
            { value: 'branch', label: 'Specific branch' },
          ]}
          aria-label="Branch scope"
        />
        {branchScope === 'branch' && (
          <SearchSelect
            value={branchFilter || null}
            onValueChange={(value) => updateParam('wfhBranch', value || 'all')}
            defaultOption={{ value: null, label: 'Choose branch' }}
            loadOptions={loadBranchOptions}
            initialOption={
              branchFilter
                ? {
                    value: branchFilter,
                    label:
                      policies.find((policy) => policy.branchId === branchFilter)?.branchName ||
                      'Selected branch',
                  }
                : null
            }
            placeholder="Select branch"
            className="w-56"
          />
        )}
        <FilterSelect
          value={enabledFilter}
          onValueChange={(value) => updateParam('wfhEnabled', value)}
          options={[
            { value: 'all', label: 'All statuses' },
            { value: 'enabled', label: 'Enabled' },
            { value: 'disabled', label: 'Disabled' },
          ]}
          aria-label="Status"
          width="w-36"
        />
        <FilterSelect
          value={periodFilter}
          onValueChange={(value) => updateParam('wfhPeriod', value)}
          options={[{ value: 'all', label: 'All periods' }, ...periods]}
          aria-label="Period"
          width="w-36"
        />
      </FilterBar>
      {isLoading ? (
        <div className="rounded-xl border border-border p-5 text-sm text-muted-foreground">
          Loading policies…
        </div>
      ) : isError ? (
        <NetworkUnavailable title="Could not load policies" onRetry={() => refetch()} />
      ) : policies.length === 0 ? (
        <div className="rounded-xl border border-dashed border-border p-8 text-center text-sm text-muted-foreground">
          No WFH policies found.
        </div>
      ) : viewMode === 'list' ? (
        <div className="overflow-hidden rounded-xl border border-border bg-card">
          <Table>
            <TableHeader className="bg-muted/40">
              <TableRow className="text-[11px] font-semibold tracking-wider text-muted-foreground uppercase">
                <TableHead>Branch</TableHead>
                <TableHead>Quota</TableHead>
                <TableHead>Notice</TableHead>
                <TableHead>Consecutive limit</TableHead>
                <TableHead>Manager approval</TableHead>
                <TableHead>Status</TableHead>
                <TableHead className="text-right">Actions</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {policies.map((policy) => (
                <TableRow
                  key={policy.id}
                  className="text-xs"
                  onActivate={policy.id ? () => openPolicy(policy.id!) : undefined}
                >
                  <TableCell className="py-3 font-semibold">
                    <EntityLink
                      type="branch"
                      id={policy.branchId}
                      label={
                        policy.branchId
                          ? policy.branchName || 'Branch policy'
                          : 'Organization default'
                      }
                    />
                  </TableCell>
                  <TableCell className="py-3">
                    {policy.allottedDays} days /{' '}
                    {getEnumLabel('WfhPolicies', 'period', policy.period ?? '')} ·{' '}
                    {policy.allowHalfDay ? 'Half days' : 'Full days'}
                    {policy.period === 'Yearly' && (
                      <p className="text-xs text-muted-foreground">
                        Resets in{' '}
                        {MONTH_OPTIONS.find((month) => month.value === String(policy.resetMonth))
                          ?.label ?? '-'}
                      </p>
                    )}
                  </TableCell>
                  <TableCell className="py-3">{policy.minimumNoticeDays} day(s)</TableCell>
                  <TableCell className="py-3">
                    {policy.allowConsecutiveDaysLimit ?? 'None'}
                  </TableCell>
                  <TableCell className="py-3">
                    {policy.requireManagerApproval ? 'Required' : 'Not required'}
                  </TableCell>
                  <TableCell className="py-3">
                    {policy.deletedAt ? 'Deleted' : policy.isEnabled ? 'Enabled' : 'Disabled'}
                  </TableCell>
                  <TableCell className="py-3 text-right">
                    <div className="flex justify-end gap-1">{policyActions(policy)}</div>
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </div>
      ) : (
        <div className="grid gap-3 lg:grid-cols-2">
          {policies.map((policy) => (
            <article key={policy.id} className="rounded-xl border border-border bg-card p-4">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div>
                  <div className="flex items-center gap-2">
                    <h3 className="font-semibold">
                      <EntityLink
                        type="branch"
                        id={policy.branchId}
                        label={
                          policy.branchId
                            ? policy.branchName || 'Branch policy'
                            : 'Organization default'
                        }
                      />
                    </h3>
                    <span
                      className={
                        !policy.deletedAt && policy.isEnabled
                          ? 'text-xs font-medium text-success'
                          : 'text-xs font-medium text-muted-foreground'
                      }
                    >
                      {policy.deletedAt ? 'Deleted' : policy.isEnabled ? 'Enabled' : 'Disabled'}
                    </span>
                  </div>
                  <p className="mt-1 text-sm text-muted-foreground">
                    {policy.allottedDays} days per{' '}
                    {getEnumLabel('WfhPolicies', 'period', policy.period ?? '')} ·{' '}
                    {policy.allowHalfDay ? 'Half days allowed' : 'Full days only'}
                  </p>
                  {policy.period === 'Yearly' && (
                    <p className="text-sm text-muted-foreground">
                      Resets in{' '}
                      {MONTH_OPTIONS.find((month) => month.value === String(policy.resetMonth))
                        ?.label ?? '-'}
                    </p>
                  )}
                </div>
                <Button
                  variant="ghost"
                  size="sm"
                  disabled={!policy.id}
                  onClick={() => policy.id && openPolicy(policy.id)}
                >
                  View details
                </Button>
                <div className="flex gap-1">{policyActions(policy)}</div>
              </div>
              <div className="mt-3 grid grid-cols-2 gap-2 text-xs text-muted-foreground">
                <span>Notice: {policy.minimumNoticeDays} day(s)</span>
                <span>Consecutive limit: {policy.allowConsecutiveDaysLimit ?? 'None'}</span>
                <span>
                  Manager approval: {policy.requireManagerApproval ? 'Required' : 'Not required'}
                </span>
              </div>
            </article>
          ))}
        </div>
      )}
      <WfhPolicyDetailSheet
        policyId={searchParams.get('wfhPolicy')}
        onOpenChange={(open) => {
          if (!open)
            setSearchParams((previous) => {
              const next = new URLSearchParams(previous);
              next.delete('wfhPolicy');
              return next;
            });
        }}
        onRestore={canManage ? setRestoring : undefined}
        restorePending={restore.isPending}
        onEdit={
          canManage
            ? (policy) => {
                setSearchParams((previous) => {
                  const next = new URLSearchParams(previous);
                  next.delete('wfhPolicy');
                  return next;
                });
                void beginEdit(policy);
              }
            : undefined
        }
      />
      <GridifyPagination
        page={page}
        pageSize={pageSize}
        totalCount={data?.count ?? 0}
        onPageChange={(value) => updateParam('wfhPage', String(value))}
        onPageSizeChange={(value) => updateParam('wfhPageSize', String(value))}
      />
      <Dialog open={open} onOpenChange={handleOpenChange}>
        <DialogContent layout="two-column">
          <DialogHeader>
            <DialogTitle>{editing ? 'Edit WFH policy' : 'Create WFH policy'}</DialogTitle>
          </DialogHeader>
          <form onSubmit={submit} className="dialog-form">
            <DialogBody>
              <div className="space-y-1.5">
                <Label htmlFor="wfh-policy-branch">Policy scope</Label>
                <SearchSelect
                  id="wfh-policy-branch"
                  value={form.branchId}
                  onValueChange={(value) => setForm((old) => ({ ...old, branchId: value || null }))}
                  defaultOption={{
                    value: null,
                    label: 'Organization-wide default',
                    disabled: !check('attendance.manage', { global: true }).allowed,
                  }}
                  loadOptions={createLookupLoaders(LookupContext.WfhPolicyTarget).loadBranchOptions}
                  initialOption={
                    form.branchId
                      ? { value: form.branchId, label: editing?.branchName || 'Selected branch' }
                      : null
                  }
                  placeholder="Organization-wide default or choose branch"
                  className="w-full"
                />
              </div>
              <DialogGrid columns={2} className="gap-3">
                <div className="grid gap-1.5 text-sm">
                  <Label htmlFor="wfh-policy-period">Allocation period</Label>
                  <Select
                    value={form.period}
                    onValueChange={(value) =>
                      value && setForm((old) => ({ ...old, period: value }))
                    }
                  >
                    <SelectTrigger id="wfh-policy-period">
                      <SelectValue>
                        {periods.find((option) => option.value === form.period)?.label ??
                          'Select period'}
                      </SelectValue>
                    </SelectTrigger>
                    <SelectContent>
                      {periods.map((option) => (
                        <SelectItem key={option.value} value={option.value}>
                          {option.label}
                        </SelectItem>
                      ))}
                    </SelectContent>
                  </Select>
                </div>
                {form.period === 'Yearly' && (
                  <div className="grid gap-1.5 text-sm">
                    <Label htmlFor="wfh-policy-reset-month">Reset month</Label>
                    <Select
                      value={form.resetMonth}
                      onValueChange={(value) =>
                        value && setForm((old) => ({ ...old, resetMonth: value }))
                      }
                    >
                      <SelectTrigger id="wfh-policy-reset-month">
                        <SelectValue placeholder="Select month">
                          {MONTH_OPTIONS.find((month) => month.value === form.resetMonth)?.label}
                        </SelectValue>
                      </SelectTrigger>
                      <SelectContent>
                        {MONTH_OPTIONS.map((month) => (
                          <SelectItem key={month.value} value={month.value}>
                            {month.label}
                          </SelectItem>
                        ))}
                      </SelectContent>
                    </Select>
                  </div>
                )}
                <div className="grid gap-1.5 text-sm">
                  <Label htmlFor="wfh-policy-allotted">Allotted days</Label>
                  <NumberInput
                    id="wfh-policy-allotted"
                    min="0"
                    step="0.5"
                    value={form.allottedDays}
                    onChange={(event) =>
                      setForm((old) => ({ ...old, allottedDays: event.target.value }))
                    }
                  />
                </div>
                <div className="grid gap-1.5 text-sm">
                  <Label htmlFor="wfh-policy-notice">Minimum notice days</Label>
                  <NumberInput
                    id="wfh-policy-notice"
                    min="0"
                    step="1"
                    value={form.minimumNoticeDays}
                    onChange={(event) =>
                      setForm((old) => ({ ...old, minimumNoticeDays: event.target.value }))
                    }
                  />
                </div>
                <div className="grid gap-1.5 text-sm">
                  <Label htmlFor="wfh-policy-consecutive">Consecutive day limit</Label>
                  <NumberInput
                    id="wfh-policy-consecutive"
                    min="1"
                    step="1"
                    placeholder="No limit"
                    value={form.allowConsecutiveDaysLimit}
                    onChange={(event) =>
                      setForm((old) => ({ ...old, allowConsecutiveDaysLimit: event.target.value }))
                    }
                  />
                </div>
              </DialogGrid>
              <DialogGrid columns={2} className="gap-3">
                {(
                  [
                    ['isEnabled', 'Policy enabled'],
                    ['allowHalfDay', 'Allow half-day requests'],
                    ['requireManagerApproval', 'Require manager approval'],
                  ] as const
                ).map(([key, label]) => (
                  <div
                    key={key}
                    className="flex items-center justify-between rounded-lg border border-border px-3 py-2"
                  >
                    <Label htmlFor={`wfh-${key}`}>{label}</Label>
                    <Switch
                      id={`wfh-${key}`}
                      checked={form[key]}
                      onCheckedChange={(checked) => setForm((old) => ({ ...old, [key]: checked }))}
                    />
                  </div>
                ))}
              </DialogGrid>
            </DialogBody>
            <DialogFooter>
              <Button type="button" variant="outline" onClick={requestClose}>
                Cancel
              </Button>
              <PermissionButton
                permission="attendance.manage"
                type="submit"
                disabled={
                  saving ||
                  !form.allottedDays ||
                  Number(form.allottedDays) < 0 ||
                  !form.minimumNoticeDays
                }
              >
                {saving ? 'Saving…' : 'Save policy'}
              </PermissionButton>
            </DialogFooter>
          </form>
          {discardDialog}
        </DialogContent>
      </Dialog>
      <ConfirmDialog
        open={Boolean(restoring)}
        onOpenChange={(value) => {
          if (!value) setRestoring(null);
        }}
        title="Restore WFH policy?"
        description={`Restore ${restoring?.branchName || 'the organization-wide default'} policy with its saved allowance and rules? Restoration is unavailable if an active policy already exists for this scope.`}
        confirmLabel="Restore policy"
        variant="default"
        isLoading={restore.isPending}
        onConfirm={restorePolicy}
      />
      <ConfirmDialog
        open={Boolean(deleting)}
        onOpenChange={(value) => {
          if (!value) setDeleting(null);
        }}
        title="Remove WFH policy?"
        description="Employees in this scope will no longer use this policy."
        confirmLabel="Remove policy"
        isLoading={remove.isPending}
        onConfirm={deletePolicy}
      />
    </div>
  );
};
