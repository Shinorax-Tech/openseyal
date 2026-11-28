import { refreshLeave } from '@/lib/leaveQueries';
import { useState, type ReactNode } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  useSeyalFeaturesLeaveManagementLeavePoliciesGetEarnedLeaveCoverageEndpoint as useCoverage,
  useSeyalFeaturesLeaveManagementLeavePoliciesGetEarnedLeaveCoverageVersionEndpoint as useCoverageVersion,
  useSeyalFeaturesLeaveManagementLeavePoliciesListEarnedLeaveCoverageVersionsEndpoint as useCoverageVersions,
  useSeyalFeaturesLeaveManagementLeavePoliciesGetEarnedLeaveBenefitScheduleEndpoint as useSchedule,
  useSeyalFeaturesLeaveManagementLeavePoliciesGetEarnedLeaveBenefitScheduleVersionEndpoint as useScheduleVersion,
  useSeyalFeaturesLeaveManagementLeavePoliciesListEarnedLeaveBenefitScheduleVersionsEndpoint as useScheduleVersions,
} from '@/api/endpoints/leave-policies/leave-policies';
import type {
  GridifyPagingOfSeyalFeaturesLeaveManagementLeavePoliciesEarnedLeaveCoverageResponse as CoveragePage,
  GridifyPagingOfSeyalFeaturesLeaveManagementLeavePoliciesEarnedLeaveBenefitScheduleResponse as SchedulePage,
  SeyalFeaturesLeaveManagementLeavePoliciesEarnedLeaveCoverageResponse as Coverage,
  SeyalFeaturesLeaveManagementLeavePoliciesEarnedLeaveBenefitScheduleResponse as Schedule,
} from '@/api/models';
import { LookupContext } from '@/api/contextLookups';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { FilterBar } from '@/components/common/filters/FilterBar';
import { Card } from '@/components/ui/card';
import { Sheet, SheetBody, SheetContent, SheetHeader, SheetTitle } from '@/components/ui/sheet';
import { Plus } from '@/components/ui/icons';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { usePermissions } from '@/hooks/usePermissions';
import { getErrorStatus } from '@/lib/errorUtils';
import { getEnumLabel } from '@/schema';
import { DateField, enumLabel, FormError, readOptions, ScopeField } from './EarnedFields';
import {
  BranchName,
  DesignationName,
  EmployeeName,
  useDatedAssignment,
  useEarnedEmployee,
} from './EarnedIdentity';
import { EarnedTable, Facts, listParams } from './EarnedTable';
import { CoveragePublication, BenefitPublication } from './EarnedPublication';

function CoverageSelector({ row }: { row: Coverage }) {
  if (row.employeeId)
    return (
      <>
        Employee · <EmployeeName id={row.employeeId} />
      </>
    );
  if (row.designationId)
    return (
      <>
        Designation · <DesignationName id={row.designationId} />
      </>
    );
  return 'Establishment default';
}

function CoverageFacts({ row }: { row: Coverage }) {
  return (
    <Facts
      items={[
        ['Regime', enumLabel(row.regime)],
        ['Effective from', row.effectiveFrom],
        ['Source scope', <BranchName id={row.branchId} />],
        ['Selector', <CoverageSelector row={row} />],
        ['Approval reference', row.approvalReference],
        ...(row.appropriateGovernment
          ? [['Appropriate government', enumLabel(row.appropriateGovernment)] as [string, string]]
          : []),
        ...(row.combinedTreatment
          ? [['Combined treatment', enumLabel(row.combinedTreatment)] as [string, string]]
          : []),
        ...(row.oshWorkerCategory
          ? ([
              ['Worker category', enumLabel(row.oshWorkerCategory)],
              ['Approved rounding', enumLabel(row.approvedOshRounding)],
            ] as [string, string][])
          : []),
        ...(row.reviewedTamilNaduServiceStart
          ? [['Reviewed service start', row.reviewedTamilNaduServiceStart] as [string, string]]
          : []),
        ['Posting', row.autoPost ? 'Automatic' : 'Reviewed'],
      ]}
    />
  );
}

