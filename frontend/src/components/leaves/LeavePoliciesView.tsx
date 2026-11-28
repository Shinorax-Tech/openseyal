import { useTabState } from '@/hooks/useTabState';
import { PageTabs } from '@/components/common/PageTabs';
import { EarnedPolicyView } from './earned/EarnedPolicyView';
import type { ReactNode } from 'react';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import { TableActionButton } from '@/components/common/TableActionButton';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { MONTH_OPTIONS } from '@/lib/dateOptions';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { useEffect, useMemo, useRef, useState } from 'react';
import { LeavePolicyEditRow } from './LeavePolicyEditRow';
import { CalendarOff, Plus, Trash2, Pencil, Loader2, RotateCcw } from '@/components/ui/icons';
import { LeavePolicyModal, LeavePolicyFormData } from './LeavePolicyModal';
import { useQueryClient } from '@tanstack/react-query';
import {
  useSeyalFeaturesLeaveManagementLeavePoliciesListLeavePoliciesEndpoint,
  useSeyalFeaturesLeaveManagementLeavePoliciesCreateLeavePolicyEndpoint,
  seyalFeaturesLeaveManagementLeavePoliciesGetLeavePolicyEndpoint,
  seyalFeaturesLeaveManagementLeavePoliciesUpdateLeavePolicyEndpoint,
  seyalFeaturesLeaveManagementLeavePoliciesDeleteLeavePolicyEndpoint,
  seyalFeaturesLeaveManagementLeavePoliciesRestoreLeavePolicyEndpoint,
  getSeyalFeaturesLeaveManagementLeavePoliciesListLeavePoliciesEndpointQueryKey,
  getSeyalFeaturesLeaveManagementLeavePoliciesGetLeavePolicyEndpointQueryKey,
} from '../../api/endpoints/leave-policies/leave-policies';
import { getEnumLabel, getFieldOptions } from '../../schema';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { Badge } from '@/components/ui/badge';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import {
  FilterBar,
  FilterDateRange,
  FilterNumberInput,
  FilterSearch,
  FilterSelect,
  IncludeDeletedToggle,
} from '@/components/common/filters';
import { SearchSelect } from '@/components/common/SearchSelect';

import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { errorStatus } from './leaveUtils';
import { usePermissions } from '@/hooks/usePermissions';
import { PageHeader } from '@/components/common/PageHeader';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import type { SeyalFeaturesLeaveManagementLeavePoliciesLeavePolicyResponse as Policy } from '@/api/models';

const { loadBranchOptions } = createLookupLoaders(LookupContext.LeavePolicyFilter);

type LeavePolicyResponse = Policy & {
  id: string;
  type: NonNullable<Policy['type']>;
  frequency: NonNullable<Policy['frequency']>;
  accrualRate: number;
};

const LEAVE_POLICY_DEFAULTS = [
  {
    type: 'Sick',
    accrualRate: 12,
    frequency: 'Yearly',
    maxBalance: 24,
    maxCarryForward: 6,
    resetMonth: 1,
  },
  {
    type: 'Casual',
    accrualRate: 1,
    frequency: 'Monthly',
    maxBalance: 12,
    maxCarryForward: 0,
    resetMonth: 1,
  },
  {
    type: 'Parental',
    accrualRate: 180,
    frequency: 'Yearly',
    maxBalance: 180,
    maxCarryForward: 0,
    resetMonth: 1,
  },
] satisfies LeavePolicyFormData[];

