import { useTabState } from '@/hooks/useTabState';
import { ConditionalOperator, GridifyQueryBuilder } from '@/lib/gridify';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { refreshLeave } from '@/lib/leaveQueries';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import {
  useSeyalFeaturesPayrollRunsGetPayrollRunsEndpoint as useRuns,
  useSeyalFeaturesPayrollRunsGetPayrollRunEndpoint as useRun,
  seyalFeaturesPayrollRunsCancelPayrollRunEndpoint as cancelRun,
  seyalFeaturesPayrollRunsDeletePayrollRunEndpoint as deleteRun,
  seyalFeaturesPayrollRunsFinalizePayrollRunEndpoint as finalizeRun,
  seyalFeaturesPayrollRunsMarkPayrollRunPaidEndpoint as markPaid,
} from '@/api/endpoints/payroll-runs/payroll-runs';
import {
  useSeyalFeaturesPayrollPayslipsGetPayslipsEndpoint as usePayslips,
  useSeyalFeaturesPayrollPayslipsGetPayslipEndpoint as usePayslip,
  useSeyalFeaturesPayrollPayslipsRegeneratePayslipEndpoint as useRegenerate,
} from '@/api/endpoints/payslips/payslips';
import {
  SeyalDomainEnumsPayrollRunStatus as RunStatus,
  SeyalDomainEnumsPayslipStatus as PayslipStatus,
  type GridifyPagingOfSeyalFeaturesPayrollRunsPayrollRunResponse as Runs,
  type GridifyPagingOfSeyalFeaturesPayrollPayslipsPayslipResponse as Payslips,
  type SeyalFeaturesPayrollPayslipsPayslipResponse as Payslip,
  type SeyalFeaturesPayrollRunsPayrollRunResponse as Run,
} from '@/api/models';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import {
  PageHeaderActions,
  PageHeaderActionsProvider,
} from '@/components/common/PageHeaderActions';
import { PageTabs } from '@/components/common/PageTabs';
import { FilterBar } from '@/components/common/filters/FilterBar';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { Button } from '@/components/ui/button';
import {
  Sheet,
  SheetBody,
  SheetContent,
  SheetFooter,
  SheetHeader,
  SheetTitle,
} from '@/components/ui/sheet';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { Plus } from '@/components/ui/icons';
import { toast } from '@/components/ui/toast';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { usePermissions } from '@/hooks/usePermissions';
import { getErrorStatus } from '@/lib/errorUtils';
import { getFieldOptions, getEnumLabel } from '@/schema';
import {
  Choice,
  DaysField,
  enumLabel,
  FormError,
  readOptions,
  ScopeField,
} from '@/components/leaves/earned/EarnedFields';
import { useEarnedEmployee } from '@/components/leaves/earned/EarnedIdentity';
import { EarnedTable, Facts, listParams } from '@/components/leaves/earned/EarnedTable';
import { useExitLeaveTerms, CreatePayrollRun } from './CreatePayrollRun';
import { LeaveCashouts } from './LeaveCashouts';
import { RunAllocations } from './RunAllocations';

const statuses = getFieldOptions('PayrollRuns', 'status');

export function PayrollPage() {
  const url = useGridifyUrlParams();
  const { can } = usePermissions();
  const cashoutAccess = can('leaves.manage') && can('payroll.run');
  const tab = useTabState({
    storageKey: 'payroll',
    tabs: ['runs', 'allocations', ...(cashoutAccess ? ['cashouts'] : [])],
    defaultTab: 'runs',
  });
  const [headerActions, setHeaderActions] = useState<HTMLDivElement | null>(null);
  return (
    <PageHeaderActionsProvider value={headerActions}>
      <div className="flex flex-col gap-6">
        <PageHeader title="Payroll" actions={<div ref={setHeaderActions} />} />
        <PageTabs
          value={tab}
          tabs={[
            { value: 'runs', label: 'Payroll Runs' },
            { value: 'allocations', label: 'Run Allocations' },
            ...(cashoutAccess ? [{ value: 'cashouts', label: 'Leave Cashouts' }] : []),
          ]}
          onValueChange={(value) => {
            if (value === tab) return;
            url.setParams({
              tab: value,
              orderBy: null,
              run: null,
              payslip: null,
              cashout: null,
              approve: null,
              allocationSearch: null,
              allocationRun: null,
              allocationType: null,
              allocationFrom: null,
              allocationTo: null,
            });
          }}
        />
        {tab === 'runs' && <PayrollRuns actions={headerActions} />}
        {tab === 'allocations' && <RunAllocations />}
        {tab === 'cashouts' && <LeaveCashouts />}
      </div>
    </PageHeaderActionsProvider>
  );
}

