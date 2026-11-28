import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { refreshLeave } from '@/lib/leaveQueries';
import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import {
  seyalFeaturesLeaveManagementLeavePoliciesGetStatutoryLeaveCashoutEndpoint as getQuote,
  useSeyalFeaturesLeaveManagementLeavePoliciesListStatutoryLeaveCashoutsEndpoint as useQuotes,
  useSeyalFeaturesLeaveManagementLeavePoliciesListStatutoryLeaveGrantsEndpoint as useGrants,
  useSeyalFeaturesLeaveManagementLeavePoliciesGetEarnedLeaveCoverageEndpoint as useCoverage,
  useSeyalFeaturesLeaveManagementLeavePoliciesGetEarnedLeaveBenefitScheduleEndpoint as useSchedule,
} from '@/api/endpoints/leave-policies/leave-policies';
import { seyalFeaturesPayrollRunsCreatePayrollRunEndpoint as createRun } from '@/api/endpoints/payroll-runs/payroll-runs';
import { seyalFeaturesCoreHRSeparationsGetSeparationsEndpoint as listSeparations } from '@/api/endpoints/core-hr/core-hr';
import {
  SeyalDomainEnumsPayrollRunType as RunType,
  SeyalDomainEntitiesLeaveEarnedLeaveRegime as Regime,
  SeyalDomainEntitiesLeaveStatutoryLeaveCashoutKind as Kind,
  SeyalDomainEntitiesLeaveStatutoryLeaveCashoutState as State,
  type SeyalFeaturesCoreHRSeparationsSeparationResponse as Separation,
  type SeyalFeaturesLeaveManagementLeavePoliciesEarnedLeaveCoverageResponse as Coverage,
  type SeyalFeaturesLeaveManagementLeavePoliciesEarnedLeaveBenefitScheduleResponse as Schedule,
  type SeyalFeaturesLeaveManagementLeavePoliciesStatutoryLeaveCashoutListItem as Quote,
  type GridifyPagingOfSeyalFeaturesLeaveManagementLeavePoliciesStatutoryLeaveCashoutListItem as Quotes,
  type SeyalFeaturesPayrollRunsCreatePayrollRunRequest as RunDraft,
} from '@/api/models';
import { LookupContext } from '@/api/contextLookups';
import { SearchSelect } from '@/components/common/SearchSelect';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { TableActionButton } from '@/components/common/TableActionButton';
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
import { Trash2 } from '@/components/ui/icons';
import { toast } from '@/components/ui/toast';
import { usePermissions } from '@/hooks/usePermissions';
import { getErrorStatus } from '@/lib/errorUtils';
import { ConditionalOperator as Op, GridifyQueryBuilder } from '@/lib/gridify';
import {
  CheckField,
  Choice,
  DateField,
  DaysField,
  enumLabel,
  FormError,
  readOptions,
  ScopeField,
} from '@/components/leaves/earned/EarnedFields';
import { EmployeeName } from '@/components/leaves/earned/EarnedIdentity';
import { EarnedTable, Facts } from '@/components/leaves/earned/EarnedTable';
import { PayrollSchedulePicker } from './PayrollSchedulePicker';

const runTypes = [
  { value: RunType.Regular, label: 'Regular' },
  { value: RunType.OffCycle, label: 'Off cycle' },
  { value: RunType.FullAndFinalSettlement, label: 'Full and final settlement' },
];
const regimes = [Regime.OshCode, Regime.TamilNaduShops] as const;
type Source = (typeof regimes)[number];
type Exit = Separation & { employeeId: string; lastWorkingDay: string };
type ExitInput = { legacyDays?: number; ready?: boolean };
type Selection = Quote & { id: string };