export function LeavePoliciesView() {
  const url = useGridifyUrlParams();
  const tab = useTabState({
    storageKey: 'leave-policies',
    tabs: ['policies', 'coverage', 'benefits'],
    defaultTab: 'policies',
  });
  const tabs = (
    <PageTabs
      value={tab}
      tabs={[
        { value: 'policies', label: 'Leave Policies' },
        { value: 'coverage', label: 'Earned Leave Coverage' },
        { value: 'benefits', label: 'Organization Benefits' },
      ]}
      onValueChange={(value) =>
        url.setParams({
          tab: value,
          version: null,
          employeeId: null,
          search: null,
          orderBy: null,
        })
      }
    />
  );
  return tab === 'policies' ? (
    <LeavePolicyTable tabs={tabs} />
  ) : (
    <EarnedPolicyView key={tab} benefits={tab === 'benefits'} tabs={tabs} />
  );
}

function LeavePolicyTable({ tabs }: { tabs: ReactNode }) {
  const { inspect, permitted } = useEntityInspector();
  const queryClient = useQueryClient();
  const { check } = usePermissions();
  const url = useGridifyUrlParams({
    defaultPageSize: 15,
    allowedPageSizes: [10, 15, 25, 50],
    defaultOrderBy: 'branchName asc,type asc',
  });
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [editingPolicy, setEditingPolicy] = useState<LeavePolicyFormData | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [isInitializingDefaults, setIsInitializingDefaults] = useState(false);
  const [loadingEdit, setLoadingEdit] = useState<string | null>(null);
  const editRequest = useRef<AbortController | null>(null);
  const viewKey = url.searchParams.toString();
  useEffect(() => {
    setEditingPolicy(null);
    setLoadingEdit(null);
    setModalError(null);
    return () => editRequest.current?.abort();
  }, [viewKey]);
  const includeDeleted = url.getParam('includeDeleted') === 'true';
  const search = url.search;
  const branchFilter = url.getParam('branchId') || '';
  const typeFilter = url.getParam('type') || 'all';
  const frequencyFilter = url.getParam('frequency') || 'all';
  const resetMonthFilter = url.getParam('resetMonth') || '';
  const accrualRateFilter = url.getParam('accrualRate') || '';
  const maxBalanceFilter = url.getParam('maxBalance') || '';
  const carryForwardFilter = url.getParam('maxCarryForward') || '';
  const createdAfter = url.getParam('createdAfter');
  const createdBefore = url.getParam('createdBefore');
  const leaveTypes = getFieldOptions('LeavePolicies', 'type');
  const frequencies = getFieldOptions('LeavePolicies', 'frequency');
  const filter = useMemo(() => {
    const builder = createResourceQueryBuilder('LeavePolicies');
    let hasCondition = false;
    const and = () => {
      if (hasCondition) builder.and();
      hasCondition = true;
    };
    if (branchFilter) {
      builder.addResourceCondition('branchId', ConditionalOperator.Equal, branchFilter);
      hasCondition = true;
    }
    if (search.trim()) {
      and();
      builder.addResourceCondition('branchName', ConditionalOperator.Contains, search.trim());
    }
    if (typeFilter !== 'all') {
      and();
      builder.addResourceCondition('type', ConditionalOperator.Equal, typeFilter);
    }
    if (frequencyFilter !== 'all') {
      and();
      builder.addResourceCondition('frequency', ConditionalOperator.Equal, frequencyFilter);
    }
    if (resetMonthFilter) {
      and();
      builder.addResourceCondition(
        'resetMonth',
        ConditionalOperator.Equal,
        Number(resetMonthFilter),
      );
    }
    if (accrualRateFilter) {
      and();
      builder.addResourceCondition(
        'accrualRate',
        ConditionalOperator.Equal,
        Number(accrualRateFilter),
      );
    }
    if (maxBalanceFilter) {
      and();
      builder.addResourceCondition(
        'maxBalance',
        ConditionalOperator.Equal,
        Number(maxBalanceFilter),
      );
    }
    if (carryForwardFilter) {
      and();
      builder.addResourceCondition(
        'maxCarryForward',
        ConditionalOperator.Equal,
        Number(carryForwardFilter),
      );
    }
    if (createdAfter) {
      and();
      builder.addResourceCondition(
        'createdAt',
        ConditionalOperator.GreaterThanOrEqual,
        `${createdAfter}T00:00:00`,
      );
    }
    if (createdBefore) {
      and();
      builder.addResourceCondition(
        'createdAt',
        ConditionalOperator.LessThanOrEqual,
        `${createdBefore}T23:59:59.999`,
      );
    }
    return builder.build().filter;
  }, [
    branchFilter,
    search,
    typeFilter,
    frequencyFilter,
    resetMonthFilter,
    accrualRateFilter,
    maxBalanceFilter,
    carryForwardFilter,
    createdAfter,
    createdBefore,
  ]);
  const [modalError, setModalError] = useState<string | null>(null);
  const [targetDeletePolicy, setTargetDeletePolicy] = useState<LeavePolicyResponse | null>(null);

  const {
    data: policiesResponse,
    isLoading,
    isError,
    refetch,
  } = useSeyalFeaturesLeaveManagementLeavePoliciesListLeavePoliciesEndpoint({
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy || undefined,
    filter,
    includeDeleted,
  });

  const policies = (policiesResponse?.data ?? []) as LeavePolicyResponse[];
  const createPolicyMutation =
    useSeyalFeaturesLeaveManagementLeavePoliciesCreateLeavePolicyEndpoint();
  const openEdit = async (policyId: string) => {
    const selected = policies.find((policy) => policy.id === policyId);
    if (
      !selected ||
      selected.deletedAt ||
      loadingEdit ||
      editingPolicy ||
      isSubmitting ||
      !check('leaves.manage', { branchId: selected.branchId, global: !selected.branchId }).allowed
    )
      return;
    const controller = new AbortController();
    editRequest.current = controller;
    setLoadingEdit(policyId);
    setModalError(null);
    try {
      const policy = await seyalFeaturesLeaveManagementLeavePoliciesGetLeavePolicyEndpoint(
        policyId,
        { includeDeleted: false },
        undefined,
        controller.signal,
      );
      if (controller.signal.aborted) return;
      if (policy.deletedAt || !policy.concurrencyToken)
        throw new Error('This policy is no longer available for editing.');
      setEditingPolicy({
        id: policy.id,
        branchId: policy.branchId,
        branchName: policy.branchName,
        type: policy.type as LeavePolicyFormData['type'],
        accrualRate: policy.accrualRate ?? 0,
        frequency: policy.frequency as LeavePolicyFormData['frequency'],
        maxBalance: policy.maxBalance ?? 0,
        maxCarryForward: policy.maxCarryForward ?? 0,
        resetMonth: policy.resetMonth ?? 1,
        concurrencyToken: policy.concurrencyToken,
      });
    } catch (error: unknown) {
      if (controller.signal.aborted) return;
      toast.add({
        title: 'Could not load leave policy',
        description: getErrorMessage(error, 'Please try again.'),
        type: 'error',
      });
    } finally {
      if (!controller.signal.aborted) setLoadingEdit(null);
    }
  };
  const handleInitDefaults = async () => {
    if (!check('leaves.manage', { global: true }).allowed) return;
    setIsInitializingDefaults(true);
    const availableTypes = getFieldOptions('LeavePolicies', 'type');
    const availableFrequencies = getFieldOptions('LeavePolicies', 'frequency');

    try {
      if (
        LEAVE_POLICY_DEFAULTS.some(
          (policy) =>
            !availableTypes.some((option) => option.value === policy.type) ||
            !availableFrequencies.some((option) => option.value === policy.frequency),
        )
      ) {
        throw new Error(
          'Default leave policy options are missing or invalid. Configure policies individually.',
        );
      }

      for (const pol of LEAVE_POLICY_DEFAULTS) {
        if (!policies.some((policy) => policy.type === pol.type)) {
          await createPolicyMutation.mutateAsync({ data: pol });
        }
      }

      const typeLabels = LEAVE_POLICY_DEFAULTS.map((p) =>
        getEnumLabel('LeavePolicies', 'type', p.type),
      ).join(', ');
      toast.add({
        title: 'Success',
        description: `Standard organizational leave policies (${typeLabels}) initialized successfully.`,
        type: 'success',
      });
      await queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesLeaveManagementLeavePoliciesListLeavePoliciesEndpointQueryKey(),
      });
    } catch (err: unknown) {
      toast.add({
        title: 'Initialization failed',
        description: getErrorMessage(err, 'Failed to initialize default leave policies.'),
        type: 'error',
      });
    } finally {
      setIsInitializingDefaults(false);
    }
  };

  const handleSubmitPolicy = async (data: LeavePolicyFormData) => {
    if (
      isSubmitting ||
      !check('leaves.manage', { branchId: data.branchId, global: !data.branchId }).allowed
    )
      return;
    if (
      data.id &&
      (!editingPolicy ||
        editingPolicy.id !== data.id ||
        !data.concurrencyToken ||
        !check('leaves.manage', {
          branchId: editingPolicy.branchId,
          global: !editingPolicy.branchId,
        }).allowed)
    )
      return;
    setIsSubmitting(true);
    setModalError(null);

    try {
      const { concurrencyToken } = data;
      const payload = {
        branchId: data.branchId,
        type: data.type,
        accrualRate: data.accrualRate,
        frequency: data.frequency,
        maxBalance: data.maxBalance,
        maxCarryForward: data.maxCarryForward,
        resetMonth: data.resetMonth,
      };
      if (data.id) {
        await seyalFeaturesLeaveManagementLeavePoliciesUpdateLeavePolicyEndpoint(data.id, payload, {
          headers: { 'If-Match': concurrencyToken ?? '' },
        });
      } else {
        await createPolicyMutation.mutateAsync({ data: payload });
      }

      if (data.id)
        await queryClient.invalidateQueries({
          queryKey: getSeyalFeaturesLeaveManagementLeavePoliciesGetLeavePolicyEndpointQueryKey(
            data.id,
          ),
        });
      setIsModalOpen(false);
      setEditingPolicy(null);
      await queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesLeaveManagementLeavePoliciesListLeavePoliciesEndpointQueryKey(),
      });
      toast.add({
        title: 'Success',
        description: `Leave policy for ${getEnumLabel('LeavePolicies', 'type', data.type)} saved successfully.`,
        type: 'success',
      });
    } catch (err: unknown) {
      if (errorStatus(err) === 412) {
        await queryClient.invalidateQueries({
          queryKey: getSeyalFeaturesLeaveManagementLeavePoliciesListLeavePoliciesEndpointQueryKey(),
        });
        setModalError(
          'This policy changed elsewhere. Cancel and edit it again to load the latest version.',
        );
      } else {
        setModalError(getErrorMessage(err, 'Failed to save leave policy.'));
      }
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleDeletePolicy = async (policyId: string, concurrencyToken?: string) => {
    const selected = policies.find((policy) => policy.id === policyId);
    if (
      !selected ||
      !check('leaves.manage', { branchId: selected.branchId, global: !selected.branchId }).allowed
    )
      return;
    try {
      await seyalFeaturesLeaveManagementLeavePoliciesDeleteLeavePolicyEndpoint(policyId, {
        headers: { 'If-Match': concurrencyToken ?? '' },
      });
      await queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesLeaveManagementLeavePoliciesListLeavePoliciesEndpointQueryKey(),
      });
      toast.add({
        title: 'Success',
        description: 'Leave policy deleted successfully.',
        type: 'success',
      });
    } catch (err: unknown) {
      if (errorStatus(err) === 412) {
        await queryClient.invalidateQueries({
          queryKey: getSeyalFeaturesLeaveManagementLeavePoliciesListLeavePoliciesEndpointQueryKey(),
        });
        toast.add({
          title: 'Delete failed',
          description:
            'Conflict: This item was updated elsewhere. Please refresh to view the latest changes.',
          type: 'error',
        });
      } else {
        toast.add({
          title: 'Failed to delete policy',
          description: getErrorMessage(err, 'Failed to remove leave policy.'),
          type: 'error',
        });
      }
    }
  };

  const handleRestorePolicy = async (policyId: string, concurrencyToken?: string) => {
    const selected = policies.find((policy) => policy.id === policyId);
    if (
      !selected ||
      !check('leaves.manage', { branchId: selected.branchId, global: !selected.branchId }).allowed
    )
      return;
    try {
      await seyalFeaturesLeaveManagementLeavePoliciesRestoreLeavePolicyEndpoint(policyId, {
        headers: { 'If-Match': concurrencyToken ?? '' },
      });
      await queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesLeaveManagementLeavePoliciesListLeavePoliciesEndpointQueryKey(),
      });
      toast.add({
        title: 'Success',
        description: 'Leave policy restored successfully.',
        type: 'success',
      });
    } catch (err: unknown) {
      if (errorStatus(err) === 412) {
        await queryClient.invalidateQueries({
          queryKey: getSeyalFeaturesLeaveManagementLeavePoliciesListLeavePoliciesEndpointQueryKey(),
        });
        toast.add({
          title: 'Record changed',
          description: 'Record has changed by another user. Reloading latest data...',
          type: 'info',
        });
        return;
      }
      toast.add({
        title: 'Failed to restore policy',
        description: getErrorMessage(err, 'Please try again.'),
        type: 'error',
      });
    }
  };

  return (
    <div className="flex flex-1 animate-in flex-col gap-6 fade-in">
      <PageHeader
        title="Leave Policies"
        actions={
          <>
            {policies.length === 0 && (
              <PageHeaderButton
                permission="leaves.manage"
                type="button"
                variant="outline"
                disabled={isInitializingDefaults}
                onClick={handleInitDefaults}
              >
                <RotateCcw />
                Initialize Defaults
              </PageHeaderButton>
            )}
            {
              <PageHeaderButton
                permission="leaves.manage"
                type="button"
                disabled={Boolean(loadingEdit) || Boolean(editingPolicy) || isSubmitting}
                onClick={() => {
                  setEditingPolicy(null);
                  setModalError(null);
                  setIsModalOpen(true);
                }}
              >
                <Plus />
                Add Leave Policy
              </PageHeaderButton>
            }
          </>
        }
      />

      {tabs}
      <FilterBar
        className="justify-start gap-3"
        actions={
          <IncludeDeletedToggle
            id="show-deleted-leave-policies"
            checked={includeDeleted}
            onCheckedChange={(checked) => url.setParam('includeDeleted', checked ? 'true' : null)}
          />
        }
      >
        <FilterSearch value={search} onValueChange={url.setSearch} placeholder="Search branch" />
        <SearchSelect
          value={branchFilter || null}
          onValueChange={(value) => url.setParam('branchId', value)}
          defaultOption={{ value: null, label: 'All branches' }}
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
          placeholder="All branches"
          searchPlaceholder="Search branches..."
          triggerClassName="w-44"
        />
        <FilterSelect
          value={typeFilter}
          onValueChange={(value) => url.setParam('type', value)}
          placeholder="All leave types"
          width="w-48"
          options={[{ value: 'all', label: 'All leave types' }, ...leaveTypes]}
        />
        <FilterSelect
          value={frequencyFilter}
          onValueChange={(value) => url.setParam('frequency', value)}
          placeholder="All frequencies"
          width="w-48"
          options={[{ value: 'all', label: 'All frequencies' }, ...frequencies]}
        />
        <FilterSelect
          value={resetMonthFilter || 'all'}
          onValueChange={(value) => url.setParam('resetMonth', value === 'all' ? null : value)}
          placeholder="All reset months"
          width="w-40"
          options={[{ value: 'all', label: 'All reset months' }, ...MONTH_OPTIONS]}
        />
        <FilterNumberInput
          value={accrualRateFilter}
          onValueChange={(value) => url.setParam('accrualRate', value || null)}
          placeholder="Accrual rate"
          aria-label="Accrual rate"
        />
        <FilterNumberInput
          value={maxBalanceFilter}
          onValueChange={(value) => url.setParam('maxBalance', value || null)}
          placeholder="Max balance"
          aria-label="Maximum balance"
        />
        <FilterNumberInput
          value={carryForwardFilter}
          onValueChange={(value) => url.setParam('maxCarryForward', value || null)}
          placeholder="Carry-forward"
          aria-label="Maximum carry-forward"
        />
        <FilterDateRange
          dateFrom={createdAfter}
          dateTo={createdBefore}
          onChange={(from, to) => url.setParams({ createdAfter: from, createdBefore: to })}
          placeholder="Created date"
        />
      </FilterBar>

      {/* Main Presentation */}
      <div className="flex w-full flex-col">
        <div className="overflow-x-auto rounded-xl border border-border bg-card">
          <Table>
            <TableHeader>
              <TableRow className="text-[11px] font-semibold tracking-wider text-muted-foreground uppercase">
                <TableHead className="font-semibold">
                  <SortableTableHead
                    field="branchName"
                    label="Branch"
                    sortField={url.getSortDirection('branchName') ? 'branchName' : null}
                    sortDirection={url.getSortDirection('branchName')}
                    onSort={url.toggleSort}
                  />
                </TableHead>
                <TableHead className="font-semibold">
                  <SortableTableHead
                    field="type"
                    label="Leave Type"
                    sortField={url.getSortDirection('type') ? 'type' : null}
                    sortDirection={url.getSortDirection('type')}
                    onSort={url.toggleSort}
                  />
                </TableHead>
                <TableHead className="font-semibold">
                  <SortableTableHead
                    field="accrualRate"
                    label="Accrual Rate"
                    sortField={url.getSortDirection('accrualRate') ? 'accrualRate' : null}
                    sortDirection={url.getSortDirection('accrualRate')}
                    onSort={url.toggleSort}
                  />
                </TableHead>
                <TableHead className="font-semibold">
                  <SortableTableHead
                    field="frequency"
                    label="Frequency"
                    sortField={url.getSortDirection('frequency') ? 'frequency' : null}
                    sortDirection={url.getSortDirection('frequency')}
                    onSort={url.toggleSort}
                  />
                </TableHead>
                <TableHead className="font-semibold">
                  <SortableTableHead
                    field="maxBalance"
                    label="Max Cap"
                    sortField={url.getSortDirection('maxBalance') ? 'maxBalance' : null}
                    sortDirection={url.getSortDirection('maxBalance')}
                    onSort={url.toggleSort}
                  />
                </TableHead>
                <TableHead className="font-semibold">
                  <SortableTableHead
                    field="maxCarryForward"
                    label="Carry-Forward"
                    sortField={url.getSortDirection('maxCarryForward') ? 'maxCarryForward' : null}
                    sortDirection={url.getSortDirection('maxCarryForward')}
                    onSort={url.toggleSort}
                  />
                </TableHead>
                <TableHead className="font-semibold">
                  <SortableTableHead
                    field="resetMonth"
                    label="Reset month"
                    sortField={url.getSortDirection('resetMonth') ? 'resetMonth' : null}
                    sortDirection={url.getSortDirection('resetMonth')}
                    onSort={url.toggleSort}
                  />
                </TableHead>
                <TableHead className="font-semibold">
                  <SortableTableHead
                    field="deletedAt"
                    label="Status"
                    sortField={url.getSortDirection('deletedAt') ? 'deletedAt' : null}
                    sortDirection={url.getSortDirection('deletedAt')}
                    onSort={url.toggleSort}
                  />
                </TableHead>
                {<TableHead className="text-right font-semibold">Actions</TableHead>}
              </TableRow>
            </TableHeader>
            <TableBody>
              {(isError || isLoading || policies.length === 0) && (
                <TableRow>
                  <TableCell colSpan={9} className="space-x-1 text-right">
                    {isError ? (
                      <NetworkUnavailable
                        title="Couldn't load leave policies"
                        onRetry={() => void refetch()}
                      />
                    ) : isLoading ? (
                      <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
                        <Loader2 className="mb-2 h-6 w-6 animate-spin text-primary" />
                        <p className="text-xs">Loading leave policies...</p>
                      </div>
                    ) : policies.length === 0 ? (
                      <div className="flex flex-col items-center justify-center py-12 text-center text-muted-foreground">
                        <CalendarOff className="mb-2 h-10 w-10 text-muted-foreground/40" />
                        <p className="text-sm font-bold text-foreground">
                          No Leave Policies Defined
                        </p>
                        <p className="mt-1 mb-4 max-w-sm text-xs text-muted-foreground">
                          Configure your annual quotas, or click &quot;Initialize Recommended
                          Defaults&quot;
                        </p>
                        {
                          <TableActionButton
                            permission="leaves.manage"
                            type="button"
                            disabled={isInitializingDefaults}
                            onClick={handleInitDefaults}
                            label="Initialize Standard Defaults (CL, SL, EL)"
                          >
                            <RotateCcw aria-hidden="true" />
                          </TableActionButton>
                        }
                      </div>
                    ) : null}
                  </TableCell>
                </TableRow>
              )}
              {policies.map((pol) =>
                editingPolicy?.id === pol.id ? (
                  <LeavePolicyEditRow
                    key={pol.id}
                    policy={editingPolicy}
                    isSaving={isSubmitting}
                    error={modalError}
                    onSave={handleSubmitPolicy}
                    onCancel={() => {
                      setEditingPolicy(null);
                      setModalError(null);
                    }}
                  />
                ) : (
                  <TableRow
                    onActivate={
                      pol.id && permitted('leavePolicy')
                        ? () => inspect('leavePolicy', pol.id!)
                        : undefined
                    }
                    key={pol.id}
                    className="text-xs transition-colors hover:bg-muted/50"
                  >
                    <TableCell>
                      <EntityLink
                        type="branch"
                        id={pol.branchId}
                        label={pol.branchName || 'Organization default / all branches'}
                      />
                    </TableCell>
                    <TableCell className="py-3 font-bold text-foreground">
                      <div className="flex items-center gap-2">
                        <span className="h-2 w-2 rounded-full bg-primary" />
                        <EntityLink
                          type="leavePolicy"
                          id={pol.id}
                          label={getEnumLabel('LeavePolicies', 'type', pol.type)}
                        />
                        {pol.deletedAt && <Badge variant="destructive">Deleted</Badge>}
                      </div>
                    </TableCell>
                    <TableCell className="py-3 font-semibold text-foreground">
                      {pol.accrualRate} days
                    </TableCell>
                    <TableCell className="py-3 text-muted-foreground">
                      <Badge variant="outline" className="border-border text-[10px] font-medium">
                        {getEnumLabel('LeavePolicies', 'frequency', pol.frequency)}
                      </Badge>
                    </TableCell>
                    <TableCell className="py-3 text-muted-foreground">
                      {pol.maxBalance ? `${pol.maxBalance} days` : 'Unlimited'}
                    </TableCell>
                    <TableCell className="py-3">
                      {pol.maxCarryForward && pol.maxCarryForward > 0 ? (
                        <Badge
                          variant="secondary"
                          className="border-success/20 bg-success-soft text-[10px] font-semibold text-success"
                        >
                          Up to {pol.maxCarryForward} days
                        </Badge>
                      ) : (
                        <span className="text-[10px] font-medium text-muted-foreground">
                          Lapses (0 days)
                        </span>
                      )}
                    </TableCell>
                    <TableCell>{pol.resetMonth ?? '-'}</TableCell>
                    <TableCell>
                      {pol.deletedAt ? (
                        <Badge variant="destructive">Deleted</Badge>
                      ) : (
                        <Badge variant="secondary">Active</Badge>
                      )}
                    </TableCell>
                    {
                      <TableCell className="py-3 text-right">
                        <div className="flex items-center justify-end gap-1">
                          {pol.deletedAt ? (
                            <TableActionButton
                              target={{ branchId: pol.branchId, global: !pol.branchId }}
                              permission="leaves.manage"
                              type="button"
                              disabled={
                                Boolean(loadingEdit) || Boolean(editingPolicy) || isSubmitting
                              }
                              onClick={() => void handleRestorePolicy(pol.id, pol.concurrencyToken)}
                              title="Restore Policy"
                              label="Restore Policy"
                              tone="success"
                            >
                              <RotateCcw aria-hidden="true" />
                            </TableActionButton>
                          ) : (
                            <>
                              <TableActionButton
                                permission="leaves.manage"
                                target={{ branchId: pol.branchId, global: !pol.branchId }}
                                type="button"
                                onClick={() => void openEdit(pol.id)}
                                disabled={
                                  Boolean(loadingEdit) ||
                                  Boolean(editingPolicy) ||
                                  isSubmitting ||
                                  !pol.concurrencyToken
                                }
                                title="Edit Policy"
                                label={loadingEdit === pol.id ? 'Loading policy…' : 'Edit Policy'}
                              >
                                {loadingEdit === pol.id ? (
                                  <Loader2 className="animate-spin" />
                                ) : (
                                  <Pencil aria-hidden="true" />
                                )}
                              </TableActionButton>
                            </>
                          )}
                          {!pol.deletedAt ? (
                            <TableActionButton
                              permission="leaves.manage"
                              target={{ branchId: pol.branchId, global: !pol.branchId }}
                              type="button"
                              disabled={
                                Boolean(loadingEdit) || Boolean(editingPolicy) || isSubmitting
                              }
                              onClick={() => setTargetDeletePolicy(pol)}
                              title="Remove Policy"
                              label="Remove Policy"
                              tone="destructive"
                            >
                              <Trash2 aria-hidden="true" />
                            </TableActionButton>
                          ) : null}
                        </div>
                      </TableCell>
                    }
                  </TableRow>
                ),
              )}
            </TableBody>
          </Table>
          <GridifyPagination
            page={url.page}
            pageSize={url.pageSize}
            totalCount={policiesResponse?.count ?? policies.length}
            onPageChange={url.setPage}
            onPageSizeChange={url.setPageSize}
            pageSizeOptions={[10, 15, 25, 50]}
          />
        </div>
      </div>

      {/* Create policy */}
      <LeavePolicyModal
        isOpen={isModalOpen}
        onClose={() => {
          setIsModalOpen(false);
          setEditingPolicy(null);
        }}
        onSubmit={handleSubmitPolicy}
        isSubmitting={isSubmitting}
        error={modalError}
      />
      <ConfirmDialog
        open={Boolean(targetDeletePolicy)}
        onOpenChange={(open) => !open && setTargetDeletePolicy(null)}
        title="Delete Leave Policy"
        description={
          <>
            Are you sure you want to delete the{' '}
            <strong>
              {targetDeletePolicy
                ? getEnumLabel('LeavePolicies', 'type', targetDeletePolicy.type)
                : ''}
            </strong>{' '}
            leave policy?
          </>
        }
        confirmLabel="Delete Policy"
        onConfirm={async () => {
          if (targetDeletePolicy) {
            await handleDeletePolicy(targetDeletePolicy.id, targetDeletePolicy.concurrencyToken);
            setTargetDeletePolicy(null);
          }
        }}
      />
    </div>
  );
}