function ScheduleFacts({ row }: { row: Schedule }) {
  const terms = row.terms;
  return (
    <Facts
      items={[
        ['Effective from', row.effectiveFrom],
        ['Source scope', <BranchName id={row.branchId} />],
        ['Publication', terms ? 'Organization benefit terms' : 'Resume organization inheritance'],
        ...(terms
          ? ([
              ['Joining grant (days)', terms.joiningGrantDays],
              ['Eligibility delay (days)', terms.eligibilityAfterDays],
              ['Recurring credit (days)', terms.creditDays],
              [
                'Credit frequency',
                getEnumLabel('LeavePolicies', 'frequency', terms.creditFrequency ?? ''),
              ],
              ['First credit', enumLabel(terms.firstCredit)],
              [
                'Leave-year start',
                terms.leaveYearStartMonth
                  ? new Intl.DateTimeFormat('en', { month: 'long' }).format(
                      new Date(2020, terms.leaveYearStartMonth - 1),
                    )
                  : null,
              ],
              ['Balance cap (days)', terms.maxBalanceDays],
              ['Carry-forward cap (days)', terms.carryForwardDays],
              [
                'Organization encashment',
                terms.allowOrganizationEncashment ? 'Enabled' : 'Disabled',
              ],
            ] as [string, string | number | undefined | null][])
          : []),
      ]}
    />
  );
}