export function CreatePayrollRun({
  close,
  onCreated,
  initialBranch,
}: {
  close: () => void;
  onCreated: (id?: string) => void;
  initialBranch: string | null;
}) {
  const [branchId, setBranch] = useState(initialBranch);
  const [payScheduleId, setPayScheduleId] = useState<string | null>(null);
  const [runType, setType] = useState<RunType>(RunType.Regular);
  const [payPeriodStart, setStart] = useState('');
  const [payPeriodEnd, setEnd] = useState('');
  const [payDate, setDate] = useState('');
  const [exits, setExits] = useState<Exit[]>([]);
  const [inputs, setInputs] = useState<Record<string, ExitInput>>({});
  const [selected, setSelected] = useState<Selection[]>([]);
  const [review, setReview] = useState(false);
  const [quoteConflict, setQuoteConflict] = useState<string>();
  const client = useQueryClient();
  const { can, check } = usePermissions();
  const fnf = runType === RunType.FullAndFinalSettlement;
  const isRegular = runType === RunType.Regular;
  const canReadQuotes = can('leaves.manage') && can('payroll.run');
  const setup = !!(
    branchId &&
    payScheduleId &&
    payPeriodStart &&
    payPeriodEnd &&
    payDate &&
    payPeriodStart <= payPeriodEnd &&
    payPeriodEnd <= payDate &&
    check('payroll.run', { branchId }).allowed
  );

  const mutation = useMutation({
    mutationFn: async (data: Omit<RunDraft, 'statutoryLeaveCashouts'>) => {
      const statutoryLeaveCashouts = await Promise.all(
        selected.map(async (selection) => {
          let quote;
          try {
            quote = await getQuote(selection.id);
          } catch (error) {
            setQuoteConflict(selection.id);
            throw error;
          }
          if (
            quote.state !== State.Approved ||
            quote.employeeId !== selection.employeeId ||
            quote.asOf !== selection.asOf ||
            quote.payoutAmount !== selection.payoutAmount ||
            quote.sourceRegime !== selection.sourceRegime ||
            quote.days !== selection.days ||
            quote.taxableAmount !== selection.taxableAmount ||
            quote.kind !== selection.kind
          ) {
            setQuoteConflict(selection.id);
            throw new Error(
              'A selected cashout changed. Review the current quote and update your selection.',
            );
          }
          return { id: quote.id, ifMatch: quote.concurrencyToken };
        }),
      );
      return createRun({ ...data, statutoryLeaveCashouts });
    },
    onSuccess: (run) => {
      onCreated(run.id);
      void refreshLeave(client);
      toast.add({ type: 'success', title: 'Payroll run created' });
    },
    onError: (error) => {
      if (getErrorStatus(error) === 412) setReview(false);
      void refreshLeave(client);
    },
  });
  const changeSetup = (update: () => void) => {
    update();
    setReview(false);
    setExits([]);
    setInputs({});
    setSelected([]);
    setQuoteConflict(undefined);
    mutation.reset();
  };
  const changeChoice = (quote: Selection, checked: boolean) => {
    setReview(false);
    setQuoteConflict(undefined);
    mutation.reset();
    setSelected((current) =>
      checked
        ? [
            ...current.filter(
              (item) =>
                item.id !== quote.id &&
                (!fnf ||
                  item.employeeId !== quote.employeeId ||
                  item.sourceRegime !== quote.sourceRegime),
            ),
            quote,
          ]
        : current.filter((item) => item.id !== quote.id),
    );
  };
  const ready =
    setup && (!fnf || (exits.length > 0 && exits.every((exit) => inputs[exit.employeeId]?.ready)));
  const submit = () => {
    if (!branchId || !ready || mutation.isPending) return;
    if (!review) {
      setReview(true);
      return;
    }
    mutation.mutate({
      branchId,
      payScheduleId,
      runType,
      payPeriodStart,
      payPeriodEnd,
      payDate,
      fnfEmployeeDetails: fnf
        ? exits.map(({ employeeId }) => ({
            employeeId,
            activeLeaveBalance: inputs[employeeId]?.legacyDays ?? 0,
          }))
        : undefined,
    });
  };

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      branchId !== initialBranch ||
      Boolean(
        payScheduleId ||
        payPeriodStart ||
        payPeriodEnd ||
        payDate ||
        exits.length ||
        selected.length,
      ) ||
      runType !== RunType.Regular,
    disabled: mutation.isPending,
    onClose: close,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="wide">
        <DialogHeader>
          <DialogTitle>Create payroll run</DialogTitle>
        </DialogHeader>
        <DialogBody className="space-y-6">
          <PayrollSchedulePicker
            value={payScheduleId}
            onChange={(value) => changeSetup(() => setPayScheduleId(value))}
            disabled={mutation.isPending}
          />
          <fieldset className="space-y-3" disabled={mutation.isPending}>
            <legend className="font-semibold">Run details</legend>
            <DialogGrid columns={3}>
              <ScopeField
                kind="branch"
                label="Branch"
                value={branchId}
                onChange={(value) => changeSetup(() => setBranch(value))}
                context={LookupContext.PayrollRunTarget}
              />
              <Choice
                label="Run type"
                value={runType}
                options={runTypes}
                onChange={(value) => changeSetup(() => setType(value))}
              />
              <DateField
                label="Period start"
                value={payPeriodStart}
                onChange={(value) => changeSetup(() => setStart(value))}
              />
              <DateField
                label="Period end"
                value={payPeriodEnd}
                onChange={(value) => changeSetup(() => setEnd(value))}
              />
              <DateField
                label="Pay date"
                value={payDate}
                onChange={(value) => changeSetup(() => setDate(value))}
              />
            </DialogGrid>
          </fieldset>
          {setup && branchId && (
            <>
              <section className="space-y-3">
                <h3 className="font-semibold">Eligible employees</h3>
                {fnf ? (
                  <ExitPicker
                    branchId={branchId}
                    periodEnd={payPeriodEnd}
                    onSelect={(exit) => {
                      setReview(false);
                      setExits((current) =>
                        current.some((item) => item.employeeId === exit.employeeId)
                          ? current
                          : [...current, exit],
                      );
                    }}
                  />
                ) : (
                  <p className="text-sm text-muted-foreground">
                    Payroll determines eligible employees for the selected branch and dates.
                  </p>
                )}
              </section>
              {fnf &&
                exits.map((exit) => (
                  <section key={exit.employeeId} className="space-y-3 rounded-lg border p-4">
                    <div className="flex items-center justify-between gap-2">
                      <h3 className="font-semibold">
                        <EmployeeName id={exit.employeeId} /> · {exit.lastWorkingDay}
                      </h3>
                      <TableActionButton
                        label="Remove employee"
                        tone="destructive"
                        disabled={mutation.isPending}
                        onClick={() => {
                          setReview(false);
                          setExits((current) =>
                            current.filter((row) => row.employeeId !== exit.employeeId),
                          );
                          setInputs((current) =>
                            Object.fromEntries(
                              Object.entries(current).filter(([id]) => id !== exit.employeeId),
                            ),
                          );
                          setSelected((current) =>
                            current.filter((item) => item.employeeId !== exit.employeeId),
                          );
                        }}
                      >
                        <Trash2 />
                      </TableActionButton>
                    </div>
                    <ExitTerms
                      exit={exit}
                      branchId={branchId}
                      input={inputs[exit.employeeId]}
                      onChange={(value) => {
                        setReview(false);
                        setInputs((current) => ({ ...current, [exit.employeeId]: value }));
                      }}
                    />
                    {canReadQuotes ? (
                      <ExitQuotes
                        exit={exit}
                        branchId={branchId}
                        selected={selected.filter((quote) => quote.employeeId === exit.employeeId)}
                        onToggle={changeChoice}
                      />
                    ) : (
                      <p className="text-sm text-muted-foreground">
                        Leave Management access is required to select separation cashouts.
                      </p>
                    )}
                  </section>
                ))}
              {isRegular && canReadQuotes && (
                <QuotePicker
                  title="Approved year-end cashouts"
                  branchId={branchId}
                  through={payDate}
                  selected={selected}
                  onToggle={changeChoice}
                />
              )}
              {selected.length > 0 && (
                <p className="text-sm text-muted-foreground">{selected.length} selected cashouts</p>
              )}
              {review && (
                <section className="space-y-3 border-t pt-4">
                  <h3 className="font-semibold">Review payroll run</h3>
                  <Facts
                    items={[
                      ['Run type', runTypes.find((item) => item.value === runType)?.label],
                      ['Period', `${payPeriodStart} – ${payPeriodEnd}`],
                      ['Pay date', payDate],
                      ['Cashouts to attach', selected.length],
                    ]}
                  />
                  {selected.length > 0 && (
                    <ul className="space-y-1 text-sm">
                      {selected.map((quote) => (
                        <li key={quote.id}>
                          <EmployeeName id={quote.employeeId} /> · {enumLabel(quote.sourceRegime)} ·{' '}
                          {quote.days} days · {quote.payoutAmount}
                        </li>
                      ))}
                    </ul>
                  )}
                </section>
              )}
            </>
          )}
          <FormError error={mutation.error} />
          {quoteConflict && (
            <div className="flex items-center gap-3 text-sm">
              <Link
                to={`/payroll?tab=cashouts&cashout=${quoteConflict}`}
                target="_blank"
                rel="noreferrer"
                className="text-primary underline"
              >
                Open affected cashout
              </Link>
              <Button
                variant="outline"
                size="sm"
                onClick={() => {
                  setSelected((current) => current.filter((quote) => quote.id !== quoteConflict));
                  setQuoteConflict(undefined);
                  setReview(false);
                  mutation.reset();
                }}
              >
                Remove selection
              </Button>
            </div>
          )}
        </DialogBody>
        <DialogFooter>
          <Button variant="outline" disabled={mutation.isPending} onClick={requestClose}>
            Cancel
          </Button>
          <Button disabled={!ready || mutation.isPending || !!quoteConflict} onClick={submit}>
            {mutation.isPending ? 'Creating…' : review ? 'Create payroll run' : 'Review run'}
          </Button>
        </DialogFooter>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}

