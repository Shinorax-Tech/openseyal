import { refreshLeave } from '@/lib/leaveQueries';
import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  useSeyalFeaturesLeaveManagementLeavePoliciesGetEarnedLeaveCoverageEndpoint as useCoverage,
  useSeyalFeaturesLeaveManagementLeavePoliciesPreviewStatutoryEarnedLeaveEndpoint as usePreview,
  useSeyalFeaturesLeaveManagementLeavePoliciesGrantStatutoryEarnedLeaveEndpoint as useGrant,
  useSeyalFeaturesLeaveManagementLeavePoliciesListStatutoryLeaveGrantsEndpoint as useGrants,
} from '@/api/endpoints/leave-policies/leave-policies';
import {
  SeyalDomainEntitiesLeaveEarnedLeaveRegime as Regime,
  SeyalDomainEntitiesLeaveCombinedEarnedLeaveTreatment as Treatment,
  SeyalDomainEntitiesLeaveOshWorkerCategory as Worker,
  SeyalDomainEntitiesLeaveStatutoryEarnedLeaveRounding as Rounding,
  SeyalDomainServicesTamilNaduServiceInterruptionKind as InterruptionKind,
  type SeyalDomainServicesTamilNaduServiceInterruption as Interruption,
  type SeyalDomainServicesReviewedStatutoryShare as Share,
  type SeyalFeaturesLeaveManagementLeavePoliciesEarnedLeaveCoverageResponse as Coverage,
  type SeyalFeaturesLeaveManagementLeavePoliciesPreviewStatutoryEarnedLeaveRequest as Input,
  type SeyalFeaturesLeaveManagementLeavePoliciesPreviewStatutoryEarnedLeaveResponse as Preview,
  type SeyalFeaturesLeaveManagementLeavePoliciesStatutoryLeaveReviewIssueResponse as Issue,
} from '@/api/models';
import { LookupContext } from '@/api/contextLookups';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import {
  Dialog,
  DialogBody,
  DialogGrid,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { usePermissions } from '@/hooks/usePermissions';
import { ConditionalOperator, GridifyQueryBuilder } from '@/lib/gridify';
import { getErrorMessage, getErrorStatus } from '@/lib/errorUtils';
import {
  CheckField,
  Choice,
  DateField,
  DaysField,
  enumLabel,
  enumOptions,
  FormError,
  readOptions,
  ScopeField,
  TextField,
} from './EarnedFields';
import { BranchName, EmployeeName, useDatedAssignment, useEarnedEmployee } from './EarnedIdentity';
import { Facts, EarnedTable } from './EarnedTable';
import { ApprovedLeaveEvidence, DayFactReview } from './DayFactReview';

const modes = [
  { value: 'employee', label: 'Reviewed employee assessment' },
  { value: 'manual', label: 'Manual OSH scenario' },
] as const;

function isCoverageConflict(error: unknown) {
  if (getErrorStatus(error) !== 409) return false;
  const message = getErrorMessage(error);
  return (
    message === 'Coverage differs from the reviewed version. Run a new preview before posting.' ||
    message === 'Applicable statutory coverage is required.'
  );
}

export function AssessmentWorkspace({
  issue,
  defaults,
  close,
}: {
  issue?: Issue;
  defaults?: Issue & { separation?: boolean };
  close: () => void;
}) {
  const { check } = usePermissions();
  const [mode, setMode] = useState<'employee' | 'manual'>('employee');
  const [employeeId, setEmployee] = useState(issue?.employeeId ?? defaults?.employeeId ?? null);
  const [targetBranch, setBranch] = useState(issue?.branchId ?? defaults?.branchId ?? null);
  const [through, setThrough] = useState(issue?.through ?? defaults?.through ?? '');
  const [joinedAt, setJoinedAt] = useState('');
  const [workedDays, setWorked] = useState<number | undefined>(0);
  const [eligibilityOnlyDays, setEligibility] = useState<number | undefined>(0);
  const [worker, setWorker] = useState<Worker>();
  const [rounding, setRounding] = useState<Rounding>();
  const [tamilStart, setTamilStart] = useState<string>();
  const [interruptions, setInterruptions] = useState<(Partial<Interruption> & { key: string })[]>(
    [],
  );
  const [qualifyingSeparation, setSeparation] = useState(defaults?.separation ?? false);
  const [day, setDay] = useState('');
  const employee = useEarnedEmployee(employeeId);
  const manual = mode === 'manual';
  const assignment = useDatedAssignment(manual ? null : employeeId, through);
  const branchId = assignment?.branchId ?? targetBranch;
  const allowed = check('leaves.manage', {
    branchId,
    departmentId: assignment?.departmentId ?? issue?.departmentId,
    global: !branchId,
  }).allowed;
  const coverage = useCoverage<Coverage, unknown>(
    {
      branchId: branchId ?? undefined,
      employeeId: manual ? undefined : (employeeId ?? undefined),
      asOf: through,
    },
    {
      query: {
        ...readOptions.query,
        enabled: !!through && allowed && (manual || (!!employeeId && !!branchId)),
      },
    },
  );
  const selected = coverage.data;
  const osh = selected?.regime === Regime.OshCode || selected?.regime === Regime.Combined;
  const tamil = selected?.regime === Regime.TamilNaduShops || selected?.regime === Regime.Combined;
  const category = selected?.oshWorkerCategory ?? worker;
  const approvedRounding = selected?.approvedOshRounding ?? rounding;
  const continuousStart = tamilStart ?? selected?.reviewedTamilNaduServiceStart ?? '';
  const reviewedInterruptions = interruptions.flatMap(({ date, kind }) =>
    date && kind ? [{ date, kind }] : [],
  );
  const input: Input = {
    branchId,
    employeeId: manual ? undefined : (employeeId ?? undefined),
    through,
    osh: osh
      ? manual
        ? {
            joinedAt,
            workedDays,
            eligibilityOnlyDays,
            workerCategory: category,
            qualifyingSeparation,
          }
        : { workerCategory: category, qualifyingSeparation }
      : null,
    tamilNaduContinuousServiceStart: tamil ? continuousStart : null,
    tamilNaduInterruptions: tamil ? reviewedInterruptions : [],
  };
  const preview = usePreview();
  const [submitted, setSubmitted] = useState('');
  const [coverageConflict, setCoverageConflict] = useState<{ target: string; error: unknown }>();
  const target = JSON.stringify([employeeId, through]);
  const conflict = coverageConflict?.target === target ? coverageConflict.error : undefined;
  const identity = JSON.stringify([mode, selected?.id, input]);
  const response = submitted === identity ? preview.data : undefined;
  const sameCoverage = !!selected?.id && selected.id === response?.coverage.id;
  const reviewedPreview =
    sameCoverage &&
    coverage.isSuccess &&
    !response?.missingOshFactDates.length &&
    !coverage.isFetching
      ? response
      : undefined;
  const valid =
    !!through &&
    allowed &&
    (osh || tamil) &&
    (!manual || osh) &&
    (manual || (!!employeeId && !!branchId)) &&
    (!osh || !!category) &&
    (!manual || (!!joinedAt && workedDays !== undefined && eligibilityOnlyDays !== undefined)) &&
    (!tamil || (!!continuousStart && reviewedInterruptions.length === interruptions.length));
  function calculate() {
    setSubmitted(identity);
    preview.mutate(
      { data: input },
      {
        onSuccess: (result) => {
          if (result.coverage.id === selected?.id) setCoverageConflict(undefined);
        },
      },
    );
  }

  function refreshAfterConflict(error: unknown) {
    setCoverageConflict({ target, error });
    setSubmitted('');
    void coverage.refetch();
  }

  return (
    <Dialog
      open
      onOpenChange={(open) => {
        if (!open) close();
      }}
    >
      <DialogContent layout="wide">
        <DialogHeader>
          <DialogTitle>Statutory leave assessment</DialogTitle>
        </DialogHeader>
        <DialogBody className="space-y-5">
          {issue && (
            <Card className="gap-3 p-4">
              <h3 className="font-semibold">Review issue</h3>
              <Facts
                items={[
                  ['Employee', <EmployeeName id={issue.employeeId} />],
                  ['Branch', <BranchName id={issue.branchId} />],
                  ['Assessment period', issue.assessmentYear],
                  ['Reviewed through', issue.through],
                  ['Regime', enumLabel(issue.regime)],
                  ['Reason', issue.reason],
                ]}
              />
            </Card>
          )}
          <DialogGrid columns={3} className="gap-3">
            {!issue && (
              <Choice label="Assessment mode" value={mode} options={modes} onChange={setMode} />
            )}
            {!manual && (
              <ScopeField
                kind="employee"
                label="Employee"
                value={employeeId}
                name={employee.name}
                onChange={(value) => {
                  setEmployee(value);
                  setBranch(null);
                }}
              />
            )}
            {assignment?.branchId ? (
              <Facts items={[['Dated branch', assignment.branchName]]} />
            ) : (
              <ScopeField
                kind="branch"
                label="Dated branch"
                value={branchId}
                context={LookupContext.LeavePolicyTarget}
                onChange={setBranch}
                empty={manual ? 'Organization' : undefined}
              />
            )}
            <DateField label="Assessment date" value={through} onChange={setThrough} />
          </DialogGrid>
          {getErrorStatus(coverage.error) === 404 ? (
            <p className="text-sm text-muted-foreground">
              No coverage was found for the selected assignment and date.
            </p>
          ) : (
            <FormError error={coverage.error} />
          )}
          {selected && (
            <p className="text-sm text-muted-foreground">
              Effective coverage: {enumLabel(selected.regime)} · {selected.effectiveFrom}
            </p>
          )}
          {manual && selected && !osh && (
            <p className="text-sm text-muted-foreground">
              Choose an establishment with OSH coverage for a manual scenario.
            </p>
          )}
          <DialogGrid columns={2} className="items-start gap-5">
            <section className="space-y-4">
              <h3 className="font-semibold">Reviewed inputs</h3>
              {osh && (
                <>
                  {!selected?.oshWorkerCategory && (
                    <Choice
                      label="OSH worker category"
                      options={enumOptions(Worker)}
                      value={worker}
                      onChange={setWorker}
                    />
                  )}
                  {!manual && !selected?.approvedOshRounding && (
                    <Choice
                      label="Approved OSH rounding for posting"
                      options={enumOptions(Rounding)}
                      value={rounding}
                      onChange={setRounding}
                    />
                  )}
                  {manual && (
                    <DialogGrid columns={2} className="gap-3">
                      <DateField label="Joining date" value={joinedAt} onChange={setJoinedAt} />
                      <DaysField
                        label="Worked days"
                        value={workedDays}
                        onChange={setWorked}
                        max={366}
                        step={1}
                      />
                      <DaysField
                        label="Eligibility-only days"
                        value={eligibilityOnlyDays}
                        onChange={setEligibility}
                        max={366}
                        step={1}
                      />
                    </DialogGrid>
                  )}
                  <CheckField
                    label="Review qualifying separation"
                    checked={qualifyingSeparation}
                    onChange={setSeparation}
                  />
                </>
              )}
              {tamil && (
                <fieldset className="space-y-3">
                  <legend className="font-medium">Tamil Nadu continuous service</legend>
                  <DateField
                    label="Reviewed service start"
                    value={continuousStart}
                    onChange={setTamilStart}
                  />
                  {interruptions.map((item) => (
                    <div
                      key={item.key}
                      className="grid items-end gap-2 sm:grid-cols-[1fr_1fr_auto]"
                    >
                      <DateField
                        label="Interruption date"
                        value={item.date}
                        onChange={(date) =>
                          setInterruptions((rows) =>
                            rows.map((row) => (row.key === item.key ? { ...row, date } : row)),
                          )
                        }
                      />
                      <Choice
                        label="Interruption type"
                        value={item.kind}
                        options={enumOptions(InterruptionKind)}
                        onChange={(kind) =>
                          setInterruptions((rows) =>
                            rows.map((row) => (row.key === item.key ? { ...row, kind } : row)),
                          )
                        }
                      />
                      <Button
                        variant="outline"
                        onClick={() =>
                          setInterruptions((rows) => rows.filter((row) => row.key !== item.key))
                        }
                      >
                        Remove
                      </Button>
                    </div>
                  ))}
                  <Button
                    variant="outline"
                    onClick={() =>
                      setInterruptions((rows) => [...rows, { key: crypto.randomUUID() }])
                    }
                  >
                    Add interruption
                  </Button>
                </fieldset>
              )}
              <Button
                disabled={!valid || coverage.isFetching || preview.isPending}
                onClick={calculate}
              >
                {preview.isPending ? 'Calculating…' : 'Preview entitlement'}
              </Button>
              {submitted === identity && <FormError error={preview.error} />}
            </section>
            <section className="space-y-3">
              <h3 className="font-semibold">Assessment results</h3>
              {!response ? (
                <p className="text-sm text-muted-foreground">
                  Run a preview to see the calculated entitlement.
                </p>
              ) : (
                <AssessmentResults preview={response} continuousStart={continuousStart} />
              )}
            </section>
          </DialogGrid>
          {response && response.missingOshFactDates.length > 0 && (
            <section className="space-y-3">
              <h3 className="font-semibold">
                {response.missingOshFactDates.length} dates to classify
              </h3>
              <div className="max-h-80 overflow-auto">
                <EarnedTable
                  query={{
                    isPending: false,
                    error: null,
                    data: {
                      data: response.missingOshFactDates.map((date) => ({
                        id: date,
                        evidence: response.oshReviewEvidence.find((item) => item.date === date),
                      })),
                    },
                  }}
                  empty="All dates reviewed."
                  onOpen={(row) => setDay(row.id)}
                  columns={[
                    { label: 'Date', render: (row) => row.id },
                    {
                      label: 'Timesheet status',
                      render: (row) => enumLabel(row.evidence?.attendanceStatus),
                    },
                    { label: 'Hours worked', render: (row) => row.evidence?.hoursWorked ?? '-' },
                    {
                      label: 'Approved Earned Leave',
                      render: (row) => <ApprovedLeaveEvidence evidence={row.evidence} />,
                    },
                  ]}
                />
              </div>
            </section>
          )}
          {!manual && employeeId && osh && (
            <div className="flex flex-wrap items-end gap-2">
              <DateField label="Open a classification by date" value={day} onChange={setDay} />
            </div>
          )}
          {response && !sameCoverage && (
            <p role="alert" className="text-sm text-destructive">
              The preview resolved a different coverage version from the employee’s dated
              assignment. Verify the coverage before posting.
            </p>
          )}
          {!manual &&
            employeeId &&
            through &&
            !qualifyingSeparation &&
            check('leaves.manage', { global: true }).allowed && (
              <PostingReview
                key={target}
                preview={conflict ? undefined : reviewedPreview}
                coverageConflict={conflict}
                onCoverageConflict={refreshAfterConflict}
                employeeId={employeeId}
                through={through}
                category={category}
                rounding={approvedRounding}
                continuousStart={continuousStart}
              />
            )}
        </DialogBody>
        <DialogFooter>
          <Button variant="outline" onClick={close}>
            Close
          </Button>
        </DialogFooter>
      </DialogContent>
      {day && employeeId && (
        <DayFactReview
          key={`${employeeId}-${day}`}
          employeeId={employeeId}
          date={day}
          evidence={response?.oshReviewEvidence.find((item) => item.date === day)}
          onClose={() => setDay('')}
          onSaved={() => {
            setDay('');
            if (valid) calculate();
          }}
        />
      )}
    </Dialog>
  );
}

function AssessmentResults({
  preview,
  continuousStart,
}: {
  preview: Preview;
  continuousStart: string;
}) {
  const { osh, tamilNadu: tamil } = preview;
  return (
    <div className={osh && tamil ? 'grid gap-3 sm:grid-cols-2' : 'grid gap-3'}>
      {osh && (
        <Card className="gap-3 p-4">
          <h4 className="font-medium">OSH Code</h4>
          <Facts
            items={[
              ['Worked days', osh.workedDays],
              ['Eligibility-only days', osh.eligibilityDays - osh.workedDays],
              ['Threshold', osh.thresholdDays],
              ['Days counted toward threshold', osh.daysCountedTowardThreshold],
              ['Eligible', osh.eligible ? 'Yes' : 'No'],
              ['Unrounded earned days', osh.unroundedEarnedDays],
              ['Unrounded usable days', osh.unroundedUsableDays],
              ['Unrounded separation days', osh.unroundedSeparationDays],
            ]}
          />
        </Card>
      )}
      {tamil && (
        <Card className="gap-3 p-4">
          <h4 className="font-medium">Tamil Nadu Shops and Establishments</h4>
          <Facts
            items={[
              ['Reviewed service start', continuousStart],
              ['First anniversary', tamil.firstAnniversary],
              [
                'Anniversary period',
                tamil.currentServicePeriodStart
                  ? `${tamil.currentServicePeriodStart} – ${tamil.currentServicePeriodEndExclusive} (exclusive)`
                  : '-',
              ],
              ['Grant days', tamil.periodGrantDays],
            ]}
          />
          {tamil.periodsRequiringReview.map((period) => (
            <p key={period.servicePeriodStart} className="text-sm text-muted-foreground">
              {period.servicePeriodStart}: {period.authorisedAbsenceDays} authorised absence,{' '}
              {period.involuntaryUnemploymentDays} involuntary unemployment,{' '}
              {period.otherInterruptionDays} other interruption days.
            </p>
          ))}
        </Card>
      )}
      {!osh && preview.missingOshFactDates.length > 0 && (
        <p className="text-sm text-muted-foreground">
          Classify the remaining dates to complete the OSH preview.
        </p>
      )}
    </div>
  );
}

function PostingReview({
  preview,
  coverageConflict,
  onCoverageConflict,
  employeeId,
  through,
  category,
  rounding,
  continuousStart,
}: {
  preview?: Preview;
  coverageConflict: unknown;
  onCoverageConflict: (error: unknown) => void;
  employeeId: string;
  through: string;
  category?: Worker;
  rounding?: Rounding;
  continuousStart: string;
}) {
  const client = useQueryClient();
  const [reference, setReference] = useState('');
  const [sharedDays, setSharedDays] = useState<number>();
  const [matches, setMatches] = useState<Share[]>([]);
  const shared = preview?.coverage.combinedTreatment === Treatment.ReviewedSharedCredits;
  const grant = useGrant({
    mutation: {
      onSuccess: () => {
        void refreshLeave(client);
      },
    },
  });
  const expectedCoverageId = preview?.coverage.id;
  const interruptionsRequireReview = !!preview?.tamilNadu?.periodsRequiringReview.length;
  const valid =
    !!reference.trim() &&
    (!preview?.osh || (!!category && !!rounding)) &&
    (!shared || sharedDays !== undefined) &&
    !interruptionsRequireReview;
  if (!preview && !coverageConflict) return null;
  return (
    <section className="space-y-4 border-t pt-5">
      <h3 className="font-semibold">Post reviewed assessment</h3>
      {preview?.coverage.combinedTreatment && (
        <p className="text-sm text-muted-foreground">
          {enumLabel(preview.coverage.combinedTreatment)}
          {shared ? ' · Shared days are credited, used and paid once.' : ''}
        </p>
      )}
      {preview?.osh && (
        <Facts
          items={[
            ['Worker category', enumLabel(category)],
            ['Approved rounding', enumLabel(rounding)],
          ]}
        />
      )}
      {interruptionsRequireReview && (
        <p className="text-sm text-muted-foreground">
          Resolve the service interruptions before posting this assessment.
        </p>
      )}
      {shared && (
        <>
          <DaysField
            label="Reviewed overlapping new days"
            value={sharedDays}
            onChange={setSharedDays}
          />
          <SharedLots
            employeeId={employeeId}
            through={through}
            tamilPeriod={preview?.tamilNadu?.currentServicePeriodStart}
            matches={matches}
            onChange={setMatches}
          />
        </>
      )}
      <TextField
        label="Review reference"
        value={reference}
        onChange={setReference}
        maxLength={200}
      />
      <FormError
        error={coverageConflict || (isCoverageConflict(grant.error) ? null : grant.error)}
      />
      {preview && grant.data && grant.data.coverageId === expectedCoverageId && (
        <Facts
          items={[
            ['Previously granted', grant.data.previouslyGrantedDays],
            ['Newly credited', grant.data.grantedDays],
            ['Withheld', grant.data.withheldAtAccumulationLimit ?? 0],
          ]}
        />
      )}
      <Button
        disabled={!expectedCoverageId || !valid || grant.isPending}
        onClick={() => {
          if (!expectedCoverageId || !preview) return;
          grant.mutate(
            {
              data: {
                employeeId,
                expectedCoverageId,
                through,
                reviewReference: reference.trim(),
                oshWorkerCategory: preview.osh ? category : undefined,
                approvedOshRounding: preview.osh ? rounding : undefined,
                reviewedTamilNaduServiceStart: continuousStart || undefined,
                reviewedNewSharedDays: shared ? sharedDays : undefined,
                reviewedExistingShares: shared ? matches : [],
              },
            },
            {
              onError: (error) => {
                if (isCoverageConflict(error)) onCoverageConflict(error);
              },
            },
          );
        }}
      >
        {grant.isPending ? 'Posting…' : 'Post assessment'}
      </Button>
    </section>
  );
}

function SharedLots({
  employeeId,
  through,
  tamilPeriod,
  matches,
  onChange,
}: {
  employeeId: string;
  through: string;
  tamilPeriod?: string | null;
  matches: Share[];
  onChange: (shares: Share[]) => void;
}) {
  const [page, setPage] = useState(1);
  const filter = new GridifyQueryBuilder()
    .setPage(page)
    .setPageSize(20)
    .addCondition('employeeId', ConditionalOperator.Equal, employeeId)
    .and()
    .addCondition('protectedRefusal', ConditionalOperator.Equal, false)
    .and()
    .addCondition('sharedTamilNaduPeriodStart', ConditionalOperator.Equal, 'null')
    .and()
    .addCondition('availableFrom', ConditionalOperator.LessThanOrEqual, through)
    .and()
    .startGroup()
    .startGroup()
    .addCondition('sourceRegime', ConditionalOperator.Equal, Regime.OshCode)
    .and()
    .addCondition('periodStart', ConditionalOperator.Equal, `${through.slice(0, 4)}-01-01`)
    .endGroup();
  if (tamilPeriod)
    filter
      .or()
      .startGroup()
      .addCondition('sourceRegime', ConditionalOperator.Equal, Regime.TamilNaduShops)
      .and()
      .addCondition('periodStart', ConditionalOperator.Equal, tamilPeriod)
      .endGroup();
  const lots = useGrants(filter.endGroup().build(), readOptions);
  const count = lots.data?.count ?? 0;
  return (
    <section className="space-y-2">
      <h4 className="text-sm font-medium">Match existing ordinary entitlement</h4>
      <EarnedTable
        query={lots}
        empty="No existing source lots match these periods."
        columns={[
          { label: 'Source', render: (lot) => enumLabel(lot.sourceRegime) },
          { label: 'Assessment date', render: (lot) => lot.assessmentThrough },
          {
            label: 'Unused and unreserved',
            render: (lot) => Math.max(0, (lot.remainingDays ?? 0) - (lot.reservedDays ?? 0)),
          },
          {
            label: 'Days to match',
            render: (lot) => {
              const unused = (lot.remainingDays ?? 0) - (lot.reservedDays ?? 0);
              const id = lot.id;
              return id && unused > 0 ? (
                <DaysField
                  label="Match days"
                  value={matches.find((match) => match.lotId === id)?.days}
                  max={unused}
                  onChange={(days) => {
                    const others = matches.filter((match) => match.lotId !== id);
                    onChange(
                      days && days > 0 && days <= unused
                        ? [...others, { lotId: id, days }]
                        : others,
                    );
                  }}
                />
              ) : (
                '-'
              );
            },
          },
        ]}
      />
      {count > 20 && (
        <div className="flex gap-2">
          <Button variant="outline" disabled={page === 1} onClick={() => setPage(page - 1)}>
            Previous lots
          </Button>
          <Button variant="outline" disabled={page * 20 >= count} onClick={() => setPage(page + 1)}>
            More lots
          </Button>
        </div>
      )}
      {matches.length > 0 && (
        <p className="text-sm text-muted-foreground">
          {matches.length} selected lots · {matches.reduce((total, match) => total + match.days, 0)}{' '}
          days matched
        </p>
      )}
    </section>
  );
}