function PayrollRuns({ actions }: { actions: HTMLDivElement | null }) {
  const url = useGridifyUrlParams({ defaultOrderBy: 'payPeriodEnd desc' });
  const { can } = usePermissions();
  const branch = url.getParam('branchId');
  const status = url.getParam('runStatus');
  const run = url.getParam('run');
  const payslip = url.getParam('payslip');
  const [create, setCreate] = useState(false);
  const query = useRuns<Runs, unknown>(
    { ...listParams(url, { branchId: branch, status }), includeDeleted: false },
    readOptions,
  );
  return (
    <>
      {actions && can('payroll.run') && <RunHeaderAction onClick={() => setCreate(true)} />}
      <FilterBar>
        <ScopeField
          kind="branch"
          label="Branch"
          value={branch}
          empty="All branches"
          onChange={(value) => url.setParam('branchId', value)}
        />
        <Choice
          label="Status"
          options={[{ value: 'all', label: 'All statuses' }, ...statuses]}
          value={status ?? 'all'}
          onChange={(value) => url.setParam('runStatus', value)}
        />
      </FilterBar>
      <EarnedTable
        query={query}
        url={url}
        empty="No payroll runs match these filters."
        onOpen={(row) => url.setParams({ run: row.id, slipPage: null }, false)}
        columns={[
          { label: 'Branch', field: 'branchName', render: (row) => row.branchName },
          { label: 'Period start', field: 'payPeriodStart', render: (row) => row.payPeriodStart },
          { label: 'Period end', field: 'payPeriodEnd', render: (row) => row.payPeriodEnd },
          {
            label: 'Employees',
            field: 'totalEmployeesProcessed',
            render: (row) => row.totalEmployeesProcessed,
          },
          {
            label: 'Gross pay',
            field: 'totalGrossPay',
            render: (row) => money(row.totalGrossPay, row.currency),
          },
          {
            label: 'Net pay',
            field: 'totalNetPay',
            render: (row) => money(row.totalNetPay, row.currency),
          },
          {
            label: 'Status',
            field: 'status',
            render: (row) => getEnumLabel('PayrollRuns', 'status', row.status ?? ''),
          },
        ]}
      />
      {run && (
        <RunDetail
          id={run}
          key={run}
          close={() => url.setParams({ run: null, slipPage: null }, false)}
          onPayslip={(id) => url.setParam('payslip', id, false)}
        />
      )}
      {payslip && (
        <PayslipDetail
          id={payslip}
          key={payslip}
          close={() => url.setParam('payslip', null, false)}
        />
      )}
      {create && (
        <CreatePayrollRun
          initialBranch={branch}
          close={() => setCreate(false)}
          onCreated={(id) => {
            setCreate(false);
            if (id) url.setParam('run', id, false);
          }}
        />
      )}
    </>
  );
}

function RunHeaderAction({ onClick }: { onClick: () => void }) {
  return (
    <PageHeaderActions>
      <PageHeaderButton permission="payroll.run" onClick={onClick}>
        <Plus />
        Create payroll run
      </PageHeaderButton>
    </PageHeaderActions>
  );
}