function ExitPicker({
  branchId,
  periodEnd,
  onSelect,
}: {
  branchId: string;
  periodEnd: string;
  onSelect: (exit: Exit) => void;
}) {
  const [found, setFound] = useState<Exit[]>([]);
  async function load(search: string, signal?: AbortSignal) {
    const query = new GridifyQueryBuilder()
      .setPageSize(10)
      .addCondition('branchId', Op.Equal, branchId)
      .and()
      .addCondition('lastWorkingDay', Op.LessThanOrEqual, periodEnd)
      .and()
      .addCondition('settlementDone', Op.Equal, false);
    if (search)
      query
        .and()
        .startGroup()
        .addCondition('employeeName', Op.Contains, search, false)
        .or()
        .addCondition('employeeCode', Op.Contains, search, false)
        .endGroup();
    const result = await listSeparations(
      { ...query.build(), includeDeleted: false },
      undefined,
      signal,
    );
    const entries = (result.data ?? []).flatMap((row) =>
      row.employeeId && row.lastWorkingDay
        ? [{ ...row, employeeId: row.employeeId, lastWorkingDay: row.lastWorkingDay }]
        : [],
    );
    setFound(entries);
    return entries.map((row) => ({
      value: row.employeeId,
      label: row.employeeName ?? 'Employee',
      subLabel: row.lastWorkingDay,
    }));
  }
  return (
    <SearchSelect
      aria-label="Add employee with a recorded separation"
      value={null}
      placeholder="Add employee with a recorded separation"
      loadOptions={load}
      onValueChange={(id) => {
        const row = found.find((item) => item.employeeId === id);
        if (row) onSelect(row);
      }}
    />
  );
}