export function EarnedPolicyView({ benefits, tabs }: { benefits: boolean; tabs: ReactNode }) {
  const url = useGridifyUrlParams({ defaultOrderBy: 'effectiveFrom desc' });
  const branchId = url.getParam('branchId');
  const employeeId = url.getParam('employeeId');
  const asOf = url.getParam('asOf');
  const employee = useEarnedEmployee(employeeId);
  const assignment = useDatedAssignment(benefits ? null : employeeId, asOf);
  const wrongBranch = !!branchId && !!assignment?.branchId && branchId !== assignment.branchId;
  const id = url.getParam('version') ?? '';
  const { check, can } = usePermissions();
  const canResolve =
    Boolean(employeeId && !benefits) ||
    check('leaves.read', { branchId, global: !branchId }).allowed;
  const queryClient = useQueryClient();
  const [publish, setPublish] = useState(false);
  const coverage = useCoverage<Coverage, unknown>(
    {
      branchId: branchId ?? undefined,
      employeeId: employeeId ?? undefined,
      asOf: asOf ?? undefined,
    },
    { query: { ...readOptions.query, enabled: !benefits && canResolve && !wrongBranch } },
  );
  const schedule = useSchedule<Schedule, unknown>(
    { branchId: branchId ?? undefined, asOf: asOf ?? undefined },
    { query: { ...readOptions.query, enabled: benefits && canResolve } },
  );
  const coverageVersions = useCoverageVersions<CoveragePage, unknown>(listParams(url), {
    query: { ...readOptions.query, enabled: !benefits },
  });
  const scheduleVersions = useScheduleVersions<SchedulePage, unknown>(listParams(url), {
    query: { ...readOptions.query, enabled: benefits },
  });
  const coverageVersion = useCoverageVersion<Coverage, unknown>(id, {
    query: { ...readOptions.query, enabled: !!id && !benefits },
  });
  const scheduleVersion = useScheduleVersion<Schedule, unknown>(id, {
    query: { ...readOptions.query, enabled: !!id && benefits },
  });
  const effective = benefits ? schedule : coverage;
  const version = benefits ? scheduleVersion : coverageVersion;
  const onPublished = () => {
    setPublish(false);
    void refreshLeave(queryClient);
  };
  const openVersion = (row: { id?: string }) => url.setParam('version', row.id, false);

  return (
    <>
      <PageHeader
        title={benefits ? 'Organization Benefits' : 'Earned Leave Coverage'}
        actions={
          can('leaves.manage') && (
            <PageHeaderButton permission="leaves.manage" onClick={() => setPublish(true)}>
              <Plus />
              {benefits ? 'Publish benefits' : 'Publish coverage'}
            </PageHeaderButton>
          )
        }
      />
      {tabs}
      <FilterBar>
        <ScopeField
          kind="branch"
          label="Branch"
          value={branchId}
          empty="Organization"
          onChange={(value) => url.setParam('branchId', value)}
        />
        <DateField
          label="As of"
          value={asOf}
          onChange={(value) => url.setParam('asOf', value)}
          placeholder="Today"
        />
        {!benefits && (
          <ScopeField
            kind="employee"
            context={LookupContext.LeaveBalanceFilter}
            label="Employee"
            value={employeeId}
            name={employee.name}
            empty="Establishment default"
            onChange={(value) => url.setParam('employeeId', value)}
          />
        )}
      </FilterBar>
      <Card className="gap-4 p-5">
        <h2 className="font-semibold">{benefits ? 'Effective schedule' : 'Effective coverage'}</h2>
        {wrongBranch ? (
          <p className="text-sm text-muted-foreground">
            The employee is assigned to {assignment?.branchName ?? 'another branch'} on this date.
          </p>
        ) : !canResolve ? (
          <p className="text-sm text-muted-foreground">Select a branch in your access scope.</p>
        ) : effective.isPending ? (
          <p className="text-sm text-muted-foreground">Loading…</p>
        ) : getErrorStatus(effective.error) === 404 ? (
          <p className="text-sm text-muted-foreground">
            {benefits
              ? 'No benefit schedule is effective for this date.'
              : 'Coverage hasn’t been configured'}
          </p>
        ) : effective.error ? (
          <FormError error={effective.error} />
        ) : benefits ? (
          schedule.data && <ScheduleFacts row={schedule.data} />
        ) : (
          coverage.data && <CoverageFacts row={coverage.data} />
        )}
      </Card>
      {benefits && (
        <p className="text-sm text-muted-foreground">
          Branch publications replace the complete organization terms.
        </p>
      )}
      <section className="space-y-3">
        <h2 className="font-semibold">Publication history</h2>
        {benefits ? (
          <EarnedTable
            query={scheduleVersions}
            url={url}
            empty="No benefit schedules published."
            onOpen={openVersion}
            columns={[
              {
                label: 'Effective date',
                field: 'effectiveFrom',
                render: (row: Schedule) => row.effectiveFrom,
              },
              { label: 'Source scope', render: (row) => <BranchName id={row.branchId} /> },
              {
                label: 'Publication',
                render: (row) =>
                  row.terms ? 'Organization benefit terms' : 'Resume organization inheritance',
              },
            ]}
          />
        ) : (
          <EarnedTable
            query={coverageVersions}
            url={url}
            empty="No coverage versions published."
            onOpen={openVersion}
            columns={[
              {
                label: 'Effective date',
                field: 'effectiveFrom',
                render: (row: Coverage) => row.effectiveFrom,
              },
              { label: 'Source scope', render: (row) => <BranchName id={row.branchId} /> },
              { label: 'Selector', render: (row) => <CoverageSelector row={row} /> },
              { label: 'Regime', field: 'regime', render: (row) => enumLabel(row.regime) },
              { label: 'Approval reference', render: (row) => row.approvalReference ?? '-' },
            ]}
          />
        )}
      </section>
      <Sheet
        open={!!id}
        onOpenChange={(open) => {
          if (!open) url.setParam('version', null, false);
        }}
      >
        <SheetContent>
          <SheetHeader>
            <SheetTitle>
              {benefits ? 'Published benefit schedule' : 'Published coverage'}
            </SheetTitle>
          </SheetHeader>
          <SheetBody>
            {version.isPending ? (
              'Loading…'
            ) : version.error ? (
              <FormError error={version.error} />
            ) : benefits ? (
              scheduleVersion.data && <ScheduleFacts row={scheduleVersion.data} />
            ) : (
              coverageVersion.data && <CoverageFacts row={coverageVersion.data} />
            )}
          </SheetBody>
        </SheetContent>
      </Sheet>
      {publish &&
        (benefits ? (
          <BenefitPublication
            initialBranch={branchId}
            onClose={() => setPublish(false)}
            onPublished={onPublished}
          />
        ) : (
          <CoveragePublication
            initialBranch={branchId}
            onClose={() => setPublish(false)}
            onPublished={onPublished}
          />
        ))}
    </>
  );
}
