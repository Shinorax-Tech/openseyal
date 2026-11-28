import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { TableActionButton } from '@/components/common/TableActionButton';
import { usePermissions } from '@/hooks/usePermissions';
import { capability } from '@/lib/access/permissions';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { PermissionButton } from '@/components/auth/PermissionButton';
import { useQueryClient } from '@tanstack/react-query';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { useCallback, useState } from 'react';
import {
  getSeyalFeaturesApprovalsGetApprovalConfigurationEndpointQueryOptions,
  seyalFeaturesApprovalsCreateApprovalConfigurationEndpoint,
  seyalFeaturesApprovalsDeleteApprovalConfigurationEndpoint,
  seyalFeaturesApprovalsUpdateApprovalConfigurationEndpoint,
  useSeyalFeaturesApprovalsGetApprovalConfigurationsEndpoint,
} from '@/api/endpoints/approvals/approvals';
import { SeyalDomainEntitiesApprovalsApprovalRequestType as RequestType } from '@/api/models/seyalDomainEntitiesApprovalsApprovalRequestType';
import type { SeyalFeaturesApprovalsApprovalConfigurationResponse } from '@/api/models';
import { PageHeader } from '@/components/common/PageHeader';
import { SearchSelect } from '@/components/common/SearchSelect';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import type { SearchSelectOption } from '@/components/common/SearchSelect';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { GridifyQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import { Checkbox } from '@/components/ui/checkbox';
import {
  DialogFooter,
  DialogBody,
  DialogGrid,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { FilterBar, FilterSelect } from '@/components/common/filters';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { Pencil, Trash2, X } from '@/components/ui/icons';
import { getFieldOptions } from '@/schema';

const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
  LookupContext.ApprovalConfigurationFilter,
);
const { loadEmployeeOptions } = createLookupLoaders(LookupContext.ApprovalConfigurationTarget);

const requestTypes = Object.values(RequestType).map((value) => ({
  value,
  label:
    value === 'Wfh'
      ? 'Work from home'
      : value === 'AttendanceRegularization'
        ? 'Attendance regularization'
        : value === 'ReimbursementClaim'
          ? 'Reimbursement claim'
          : value,
}));

export function ApprovalsCenterPage() {
  return <ApprovalRules />;
}

function ApprovalRules() {
  const client = useQueryClient();
  const { check } = usePermissions();
  const [loadingRule, setLoadingRule] = useState(false);
  const state = useGridifyUrlParams({
    defaultPageSize: 25,
    allowedPageSizes: [10, 25, 50],
    defaultOrderBy: 'requestType asc',
    managedFilterKeys: ['branch', 'department', 'requestType'],
  });
  const requestTypeFilter = state.getParam('requestType');
  const branchFilter = state.getParam('branch');
  const departmentFilter = state.getParam('department');
  const filter = buildConfigurationFilter(branchFilter, departmentFilter, requestTypeFilter);
  const params = {
    page: state.page,
    pageSize: state.pageSize,
    orderBy: state.orderBy || undefined,
    filter,
  };
  const { data, refetch } = useSeyalFeaturesApprovalsGetApprovalConfigurationsEndpoint(params);
  const [editing, setEditing] =
    useState<SeyalFeaturesApprovalsApprovalConfigurationResponse | null>(null);
  const [initialRequestType, setInitialRequestType] = useState<string>(RequestType.Leave);
  const [requestType, setRequestType] = useState<string>(RequestType.Leave);
  const [scope, setScope] = useState<'Organization' | 'Branch' | 'Department' | 'Employee'>(
    'Organization',
  );
  const [branchId, setBranchId] = useState<string | null>(null);
  const [departmentId, setDepartmentId] = useState<string | null>(null);
  const [employeeId, setEmployeeId] = useState<string | null>(null);
  const targetAccess = check(
    'approvals.manage',
    scope === 'Organization'
      ? { global: true }
      : scope === 'Employee'
        ? undefined
        : { branchId, departmentId },
  );
  const [requireSupervisors, setRequireSupervisors] = useState(true);
  const [supervisorFilter, setSupervisorFilter] = useState<string | null>(null);
  const [requireParentDesignation, setRequireParentDesignation] = useState(true);
  const [additionalApproverIds, setAdditionalApproverIds] = useState<string[]>([]);
  const [employeeOptionsById, setEmployeeOptionsById] = useState<
    Record<string, SearchSelectOption>
  >({});
  const [saving, setSaving] = useState(false);
  const [ruleDialogOpen, setRuleDialogOpen] = useState(false);
  const loadApproverSearchOptions = useCallback(async (query: string, signal?: AbortSignal) => {
    const options = await loadEmployeeOptions(query, signal);
    setEmployeeOptionsById((current) => ({
      ...current,
      ...Object.fromEntries(options.map((option) => [option.value, option])),
    }));
    return options;
  }, []);
  const reset = () => {
    setEditing(null);
    setScope('Organization');
    setBranchId(null);
    setDepartmentId(null);
    setEmployeeId(null);
    setRequireSupervisors(true);
    setSupervisorFilter(null);
    setRequireParentDesignation(true);
    setAdditionalApproverIds([]);
    setRuleDialogOpen(false);
  };
  const populateRule = (rule: SeyalFeaturesApprovalsApprovalConfigurationResponse) => {
    setEditing(rule);
    setRequestType(rule.requestType || RequestType.Leave);
    setScope(
      rule.employeeId
        ? 'Employee'
        : rule.departmentId
          ? 'Department'
          : rule.branchId
            ? 'Branch'
            : 'Organization',
    );
    setBranchId(rule.branchId || null);
    setDepartmentId(rule.departmentId || null);
    setEmployeeId(rule.employeeId || null);
    setRequireSupervisors(Boolean(rule.requireSupervisors));
    setSupervisorFilter(rule.supervisorFilter || null);
    setRequireParentDesignation(Boolean(rule.requireParentDesignation));
    setAdditionalApproverIds(rule.additionalApproverEmployeeIds || []);
    setRuleDialogOpen(true);
  };
  const startEdit = async (rule: SeyalFeaturesApprovalsApprovalConfigurationResponse) => {
    if (!rule.canEdit || !rule.id || loadingRule) return;
    setLoadingRule(true);
    try {
      const latest = await client.fetchQuery(
        getSeyalFeaturesApprovalsGetApprovalConfigurationEndpointQueryOptions(rule.id, {
          query: { staleTime: 0 },
        }),
      );
      if (!latest.canEdit) throw new Error(capability(false, latest.editDenialReason).reason);
      populateRule(latest);
    } catch (error) {
      toast.add({
        title: 'Could not load approval rule',
        description: getErrorMessage(error),
        type: 'error',
      });
    } finally {
      setLoadingRule(false);
    }
  };
  const save = async (event: React.FormEvent) => {
    event.preventDefault();
    if (saving || !targetAccess.allowed || (editing && !editing.canEdit)) return;
    setSaving(true);
    const payload = {
      requestType: requestType as (typeof RequestType)[keyof typeof RequestType],
      employeeId: scope === 'Employee' ? employeeId : null,
      departmentId: scope === 'Department' ? departmentId : null,
      branchId: scope === 'Branch' ? branchId : null,
      requireSupervisors,
      supervisorFilter: supervisorFilter as 'Primary' | 'Secondary' | null,
      requireParentDesignation,
      additionalApproverEmployeeIds: additionalApproverIds,
    };
    try {
      if (editing?.id)
        await seyalFeaturesApprovalsUpdateApprovalConfigurationEndpoint(editing.id, payload, {
          headers: { 'If-Match': editing.concurrencyToken || '' },
        });
      else await seyalFeaturesApprovalsCreateApprovalConfigurationEndpoint(payload);
      reset();
      setRuleDialogOpen(false);
      await refetch();
      toast.add({ title: 'Approval rule saved', type: 'success' });
    } catch (error) {
      toast.add({
        title: 'Could not save approval rule',
        description: getErrorMessage(error),
        type: 'error',
      });
    } finally {
      setSaving(false);
    }
  };
  const remove = async (rule: SeyalFeaturesApprovalsApprovalConfigurationResponse) => {
    if (!rule.canDelete || !rule.id) return;
    try {
      await seyalFeaturesApprovalsDeleteApprovalConfigurationEndpoint(rule.id, {
        headers: { 'If-Match': rule.concurrencyToken || '' },
      });
      await refetch();
    } catch (error) {
      toast.add({
        title: 'Could not delete approval rule',
        description: getErrorMessage(error),
        type: 'error',
      });
    }
  };
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      requestType !== (editing ? editing.requestType || RequestType.Leave : initialRequestType) ||
      scope !==
        (editing?.employeeId
          ? 'Employee'
          : editing?.departmentId
            ? 'Department'
            : editing?.branchId
              ? 'Branch'
              : 'Organization') ||
      branchId !== (editing?.branchId || null) ||
      departmentId !== (editing?.departmentId || null) ||
      employeeId !== (editing?.employeeId || null) ||
      requireSupervisors !== (editing ? Boolean(editing.requireSupervisors) : true) ||
      supervisorFilter !== (editing?.supervisorFilter || null) ||
      requireParentDesignation !== (editing ? Boolean(editing.requireParentDesignation) : true) ||
      JSON.stringify([...additionalApproverIds].sort()) !==
        JSON.stringify([...(editing?.additionalApproverEmployeeIds ?? [])].sort()),
    disabled: saving,
    onClose: reset,
    active: ruleDialogOpen,
  });
  return (
    <div className="space-y-4">
      <PageHeader
        title="Approval Rules"
        actions={
          <PageHeaderButton
            permission="approvals.manage"
            onClick={() => {
              reset();
              setInitialRequestType(requestType);
              setRuleDialogOpen(true);
            }}
          >
            Add rule
          </PageHeaderButton>
        }
      />
      <FilterBar>
        <SearchSelect
          value={branchFilter}
          onValueChange={(value) => state.setParams({ branch: value, department: null })}
          loadOptions={loadBranchOptions}
          className="w-40 shrink-0"
          placeholder="All branches"
          searchPlaceholder="Search branches..."
        />
        <SearchSelect
          value={departmentFilter}
          onValueChange={(value) => state.setParam('department', value)}
          loadOptions={(query, signal) =>
            loadDepartmentOptions(query, signal, branchFilter || undefined)
          }
          className="w-40 shrink-0"
          disabled={!branchFilter}
          placeholder="All departments"
          searchPlaceholder="Search departments..."
        />
        <FilterSelect
          value={requestTypeFilter || 'all'}
          onValueChange={(value) => state.setParam('requestType', value === 'all' ? null : value)}
          options={[{ value: 'all', label: 'All workflows' }, ...requestTypes]}
          placeholder="Workflow"
          width="w-48"
        />
      </FilterBar>
      <div className="overflow-hidden rounded-xl border border-border bg-card shadow-xs">
        <div className="overflow-x-auto">
          <Table>
            <TableHeader className="bg-muted/40">
              <TableRow className="text-[11px] font-semibold tracking-wider text-muted-foreground uppercase">
                <TableHead className="font-semibold">
                  <SortableTableHead
                    field="requestType"
                    label="Workflow"
                    sortField={state.sortColumn}
                    sortDirection={state.sortDirection}
                    onSort={state.toggleSort}
                    className="h-auto px-0 font-semibold"
                  />
                </TableHead>
                <TableHead className="font-semibold">Scope</TableHead>
                <TableHead className="font-semibold">Approver sources</TableHead>
                <TableHead className="font-semibold" />
              </TableRow>
            </TableHeader>
            <TableBody>
              {(data?.data ?? []).map((rule) => (
                <TableRow key={rule.id} className="text-xs transition-colors hover:bg-muted/50">
                  <TableCell className="py-3">
                    {requestTypes.find((option) => option.value === rule.requestType)?.label ||
                      rule.requestType}
                  </TableCell>
                  <TableCell className="py-3">
                    {rule.employeeId ? (
                      <EntityLink type="employee" id={rule.employeeId} label="Employee" />
                    ) : rule.departmentId ? (
                      <EntityLink type="department" id={rule.departmentId} label="Department" />
                    ) : rule.branchId ? (
                      <EntityLink type="branch" id={rule.branchId} label="Branch" />
                    ) : (
                      'Organization'
                    )}
                  </TableCell>
                  <TableCell className="py-3">
                    {[
                      rule.requireSupervisors ? 'Supervisors' : '',
                      rule.requireParentDesignation ? 'Parent designation' : '',
                      (rule.additionalApproverEmployeeIds ?? []).length
                        ? 'Additional approvers'
                        : '',
                    ]
                      .filter(Boolean)
                      .join(', ') || 'No required steps'}
                  </TableCell>
                  <TableCell className="space-x-1 py-3 text-right">
                    <TableActionButton
                      permission="approvals.manage"
                      access={capability(rule.canEdit, rule.editDenialReason)}
                      title="Edit approval rule"
                      disabled={loadingRule}
                      onClick={() => void startEdit(rule)}
                      label="Edit approval rule"
                    >
                      <Pencil aria-hidden="true" />
                    </TableActionButton>
                    <TableActionButton
                      permission="approvals.manage"
                      access={capability(rule.canDelete, rule.deleteDenialReason)}
                      title="Delete approval rule"
                      onClick={() => void remove(rule)}
                      label="Delete approval rule"
                      tone="destructive"
                    >
                      <Trash2 aria-hidden="true" />
                    </TableActionButton>
                  </TableCell>
                </TableRow>
              ))}
              {!data?.data?.length ? (
                <TableRow>
                  <TableCell colSpan={4} className="py-8 text-center text-muted-foreground">
                    No approval rules found.
                  </TableCell>
                </TableRow>
              ) : null}
            </TableBody>
          </Table>
        </div>
        <GridifyPagination
          page={state.page}
          pageSize={state.pageSize}
          totalCount={data?.count ?? 0}
          onPageChange={state.setPage}
          onPageSizeChange={state.setPageSize}
        />
      </div>
      <Dialog open={ruleDialogOpen} onOpenChange={handleOpenChange}>
        <DialogContent layout="two-column">
          <DialogHeader>
            <DialogTitle>{editing ? 'Edit approval rule' : 'Add approval rule'}</DialogTitle>
            <DialogDescription>
              Choose the workflow, scope, and required approvers.
            </DialogDescription>
          </DialogHeader>
          <form className="dialog-form" onSubmit={save}>
            <DialogBody className="space-y-6">
              <fieldset className="min-w-0 space-y-4">
                <legend className="text-sm font-medium">Applies to</legend>
                <DialogGrid>
                  <div className="min-w-0 space-y-2">
                    <Label htmlFor="approval-rule-workflow">Workflow</Label>
                    <SearchSelect
                      id="approval-rule-workflow"
                      aria-label="Workflow"
                      value={requestType}
                      onValueChange={(value) => setRequestType(value || RequestType.Leave)}
                      options={requestTypes}
                      clearable={false}
                      disabled={saving}
                    />
                  </div>
                  <div className="min-w-0 space-y-2">
                    <Label htmlFor="approval-rule-scope">Rule scope</Label>
                    <SearchSelect
                      id="approval-rule-scope"
                      aria-label="Rule scope"
                      value={scope}
                      onValueChange={(value) => {
                        setScope(value as typeof scope);
                        setBranchId(null);
                        setDepartmentId(null);
                        setEmployeeId(null);
                      }}
                      options={[
                        { value: 'Organization', label: 'Organization default' },
                        { value: 'Branch', label: 'Branch' },
                        { value: 'Department', label: 'Department' },
                        { value: 'Employee', label: 'Employee' },
                      ]}
                      clearable={false}
                      disabled={saving}
                    />
                  </div>
                  {scope === 'Branch' || scope === 'Department' ? (
                    <div className="min-w-0 space-y-2">
                      <Label htmlFor="approval-rule-branch">Branch</Label>
                      <SearchSelect
                        id="approval-rule-branch"
                        aria-label="Branch"
                        value={branchId}
                        onValueChange={(value) => {
                          setBranchId(value);
                          setDepartmentId(null);
                        }}
                        loadOptions={
                          createLookupLoaders(LookupContext.ApprovalConfigurationTarget)
                            .loadBranchOptions
                        }
                        placeholder="Choose branch"
                        clearable={false}
                        disabled={saving}
                      />
                    </div>
                  ) : null}
                  {scope === 'Department' ? (
                    <div className="min-w-0 space-y-2">
                      <Label htmlFor="approval-rule-department">Department</Label>
                      <SearchSelect
                        id="approval-rule-department"
                        aria-label="Department"
                        value={departmentId}
                        onValueChange={setDepartmentId}
                        loadOptions={(query, signal) =>
                          createLookupLoaders(
                            LookupContext.ApprovalConfigurationTarget,
                          ).loadDepartmentOptions(query, signal, branchId || null)
                        }
                        placeholder="Choose department"
                        clearable={false}
                        disabled={!branchId || saving}
                      />
                    </div>
                  ) : null}
                  {scope === 'Employee' ? (
                    <div className="dialog-span-full min-w-0 space-y-2">
                      <Label htmlFor="approval-rule-employee">Employee</Label>
                      <SearchSelect
                        id="approval-rule-employee"
                        aria-label="Employee"
                        value={employeeId}
                        onValueChange={setEmployeeId}
                        loadOptions={loadEmployeeOptions}
                        placeholder="Choose employee"
                        clearable={false}
                        disabled={saving}
                      />
                    </div>
                  ) : null}
                </DialogGrid>
              </fieldset>
              <section className="space-y-4 border-t pt-5" aria-labelledby="approval-rule-sources">
                <h3 id="approval-rule-sources" className="text-sm font-medium">
                  Required approvers
                </h3>
                <div className="space-y-3">
                  <label className="flex items-center gap-2">
                    <Checkbox
                      checked={requireSupervisors}
                      onCheckedChange={(value) => setRequireSupervisors(value === true)}
                      disabled={saving}
                    />
                    Require supervisors
                  </label>
                  <SearchSelect
                    aria-label="Supervisor types"
                    value={supervisorFilter}
                    onValueChange={setSupervisorFilter}
                    options={getFieldOptions('EmployeesQuery', 'supervisorType')}
                    placeholder="All supervisor types"
                    clearable
                    disabled={!requireSupervisors || saving}
                  />
                </div>
                <label className="flex items-center gap-2">
                  <Checkbox
                    checked={requireParentDesignation}
                    onCheckedChange={(value) => setRequireParentDesignation(value === true)}
                    disabled={saving}
                  />
                  Require parent designation holders
                </label>
              </section>
              <section
                className="space-y-3 border-t pt-5"
                aria-labelledby="approval-rule-additional"
              >
                <div className="flex items-center justify-between gap-3">
                  <h3 id="approval-rule-additional" className="text-sm font-medium">
                    Additional approvers
                  </h3>
                  {additionalApproverIds.length > 0 && (
                    <span className="text-xs text-muted-foreground">
                      {additionalApproverIds.length} selected
                    </span>
                  )}
                </div>
                <SearchSelect
                  aria-label="Add an approver"
                  value={null}
                  onValueChange={(id) => {
                    if (id && !additionalApproverIds.includes(id))
                      setAdditionalApproverIds((current) => [...current, id]);
                  }}
                  loadOptions={loadApproverSearchOptions}
                  placeholder="Add an employee"
                  searchPlaceholder="Search employees..."
                  emptyText="No employees found."
                  disabled={saving}
                />
                {additionalApproverIds.length > 0 && (
                  <ul className="divide-y" aria-label="Selected additional approvers">
                    {additionalApproverIds.map((id) => {
                      const label = employeeOptionsById[id]?.label || 'Selected approver';
                      return (
                        <li
                          key={id}
                          className="flex min-w-0 items-center justify-between gap-3 py-2"
                        >
                          <span className="min-w-0 text-sm wrap-break-word">{label}</span>
                          <Button
                            type="button"
                            variant="ghost"
                            size="icon-sm"
                            aria-label={`Remove ${label}`}
                            title={`Remove ${label}`}
                            onClick={() =>
                              setAdditionalApproverIds((current) =>
                                current.filter((approverId) => approverId !== id),
                              )
                            }
                            disabled={saving}
                            className="text-muted-foreground hover:bg-destructive-soft hover:text-destructive"
                          >
                            <X className="size-3.5" aria-hidden="true" />
                          </Button>
                        </li>
                      );
                    })}
                  </ul>
                )}
              </section>
            </DialogBody>
            <DialogFooter>
              <Button type="button" variant="outline" onClick={requestClose} disabled={saving}>
                Cancel
              </Button>
              <PermissionButton
                permission="approvals.manage"
                access={
                  !targetAccess.allowed
                    ? targetAccess
                    : editing
                      ? capability(editing.canEdit, editing.editDenialReason)
                      : undefined
                }
                type="submit"
                disabled={saving}
              >
                {saving ? 'Saving…' : 'Save rule'}
              </PermissionButton>
            </DialogFooter>
          </form>
          {discardDialog}
        </DialogContent>
      </Dialog>
    </div>
  );
}

function buildConfigurationFilter(
  branch: string | null,
  department: string | null,
  requestType: string | null,
) {
  const builder = new GridifyQueryBuilder();
  let hasCondition = false;
  if (requestType) {
    if (hasCondition) builder.and();
    builder.addCondition('requestType', ConditionalOperator.Equal, requestType);
    hasCondition = true;
  }
  if (branch) {
    if (hasCondition) builder.and();
    builder.addCondition('branchId', ConditionalOperator.Equal, branch);
    hasCondition = true;
  }
  if (department) {
    if (hasCondition) builder.and();
    builder.addCondition('departmentId', ConditionalOperator.Equal, department);
    hasCondition = true;
  }
  return hasCondition ? builder.build().filter : undefined;
}