export function useExitLeaveTerms(
  employeeId?: string | null,
  branchId?: string | null,
  date?: string | null,
) {
  const coverage = useCoverage<Coverage, unknown>(
    { employeeId: employeeId ?? undefined, branchId, asOf: date ?? undefined },
    { query: { ...readOptions.query, enabled: !!employeeId && !!branchId && !!date } },
  );
  const schedule = useSchedule<Schedule, unknown>(
    { branchId, asOf: date ?? undefined },
    {
      query: { ...readOptions.query, enabled: coverage.data?.regime === Regime.OrganizationOnly },
    },
  );
  const organizationOnly = coverage.data?.regime === Regime.OrganizationOnly;
  const profileUnavailable = coverage.error && getErrorStatus(coverage.error) !== 404;
  const legacy =
    !profileUnavailable &&
    (getErrorStatus(coverage.error) === 404 ||
      (organizationOnly && getErrorStatus(schedule.error) === 404));
  const statutory = !!coverage.data && !organizationOnly;
  return { coverage, schedule, organizationOnly, profileUnavailable, legacy, statutory };
}

function ExitTerms({
  exit,
  branchId,
  input,
  onChange,
}: {
  exit: Exit;
  branchId: string;
  input?: ExitInput;
  onChange: (value: ExitInput) => void;
}) {
  const { coverage, schedule, organizationOnly, profileUnavailable, legacy, statutory } =
    useExitLeaveTerms(exit.employeeId, branchId, exit.lastWorkingDay);
  const ready = Boolean(
    schedule.data ||
    statutory ||
    (legacy && input?.legacyDays !== undefined && input.legacyDays >= 0) ||
    profileUnavailable ||
    (organizationOnly && schedule.error && getErrorStatus(schedule.error) !== 404),
  );
  useEffect(() => {
    if (Boolean(input?.ready) !== ready) onChange({ ...input, ready });
  }, [input, onChange, ready]);
  return (
    <>
      {coverage.isPending || (organizationOnly && schedule.isPending) ? (
        <p className="text-sm text-muted-foreground">Checking exit coverage…</p>
      ) : null}
      {schedule.data && (
        <p className="text-sm text-muted-foreground">
          {schedule.data.terms?.allowOrganizationEncashment
            ? 'Payroll calculates and freezes organization encashment from the reconciled organization balance through exit.'
            : 'The effective organization schedule disables organization leave encashment.'}
        </p>
      )}
      {legacy && (
        <DaysField
          label="Legacy leave balance for encashment"
          value={input?.legacyDays}
          onChange={(legacyDays) =>
            onChange({ legacyDays, ready: legacyDays !== undefined && legacyDays >= 0 })
          }
        />
      )}
      {(profileUnavailable ||
        (organizationOnly && schedule.error && getErrorStatus(schedule.error) !== 404)) && (
        <p className="text-sm text-muted-foreground">
          The effective leave terms are unavailable with your current access. Payroll will validate
          the exit and apply the effective schedule.
        </p>
      )}
    </>
  );
}