function money(amount?: number, currency?: string | null) {
  if (amount === undefined) return '-';
  return currency
    ? new Intl.NumberFormat(undefined, { style: 'currency', currency }).format(amount)
    : amount.toLocaleString();
}

const transitions = {
  finalize: {
    title: 'Finalize run',
    description: 'Finalizing consumes the leave reserved for attached payouts.',
    request: finalizeRun,
  },
  cancel: {
    title: 'Cancel run',
    description: 'Cancelling releases draft reservations or reverses finalized unpaid payouts.',
    request: cancelRun,
  },
  delete: {
    title: 'Delete run',
    description: 'Deleting removes this payroll run and releases its draft reservations.',
    request: deleteRun,
  },
  paid: {
    title: 'Mark as paid',
    description: 'Paid payroll runs retain their leave settlements.',
    request: markPaid,
  },
};
type Transition = keyof typeof transitions;

function RunDetail({
  id,
  close,
  onPayslip,
}: {
  id: string;
  close: () => void;
  onPayslip: (id: string) => void;
}) {
  const query = useRun<Run, unknown>(id, readOptions);
  const url = useGridifyUrlParams();
  const { check } = usePermissions();
  const client = useQueryClient();
  const [confirm, setConfirm] = useState<Transition>();
  const run = query.data;
  const page = Math.max(1, Number.parseInt(url.getParam('slipPage') ?? '', 10) || 1);
  const params = new GridifyQueryBuilder()
    .setPage(page)
    .setPageSize(10)
    .addCondition('payrollRunId', ConditionalOperator.Equal, id)
    .build();
  const slips = usePayslips<Payslips, unknown>(params, readOptions);
  const mutation = useMutation({
    mutationFn: async (action: Transition) => {
      if (!run?.concurrencyToken)
        throw new Error('The current payroll run version is unavailable.');
      await transitions[action].request(id, { headers: { 'If-Match': run.concurrencyToken } });
      return action;
    },
    onSuccess: (action) => {
      setConfirm(undefined);
      if (action === 'delete') close();
      void refreshLeave(client);
      toast.add({
        type: 'success',
        title:
          action === 'paid'
            ? 'Payroll run marked as paid'
            : `Payroll run ${action === 'cancel' ? 'cancelled' : action === 'delete' ? 'deleted' : 'finalized'}`,
      });
    },
    onError: (error) => {
      if (getErrorStatus(error) === 412) {
        setConfirm(undefined);
        void query.refetch();
      }
    },
  });
  const canRun = !!run?.branchId && check('payroll.run', { branchId: run.branchId }).allowed;
  const busy = mutation.isPending || query.isFetching || !run?.concurrencyToken;
  const step = confirm ? transitions[confirm] : undefined;
  const status = canRun ? run?.status : undefined;
  return (
    <Sheet
      open
      onOpenChange={(open) => {
        if (!open && !mutation.isPending) close();
      }}
    >
      <SheetContent>
        <SheetHeader>
          <SheetTitle>Payroll run</SheetTitle>
        </SheetHeader>
        <SheetBody className="space-y-5">
          {query.isPending ? 'Loading…' : <FormError error={query.error} />}
          {run && (
            <>
              <Facts
                items={[
                  ['Branch', run.branchName],
                  ['Pay period', `${run.payPeriodStart} – ${run.payPeriodEnd}`],
                  ['Status', getEnumLabel('PayrollRuns', 'status', run.status ?? '')],
                  ['Employees', run.totalEmployeesProcessed],
                  ['Gross pay', money(run.totalGrossPay, run.currency)],
                  ['Deductions', money(run.totalDeductions, run.currency)],
                  ['Net pay', money(run.totalNetPay, run.currency)],
                ]}
              />
              <section className="space-y-3">
                <h3 className="font-semibold">Payslips</h3>
                <EarnedTable
                  query={slips}
                  empty="No payslips in this run."
                  onOpen={(row) => {
                    if (row.id) onPayslip(row.id);
                  }}
                  columns={[
                    {
                      label: 'Employee',
                      render: (row) => (
                        <EntityLink type="employee" id={row.employeeId} label={row.employeeName} />
                      ),
                    },
                    {
                      label: 'Status',
                      render: (row) => getEnumLabel('PaySlips', 'status', row.status ?? ''),
                    },
                    { label: 'Gross', render: (row) => money(row.grossPay, row.currency) },
                    { label: 'Net', render: (row) => money(row.netPay, row.currency) },
                  ]}
                />
                {(slips.data?.count ?? 0) > 10 && (
                  <GridifyPagination
                    page={page}
                    pageSize={10}
                    totalCount={slips.data?.count ?? 0}
                    onPageChange={(value) => url.setParam('slipPage', value, false)}
                  />
                )}
              </section>
            </>
          )}
          <FormError error={mutation.error} />
        </SheetBody>
        {run && (
          <SheetFooter>
            <Button
              variant="outline"
              nativeButton={false}
              render={
                <Link to={`/payroll?tab=allocations&allocationRun=${encodeURIComponent(id)}`} />
              }
            >
              View allocations
            </Button>
            {(status === RunStatus.Draft || status === RunStatus.Cancelled) && (
              <Button
                variant="outline"
                disabled={busy}
                onClick={() => {
                  mutation.reset();
                  setConfirm('delete');
                }}
              >
                Delete run
              </Button>
            )}
            {(status === RunStatus.Draft || status === RunStatus.Generated) && (
              <Button
                variant="outline"
                disabled={busy}
                onClick={() => {
                  mutation.reset();
                  setConfirm('cancel');
                }}
              >
                Cancel run
              </Button>
            )}
            {status === RunStatus.Draft && (
              <Button
                disabled={busy}
                onClick={() => {
                  mutation.reset();
                  setConfirm('finalize');
                }}
              >
                Finalize run
              </Button>
            )}
            {status === RunStatus.Generated && (
              <Button
                disabled={busy}
                onClick={() => {
                  mutation.reset();
                  setConfirm('paid');
                }}
              >
                Mark as paid
              </Button>
            )}
          </SheetFooter>
        )}
        {step && confirm && (
          <ConfirmDialog
            open
            onOpenChange={(open) => {
              if (!open) setConfirm(undefined);
            }}
            title={step.title}
            description={
              <>
                <p>{step.description}</p>
                <FormError error={mutation.error} />
              </>
            }
            confirmLabel={step.title}
            variant={confirm === 'finalize' || confirm === 'paid' ? 'default' : 'destructive'}
            confirmDisabled={busy}
            isLoading={mutation.isPending}
            onConfirm={async () => {
              try {
                await mutation.mutateAsync(confirm);
                return true;
              } catch {
                return false;
              }
            }}
          />
        )}
      </SheetContent>
    </Sheet>
  );
}

