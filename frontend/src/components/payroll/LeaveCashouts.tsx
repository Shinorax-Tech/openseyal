import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { seyalFeaturesLeaveManagementRequestsGetRequestsEndpoint as getLeaveRequests } from '@/api/endpoints/leave-management/leave-management';
import { SearchSelect } from '@/components/common/SearchSelect';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';
import { refreshLeave } from '@/lib/leaveQueries';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useQueryClient } from '@tanstack/react-query';
import {
  useSeyalFeaturesLeaveManagementLeavePoliciesListStatutoryLeaveCashoutsEndpoint as useCashouts,
  useSeyalFeaturesLeaveManagementLeavePoliciesGetStatutoryLeaveCashoutEndpoint as useCashout,
  useSeyalFeaturesLeaveManagementLeavePoliciesApproveStatutoryLeaveCashoutEndpoint as useApprove,
  useSeyalFeaturesLeaveManagementLeavePoliciesVoidStatutoryLeaveCashoutEndpoint as useVoid,
} from '@/api/endpoints/leave-policies/leave-policies';
import {
  SeyalDomainEntitiesLeaveEarnedLeaveRegime as Regime,
  SeyalDomainEntitiesLeaveStatutoryLeaveCashoutKind as Kind,
  SeyalDomainEntitiesLeaveStatutoryLeaveCashoutState as State,
  SeyalDomainEntitiesLeaveOshWorkerCategory as Worker,
  SeyalDomainEntitiesLeaveStatutoryEarnedLeaveRounding as Rounding,
  type GridifyPagingOfSeyalFeaturesLeaveManagementLeavePoliciesStatutoryLeaveCashoutListItem as Cashouts,
  type SeyalFeaturesLeaveManagementLeavePoliciesStatutoryLeaveCashoutResponse as Cashout,
} from '@/api/models';
import { LookupContext } from '@/api/contextLookups';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { FilterBar } from '@/components/common/filters/FilterBar';
import { Button } from '@/components/ui/button';
import {
  Dialog,
  DialogBody,
  DialogContent,
  DialogFooter,
  DialogGrid,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import {
  Sheet,
  SheetBody,
  SheetContent,
  SheetFooter,
  SheetHeader,
  SheetTitle,
} from '@/components/ui/sheet';
import { toast } from '@/components/ui/toast';
import { Plus } from '@/components/ui/icons';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { usePermissions } from '@/hooks/usePermissions';
import { getErrorStatus } from '@/lib/errorUtils';
import {
  Choice,
  DateField,
  DaysField,
  enumLabel,
  enumOptions,
  Field,
  FormError,
  readOptions,
  ScopeField,
  TextField,
} from '@/components/leaves/earned/EarnedFields';
import {
  BranchName,
  EmployeeName,
  useDatedAssignment,
  useEarnedEmployee,
} from '@/components/leaves/earned/EarnedIdentity';
import { EarnedTable, Facts, listParams } from '@/components/leaves/earned/EarnedTable';
import { PageHeaderActions } from '@/components/common/PageHeaderActions';

const sourceOptions = [
  { value: Regime.OshCode, label: 'OSH Code' },
  { value: Regime.TamilNaduShops, label: 'Tamil Nadu Shops and Establishments' },
] as const;
const kinds = [
  { value: Kind.YearEndExcess, label: 'Year-end excess' },
  { value: Kind.YearEndOnDemand, label: 'Year-end on demand' },
  { value: Kind.Separation, label: 'Separation' },
] as const;

export function LeaveCashouts() {
  const url = useGridifyUrlParams({ defaultOrderBy: 'asOf desc' });
  const employeeId = url.getParam('employeeId'),
    branchId = url.getParam('branchId');
  const kind = url.getParam('kind'),
    state = url.getParam('state'),
    asOf = url.getParam('asOf');
  const id = url.getParam('cashout');
  const employee = useEarnedEmployee(employeeId);
  const { can, check } = usePermissions();
  const permitted = can('leaves.manage') && can('payroll.run');
  const [approve, setApprove] = useState(() => url.getParam('approve') === 'true' && permitted);
  const query = useCashouts<Cashouts, unknown>(
    listParams(url, { employeeId, branchId, kind, state, asOf }),
    { query: { ...readOptions.query, enabled: permitted } },
  );
  if (!permitted)
    return (
      <p className="text-sm text-muted-foreground">
        Leave Cashouts requires Leave Management and Payroll Run access.
      </p>
    );

  const closeApprove = () => {
    setApprove(false);
    if (url.getParam('approve')) url.setParam('approve', null, false);
  };
  return (
    <>
      <PageHeaderActions>
        <PageHeaderButton
          permission="payroll.run"
          disabled={!check('leaves.manage').allowed}
          onClick={() => setApprove(true)}
        >
          <Plus />
          Approve cashout
        </PageHeaderButton>
      </PageHeaderActions>
      <FilterBar>
        <ScopeField
          kind="employee"
          label="Employee"
          value={employeeId}
          name={employee.name}
          empty="All employees"
          onChange={(value) => url.setParam('employeeId', value)}
        />
        <ScopeField
          kind="branch"
          label="Branch"
          context={LookupContext.PayrollRunTarget}
          value={branchId}
          empty="All branches"
          onChange={(value) => url.setParam('branchId', value)}
        />
        <Choice
          label="Payout kind"
          value={kind ?? 'all'}
          options={[{ value: 'all', label: 'All kinds' }, ...kinds]}
          onChange={(value) => url.setParam('kind', value)}
        />
        <Choice
          label="State"
          value={state ?? 'all'}
          options={[{ value: 'all', label: 'All states' }, ...enumOptions(State)]}
          onChange={(value) => url.setParam('state', value)}
        />
        <DateField
          label="Assessment date"
          placeholder="All dates"
          value={asOf}
          onChange={(value) => url.setParam('asOf', value)}
        />
      </FilterBar>
      <EarnedTable
        query={query}
        url={url}
        empty="No cashouts match these filters."
        onOpen={(row) => url.setParam('cashout', row.id, false)}
        columns={[
          { label: 'Employee', render: (row) => <EmployeeName id={row.employeeId} /> },
          { label: 'Branch', render: (row) => <BranchName id={row.branchId} /> },
          { label: 'Source', field: 'sourceRegime', render: (row) => enumLabel(row.sourceRegime) },
          { label: 'Assessment date', field: 'asOf', render: (row) => row.asOf },
          { label: 'Payout kind', field: 'kind', render: (row) => enumLabel(row.kind) },
          { label: 'Days', field: 'days', render: (row) => row.days },
          { label: 'Payout', field: 'payoutAmount', render: (row) => row.payoutAmount },
          { label: 'Taxable amount', field: 'taxableAmount', render: (row) => row.taxableAmount },
          { label: 'State', field: 'state', render: (row) => enumLabel(row.state) },
        ]}
      />
      {id && <CashoutDetail key={id} id={id} close={() => url.setParam('cashout', null, false)} />}
      {approve && (
        <ApproveCashout
          initialEmployee={employeeId}
          initialBranch={branchId}
          initialDate={asOf}
          initialKind={kinds.find((option) => option.value === kind)?.value}
          close={closeApprove}
          onApproved={(quote) => {
            setApprove(false);
            url.setParams({ cashout: quote.id, approve: null }, false);
          }}
        />
      )}
    </>
  );
}

function CashoutDetail({ id, close }: { id: string; close: () => void }) {
  const query = useCashout<Cashout, unknown>(id, readOptions);
  const client = useQueryClient();
  const { check } = usePermissions();
  const [confirm, setConfirm] = useState(false);
  const quote = query.data;
  const mutation = useVoid({
    request: { headers: { 'If-Match': quote?.concurrencyToken } },
    mutation: {
      onSuccess: () => {
        setConfirm(false);
        void refreshLeave(client);
        toast.add({ type: 'success', title: 'Cashout voided' });
      },
      onError: (error) => {
        if (getErrorStatus(error) === 412) {
          setConfirm(false);
          void query.refetch();
        }
      },
    },
  });
  return (
    <Sheet
      open
      onOpenChange={(open) => {
        if (!open) close();
      }}
    >
      <SheetContent>
        <SheetHeader>
          <SheetTitle>Leave cashout</SheetTitle>
        </SheetHeader>
        <SheetBody className="space-y-4">
          {query.isPending ? 'Loading…' : <FormError error={query.error} />}
          {quote && (
            <Facts
              items={[
                ['Employee', <EmployeeName id={quote.employeeId} />],
                ['Assessment date', quote.asOf],
                ['Statutory source', enumLabel(quote.sourceRegime)],
                ['Payout kind', enumLabel(quote.kind)],
                ['State', enumLabel(quote.state)],
                ['Days', quote.days],
                ['Unposted separation days', quote.unpostedSeparationDays],
                ['Daily wage', quote.dailyWage],
                ['Approved payout', quote.payoutAmount],
                ['Taxable amount', quote.taxableAmount],
                ...(quote.paySlipId
                  ? [
                      [
                        'Payslip',
                        <Link
                          className="text-primary underline"
                          to={`/payroll?payslip=${quote.paySlipId}`}
                        >
                          Open payslip
                        </Link>,
                      ] as [string, React.ReactNode],
                    ]
                  : []),
              ]}
            />
          )}
          <FormError error={mutation.error} />
        </SheetBody>
        {quote?.state === State.Approved &&
          check('leaves.manage').allowed &&
          check('payroll.run').allowed && (
            <SheetFooter>
              <Button
                variant="destructive"
                disabled={mutation.isPending || query.isFetching}
                onClick={() => setConfirm(true)}
              >
                Void cashout
              </Button>
            </SheetFooter>
          )}
        <ConfirmDialog
          open={confirm}
          onOpenChange={setConfirm}
          title="Void cashout?"
          description={
            <>
              <p>This releases the days reserved for this payout.</p>
              <FormError error={mutation.error} />
            </>
          }
          confirmLabel="Void cashout"
          isLoading={mutation.isPending}
          onConfirm={async () => {
            if (quote?.state !== State.Approved || query.isFetching) return false;
            try {
              await mutation.mutateAsync({ id });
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

function ApproveCashout({
  initialEmployee,
  initialBranch,
  initialDate,
  initialKind,
  close,
  onApproved,
}: {
  initialEmployee: string | null;
  initialBranch: string | null;
  initialDate: string | null;
  initialKind?: Kind;
  close: () => void;
  onApproved: (quote: Cashout) => void;
}) {
  const client = useQueryClient();
  const { check } = usePermissions();
  const [employeeId, setEmployee] = useState(initialEmployee);
  const [targetBranch, setBranch] = useState(initialBranch);
  const [kind, setKind] = useState<Kind>(initialKind ?? Kind.YearEndExcess);
  const [source, setSource] = useState<Regime>();
  const [asOf, setDate] = useState(initialDate ?? '');
  const [days, setDays] = useState<number>();
  const [dailyWage, setWage] = useState<number>();
  const [taxableAmount, setTaxable] = useState<number>();
  const [wageEvidence, setEvidence] = useState('');
  const [reviewReference, setReference] = useState('');
  const [refusedRequestId, setRefused] = useState('');
  const [reviewedOshWorkerCategory, setWorker] = useState<Worker>();
  const [approvedOshRounding, setRounding] = useState<Rounding>();
  const employee = useEarnedEmployee(employeeId);
  const separation = kind === Kind.Separation;
  const exitDate = employee.data?.exitDate;
  const effectiveDate = separation ? (exitDate ?? asOf) : asOf;
  const assignment = useDatedAssignment(employeeId, effectiveDate);
  const branchId = assignment?.branchId ?? targetBranch;
  const regime = separation ? source : Regime.OshCode;
  const mutation = useApprove({
    mutation: {
      onSuccess: (quote) => {
        onApproved(quote);
        void refreshLeave(client);
        toast.add({ type: 'success', title: 'Cashout approved' });
      },
    },
  });
  const target = { branchId, departmentId: assignment?.departmentId };
  const allowed =
    !!branchId && check('leaves.manage', target).allowed && check('payroll.run', target).allowed;
  const missingExit = separation && !!employee.data && !exitDate;
  const validDate = separation ? !!effectiveDate && !missingExit : effectiveDate.endsWith('-12-31');
  const valid =
    !!employeeId &&
    allowed &&
    validDate &&
    !!regime &&
    days !== undefined &&
    days >= 0 &&
    (separation || days > 0) &&
    dailyWage !== undefined &&
    dailyWage >= 0 &&
    (days === 0 || dailyWage > 0) &&
    taxableAmount !== undefined &&
    taxableAmount >= 0 &&
    !!wageEvidence.trim() &&
    !!reviewReference.trim();
  const showOshInputs = separation && regime === Regime.OshCode;
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      employeeId !== initialEmployee ||
      targetBranch !== initialBranch ||
      kind !== (initialKind ?? Kind.YearEndExcess) ||
      asOf !== (initialDate ?? '') ||
      days !== undefined ||
      dailyWage !== undefined ||
      taxableAmount !== undefined ||
      Boolean(source || wageEvidence.trim() || reviewReference.trim() || refusedRequestId) ||
      reviewedOshWorkerCategory !== undefined ||
      approvedOshRounding !== undefined,
    disabled: mutation.isPending,
    onClose: close,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader>
          <DialogTitle>Approve statutory leave cashout</DialogTitle>
        </DialogHeader>
        <form
          className="dialog-form"
          onSubmit={(event) => {
            event.preventDefault();
            if (!valid || !employeeId || mutation.isPending) return;
            mutation.mutate({
              data: {
                employeeId,
                asOf: effectiveDate,
                kind,
                sourceRegime: regime,
                days,
                dailyWage,
                taxableAmount,
                wageEvidence: wageEvidence.trim(),
                reviewReference: reviewReference.trim(),
                refusedRequestId:
                  separation && regime === Regime.TamilNaduShops
                    ? refusedRequestId.trim() || undefined
                    : undefined,
                reviewedOshWorkerCategory: showOshInputs ? reviewedOshWorkerCategory : undefined,
                approvedOshRounding: showOshInputs ? approvedOshRounding : undefined,
              },
            });
          }}
        >
          <DialogBody className="space-y-5">
            <DialogGrid>
              <ScopeField
                kind="employee"
                label="Employee"
                value={employeeId}
                name={employee.name}
                onChange={(value) => {
                  setEmployee(value);
                  setRefused('');
                  setDate('');
                  setBranch(null);
                }}
              />
              {assignment?.branchId ? (
                <Facts items={[['Dated branch', assignment.branchName]]} />
              ) : (
                <ScopeField
                  kind="branch"
                  label="Assessment branch"
                  value={branchId}
                  context={LookupContext.PayrollRunTarget}
                  onChange={setBranch}
                />
              )}
              <Choice label="Payout kind" value={kind} options={kinds} onChange={setKind} />
              {separation ? (
                <Choice
                  label="Statutory source"
                  value={source}
                  options={sourceOptions}
                  onChange={setSource}
                />
              ) : (
                <Facts items={[['Statutory source', 'OSH Code']]} />
              )}
              {separation && exitDate ? (
                <Facts items={[['Recorded exit date', exitDate]]} />
              ) : (
                <DateField
                  label={separation ? 'Recorded exit date' : 'December 31 assessment date'}
                  value={effectiveDate}
                  onChange={setDate}
                />
              )}
            </DialogGrid>
            {separation ? (
              <p className="text-sm text-muted-foreground">
                Approve one assessment for each applicable source, including entitlement from former
                coverage. Enter zero days when the reviewed source has no payable entitlement.
              </p>
            ) : (
              <p className="text-sm text-muted-foreground">
                {kind === Kind.YearEndExcess
                  ? 'Use payable days for excess payouts. Approve a supplemental payout when more days become payable.'
                  : 'Review the worker’s year-end encashment request.'}
              </p>
            )}
            {showOshInputs && (
              <DialogGrid>
                <Choice
                  label="Reviewed OSH worker category"
                  value={reviewedOshWorkerCategory}
                  options={enumOptions(Worker)}
                  onChange={setWorker}
                  placeholder="Use published profile"
                />
                <Choice
                  label="Approved rounding"
                  value={approvedOshRounding}
                  options={enumOptions(Rounding)}
                  onChange={setRounding}
                  placeholder="Use published profile"
                />
              </DialogGrid>
            )}
            {separation && regime === Regime.TamilNaduShops && employeeId && (
              <RefusedRequestField
                employeeId={employeeId}
                value={refusedRequestId}
                onChange={setRefused}
              />
            )}
            <fieldset className="space-y-3">
              <legend className="font-semibold">Wages and tax review</legend>
              <DialogGrid>
                <DaysField label="Days reviewed for payout" value={days} onChange={setDays} />
                <DaysField label="Reviewed daily wage" value={dailyWage} onChange={setWage} />
                <DaysField
                  label="Reviewed taxable amount"
                  value={taxableAmount}
                  onChange={setTaxable}
                />
                <TextField
                  label="Wage evidence"
                  value={wageEvidence}
                  onChange={setEvidence}
                  maxLength={500}
                  required
                />
                <TextField
                  label="Approval and tax review reference"
                  value={reviewReference}
                  onChange={setReference}
                  maxLength={200}
                  required
                />
              </DialogGrid>
            </fieldset>
            {missingExit && (
              <p className="text-sm text-muted-foreground">
                Record the employee’s exit before reviewing a separation payout.
              </p>
            )}
            {!allowed && (
              <p className="text-sm text-muted-foreground">
                Choose a branch in both management scopes.
              </p>
            )}
            <FormError error={mutation.error} />
            {separation && employeeId && !!mutation.error && (
              <Link
                to={`/leaves/admin/earned-review?employeeId=${employeeId}&branchId=${branchId ?? ''}&through=${effectiveDate}&assessment=true&separation=true`}
                className="text-sm text-primary underline"
              >
                Open Earned Leave Review
              </Link>
            )}
          </DialogBody>
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              onClick={requestClose}
              disabled={mutation.isPending}
            >
              Cancel
            </Button>
            <Button type="submit" disabled={!valid || mutation.isPending}>
              {mutation.isPending ? 'Approving…' : 'Approve payout'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}

function RefusedRequestField({
  employeeId,
  value,
  onChange,
}: {
  employeeId: string;
  value: string;
  onChange: (value: string) => void;
}) {
  const { can } = usePermissions();
  if (!can('leaves.read'))
    return (
      <p className="text-sm text-muted-foreground">
        Leave Read access is required to select a qualifying refused request.
      </p>
    );
  async function searchRequests(search: string, signal?: AbortSignal) {
    const builder = createResourceQueryBuilder('LeaveRequests')
      .setPageSize(10)
      .addResourceOrderBy('startDate', true)
      .addResourceCondition('employeeId', ConditionalOperator.Equal, employeeId)
      .and()
      .addResourceCondition('type', ConditionalOperator.Equal, 'Earned')
      .and()
      .addResourceCondition('status', ConditionalOperator.Equal, 'Rejected');
    if (search)
      builder.and().addResourceCondition('reason', ConditionalOperator.Contains, search, false);
    const result = await getLeaveRequests(
      { ...builder.build(), actionableOnly: false },
      undefined,
      signal,
    );
    return (result.data ?? []).flatMap((request) =>
      request.id
        ? [
            {
              value: request.id,
              label: `${request.startDate ?? '-'} to ${request.endDate ?? '-'} · ${request.totalDays ?? 0} days`,
              subLabel: request.reason ?? undefined,
            },
          ]
        : [],
    );
  }
  return (
    <Field label="Qualifying refused request">
      {(id) => (
        <SearchSelect
          key={employeeId}
          id={id}
          value={value || null}
          onValueChange={(next) => onChange(next ?? '')}
          loadOptions={searchRequests}
          searchPlaceholder="Search request reasons"
          defaultOption={{ value: null, label: 'No request selected' }}
        />
      )}
    </Field>
  );
}