function ExitQuotes({
  exit,
  branchId,
  selected,
  onToggle,
}: {
  exit: Exit;
  branchId: string;
  selected: Selection[];
  onToggle: (quote: Selection, checked: boolean) => void;
}) {
  const coverage = useCoverage<Coverage, unknown>(
    { employeeId: exit.employeeId, branchId, asOf: exit.lastWorkingDay },
    readOptions,
  );
  return (
    <section className="space-y-3">
      <h4 className="text-sm font-semibold">Separation cashouts by source</h4>
      {regimes.map((source) => (
        <ExitSource
          key={source}
          exit={exit}
          branchId={branchId}
          source={source}
          covered={coverage.data?.regime === source || coverage.data?.regime === Regime.Combined}
          selected={selected}
          onToggle={onToggle}
        />
      ))}
    </section>
  );
}

function ExitSource({
  exit,
  branchId,
  source,
  covered,
  selected,
  onToggle,
}: {
  exit: Exit;
  branchId: string;
  source: Source;
  covered: boolean;
  selected: Selection[];
  onToggle: (quote: Selection, checked: boolean) => void;
}) {
  const { scopeFor } = usePermissions();
  const global = !!scopeFor('leaves.manage')?.isGlobal;
  const prior = new GridifyQueryBuilder()
    .setPageSize(1)
    .addCondition('employeeId', Op.Equal, exit.employeeId)
    .and()
    .addCondition('sourceRegime', Op.Equal, source)
    .and()
    .addCondition('availableFrom', Op.LessThanOrEqual, exit.lastWorkingDay)
    .and()
    .startGroup()
    .addCondition('remainingDays', Op.GreaterThan, 0)
    .or()
    .addCondition('payableDays', Op.GreaterThan, 0)
    .endGroup()
    .build();
  const grants = useGrants(prior, { query: { ...readOptions.query, enabled: global && !covered } });
  const expected = covered || (grants.data?.count ?? 0) > 0;
  const linked = selected.some((item) => item.sourceRegime === source);
  const lookup = quoteParams({
    branchId,
    through: exit.lastWorkingDay,
    source,
    employeeId: exit.employeeId,
    page: 1,
    pageSize: 1,
  });
  const quotes = useQuotes(lookup, readOptions);
  if (!expected && !quotes.data?.count && !quotes.error) return null;
  return (
    <div className="space-y-2">
      {expected && !linked && !quotes.isPending && !quotes.data?.count && (
        <div className="flex flex-wrap items-center gap-2 text-sm text-destructive">
          Missing {enumLabel(source)} assessment.
          <Link
            className="underline"
            target="_blank"
            rel="noreferrer"
            to={`/payroll?tab=cashouts&employeeId=${exit.employeeId}&branchId=${branchId}&kind=Separation&asOf=${exit.lastWorkingDay}&approve=true`}
          >
            Review cashout
          </Link>
        </div>
      )}
      {expected && !linked && !!quotes.data?.count && (
        <p className="text-sm text-muted-foreground">
          Select the approved {enumLabel(source)} assessment.
        </p>
      )}
      {(!!quotes.data?.count || !!quotes.error) && (
        <QuotePicker
          title={enumLabel(source)}
          branchId={branchId}
          through={exit.lastWorkingDay}
          source={source}
          employeeId={exit.employeeId}
          selected={selected}
          onToggle={onToggle}
        />
      )}
    </div>
  );
}