function PayslipDetail({ id, close }: { id: string; close: () => void }) {
  const query = usePayslip<Payslip, unknown>(id, readOptions);
  const { check } = usePermissions();
  const client = useQueryClient();
  const [confirm, setConfirm] = useState(false);
  const slip = query.data;
  const [legacyDays, setLegacyDays] = useState<number>();
  const organizationEarning = (slip?.lineItems ?? []).some(
    (item) => !item.deletedAt && item.componentName === 'Leave Encashment',
  );
  const employee = useEarnedEmployee(organizationEarning && confirm ? slip?.employeeId : undefined);
  const terms = useExitLeaveTerms(
    organizationEarning && confirm ? slip?.employeeId : undefined,
    slip?.branchId,
    employee.data?.exitDate,
  );
  const verified = !organizationEarning || !!terms.schedule.data || terms.legacy;
  const needsLegacyDays = organizationEarning && terms.legacy;
  const mutation = useRegenerate({
    request: { headers: { 'If-Match': slip?.concurrencyToken } },
    mutation: {
      onSuccess: () => {
        setConfirm(false);
        void refreshLeave(client);
        toast.add({ type: 'success', title: 'Payslip regenerated' });
      },
      onError: (error) => {
        if (getErrorStatus(error) === 412) {
          setConfirm(false);
          void query.refetch();
        }
      },
    },
  });
  const canRegenerate =
    slip?.status === PayslipStatus.Draft &&
    !!slip.branchId &&
    (check('payroll.run', { branchId: slip.branchId, departmentId: slip.departmentId }).allowed ||
      check('payroll.manage', { branchId: slip.branchId, departmentId: slip.departmentId })
        .allowed);
  return (
    <Sheet
      open
      onOpenChange={(open) => {
        if (!open && !mutation.isPending) close();
      }}
    >
      <SheetContent>
        <SheetHeader>
          <SheetTitle>Payslip</SheetTitle>
        </SheetHeader>
        <SheetBody className="space-y-5">
          {query.isPending ? 'Loading…' : <FormError error={query.error} />}
          {slip && (
            <>
              <Facts
                items={[
                  [
                    'Employee',
                    <EntityLink type="employee" id={slip.employeeId} label={slip.employeeName} />,
                  ],
                  ['Pay period', `${slip.payPeriodStart} – ${slip.payPeriodEnd}`],
                  ['Status', getEnumLabel('PaySlips', 'status', slip.status ?? '')],
                  ['Gross pay', money(slip.grossPay, slip.currency)],
                  ['Deductions', money(slip.totalDeductions, slip.currency)],
                  ['Net pay', money(slip.netPay, slip.currency)],
                ]}
              />
              <section className="space-y-3">
                <h3 className="font-semibold">Earnings and deductions</h3>
                <EarnedTable
                  query={{
                    isPending: false,
                    error: null,
                    data: { data: (slip.lineItems ?? []).filter((row) => !row.deletedAt) },
                  }}
                  empty="No payslip line items."
                  columns={[
                    { label: 'Component', render: (row) => row.componentName ?? '-' },
                    { label: 'Type', render: (row) => enumLabel(row.componentType) },
                    { label: 'Amount', render: (row) => money(row.amount, slip.currency) },
                  ]}
                />
              </section>
            </>
          )}
          <FormError error={mutation.error} />
        </SheetBody>
        {canRegenerate && (
          <SheetFooter>
            <Button
              disabled={!slip?.concurrencyToken || mutation.isPending || query.isFetching}
              onClick={() => setConfirm(true)}
            >
              Regenerate payslip
            </Button>
          </SheetFooter>
        )}
        <ConfirmDialog
          open={confirm}
          onOpenChange={setConfirm}
          title="Regenerate payslip?"
          description={
            <>
              <p>The calculation reuses any approved leave payouts attached to this payslip.</p>
              {needsLegacyDays && (
                <DaysField
                  label="Reviewed legacy leave balance for encashment"
                  value={legacyDays}
                  onChange={setLegacyDays}
                />
              )}
              {organizationEarning && !verified && (
                <p className="text-sm text-muted-foreground">
                  The exit coverage and benefit schedule must be available before regenerating this
                  leave encashment.
                </p>
              )}
              <FormError error={mutation.error} />
            </>
          }
          confirmLabel="Regenerate"
          variant="default"
          isLoading={mutation.isPending}
          confirmDisabled={
            !slip?.concurrencyToken ||
            query.isFetching ||
            !verified ||
            (needsLegacyDays && (legacyDays === undefined || legacyDays < 0))
          }
          onConfirm={async () => {
            try {
              await mutation.mutateAsync({
                id,
                data: {
                  fnfEmployeeDetails:
                    needsLegacyDays && slip?.employeeId
                      ? { employeeId: slip.employeeId, activeLeaveBalance: legacyDays }
                      : undefined,
                },
              });
              return true;
            } catch {
              return false;
            }
          }}
        />
      </SheetContent>
    </Sheet>
  );
}