function quoteParams({
  branchId,
  through,
  source,
  employeeId,
  page,
  pageSize,
}: {
  branchId: string;
  through: string;
  source?: Source;
  employeeId?: string;
  page: number;
  pageSize: number;
}) {
  const builder = new GridifyQueryBuilder()
    .setPage(page)
    .setPageSize(pageSize)
    .addCondition('branchId', Op.Equal, branchId)
    .and()
    .addCondition('state', Op.Equal, State.Approved)
    .and();
  if (employeeId && source) {
    builder
      .addCondition('asOf', Op.Equal, through)
      .and()
      .addCondition('employeeId', Op.Equal, employeeId)
      .and()
      .addCondition('kind', Op.Equal, Kind.Separation)
      .and()
      .addCondition('sourceRegime', Op.Equal, source);
  } else {
    builder
      .addCondition('asOf', Op.LessThanOrEqual, through)
      .and()
      .startGroup()
      .addCondition('kind', Op.Equal, Kind.YearEndOnDemand)
      .or()
      .addCondition('kind', Op.Equal, Kind.YearEndExcess)
      .endGroup();
  }
  return builder.addOrderBy('asOf', true).build();
}

function QuotePicker({
  title,
  branchId,
  through,
  source,
  employeeId,
  selected,
  onToggle,
}: {
  title: string;
  branchId: string;
  through: string;
  source?: Source;
  employeeId?: string;
  selected: Selection[];
  onToggle: (quote: Selection, checked: boolean) => void;
}) {
  const [page, setPage] = useState(1);
  const options = quoteParams({ branchId, through, source, employeeId, page, pageSize: 10 });
  const quotes = useQuotes<Quotes, unknown>(options, readOptions);
  return (
    <section className="space-y-2">
      <h4 className="text-sm font-semibold">{title}</h4>
      <EarnedTable
        query={quotes}
        empty="No approved cashouts are eligible for these dates."
        columns={[
          {
            label: 'Attach',
            render: (quote) => {
              const id = quote.id;
              return id ? (
                <CheckField
                  label="Attach"
                  checked={selected.some((item) => item.id === id)}
                  onChange={(checked) => onToggle({ ...quote, id }, checked)}
                />
              ) : (
                '-'
              );
            },
          },
          ...(!employeeId
            ? [
                {
                  label: 'Employee',
                  render: (quote: Quote) => <EmployeeName id={quote.employeeId} />,
                },
              ]
            : []),
          { label: 'Date', render: (quote) => quote.asOf },
          { label: 'Kind', render: (quote) => enumLabel(quote.kind) },
          { label: 'Days', render: (quote) => quote.days },
          { label: 'Payout', render: (quote) => quote.payoutAmount },
          { label: 'Taxable', render: (quote) => quote.taxableAmount },
        ]}
      />
      {(quotes.data?.count ?? 0) > 10 && (
        <GridifyPagination
          page={page}
          pageSize={10}
          totalCount={quotes.data?.count ?? 0}
          onPageChange={setPage}
        />
      )}
    </section>
  );
}
