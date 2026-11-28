import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState, type ReactNode } from 'react';
import { LookupContext } from '@/api/contextLookups';
import {
  useSeyalFeaturesLeaveManagementLeavePoliciesPublishEarnedLeaveCoverageEndpoint as usePublishCoverage,
  useSeyalFeaturesLeaveManagementLeavePoliciesPublishEarnedLeaveBenefitScheduleEndpoint as usePublishBenefit,
  useSeyalFeaturesLeaveManagementLeavePoliciesPreviewEarnedLeaveBenefitScheduleEndpoint as usePreviewBenefit,
} from '@/api/endpoints/leave-policies/leave-policies';
import {
  SeyalDomainEntitiesLeaveEarnedLeaveRegime as Regime,
  SeyalDomainEntitiesLeaveCombinedEarnedLeaveTreatment as Treatment,
  SeyalDomainEntitiesLeaveOshAppropriateGovernment as Government,
  SeyalDomainEntitiesLeaveOshWorkerCategory as Worker,
  SeyalDomainEntitiesLeaveStatutoryEarnedLeaveRounding as Rounding,
  SeyalDomainEntitiesLeaveEarnedLeaveFirstCredit as FirstCredit,
  type SeyalFeaturesLeaveManagementLeavePoliciesPublishEarnedLeaveCoverageRequest as Coverage,
  type SeyalFeaturesLeaveManagementLeavePoliciesEarnedLeaveBenefitTerms as Terms,
  type SeyalFeaturesLeaveManagementLeavePoliciesPublishEarnedLeaveBenefitScheduleRequest as Schedule,
  type SeyalFeaturesLeaveManagementLeavePoliciesPreviewEarnedLeaveBenefitScheduleResponse as BenefitPreview,
} from '@/api/models';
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
import { usePermissions } from '@/hooks/usePermissions';
import { getErrorStatus } from '@/lib/errorUtils';
import { MONTH_OPTIONS } from '@/lib/dateOptions';
import { getFieldOptions } from '@/schema';
import {
  CheckField,
  Choice,
  DateField,
  DaysField,
  enumOptions,
  FormError,
  ScopeField,
  TextField,
} from './EarnedFields';
import { EarnedTable } from './EarnedTable';

type Props = { initialBranch: string | null; onClose: () => void; onPublished: () => void };
const scopes = [
  { value: 'organization', label: 'Organization' },
  { value: 'branch', label: 'Branch' },
] as const;
const selectors = [
  { value: 'default', label: 'Establishment default' },
  { value: 'employee', label: 'Employee' },
  { value: 'designation', label: 'Designation' },
] as const;
const regimes = [
  { value: Regime.OrganizationOnly, label: 'Organization only' },
  { value: Regime.OshCode, label: 'OSH Code' },
  { value: Regime.TamilNaduShops, label: 'Tamil Nadu Shops and Establishments' },
  { value: Regime.Combined, label: 'Combined coverage' },
];
const frequencies = getFieldOptions('LeavePolicies', 'frequency');

function PublicationDialog({
  title,
  onClose,
  onSubmit,
  children,
  actions,
  disabled,
  busy,
  isDirty,
}: {
  title: string;
  onClose: () => void;
  onSubmit: () => void;
  children: ReactNode;
  actions?: ReactNode;
  disabled: boolean;
  busy: boolean;
  isDirty: boolean;
}) {
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty,
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
        </DialogHeader>
        <form
          className="dialog-form"
          onSubmit={(event) => {
            event.preventDefault();
            if (!disabled) onSubmit();
          }}
        >
          <DialogBody className="space-y-5">{children}</DialogBody>
          <DialogFooter>
            <Button variant="outline" type="button" disabled={busy} onClick={requestClose}>
              Cancel
            </Button>
            {actions}
            <Button type="submit" disabled={disabled}>
              {busy ? 'Working…' : 'Publish'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}

export function CoveragePublication({ initialBranch, onClose, onPublished }: Props) {
  const { check } = usePermissions();
  const [initialScope] = useState<'organization' | 'branch'>(
    initialBranch || !check('leaves.manage', { global: true }).allowed ? 'branch' : 'organization',
  );
  const [scope, setScope] = useState(initialScope);
  const [selector, setSelector] = useState<'default' | 'employee' | 'designation'>('default');
  const [initialDraft] = useState<Coverage>({
    branchId: initialBranch,
    regime: Regime.OrganizationOnly,
  });
  const [draft, setDraft] = useState(initialDraft);
  const publish = usePublishCoverage({ mutation: { onSuccess: onPublished } });
  function update(patch: Partial<Coverage>) {
    publish.reset();
    setDraft((current) => ({ ...current, ...patch }));
  }
  const branchId = scope === 'branch' ? draft.branchId : null;
  const canPublish =
    (scope === 'organization' || !!branchId) &&
    check('leaves.manage', { branchId, global: scope === 'organization' }).allowed;
  const combined = draft.regime === Regime.Combined;
  const osh = combined || draft.regime === Regime.OshCode;
  const tamilEmployee = draft.regime === Regime.TamilNaduShops && selector === 'employee';
  const statutory = osh || draft.regime === Regime.TamilNaduShops;
  const auto =
    (draft.regime === Regime.OshCode && !!draft.oshWorkerCategory && !!draft.approvedOshRounding) ||
    (tamilEmployee && !!draft.reviewedTamilNaduServiceStart);
  const choices = [
    ...regimes,
    ...(selector === 'default' && scope === 'branch'
      ? [{ value: Regime.InheritOrganization, label: 'Resume organization inheritance' }]
      : []),
    ...(selector !== 'default'
      ? [{ value: Regime.InheritEstablishment, label: 'Remove override and inherit coverage' }]
      : []),
  ];
  const submit = () =>
    publish.mutate({
      data: {
        branchId,
        effectiveFrom: draft.effectiveFrom,
        regime: draft.regime,
        employeeId: selector === 'employee' ? draft.employeeId : null,
        designationId: selector === 'designation' ? draft.designationId : null,
        appropriateGovernment: osh ? draft.appropriateGovernment : null,
        oshWorkerCategory: osh ? draft.oshWorkerCategory : null,
        approvedOshRounding: osh ? draft.approvedOshRounding : null,
        reviewedTamilNaduServiceStart: tamilEmployee ? draft.reviewedTamilNaduServiceStart : null,
        combinedTreatment: combined ? draft.combinedTreatment : null,
        approvalReference: statutory ? draft.approvalReference?.trim() : null,
        autoPost: auto && !!draft.autoPost,
      },
    });
  const invalid =
    !canPublish ||
    !draft.effectiveFrom ||
    (selector === 'employee' && !draft.employeeId) ||
    (selector === 'designation' && !draft.designationId) ||
    (statutory && !draft.approvalReference?.trim()) ||
    (combined && !draft.combinedTreatment) ||
    (osh &&
      (!draft.appropriateGovernment ||
        Boolean(draft.oshWorkerCategory) !== Boolean(draft.approvedOshRounding)));

  return (
    <PublicationDialog
      isDirty={
        scope !== initialScope ||
        selector !== 'default' ||
        JSON.stringify(draft) !== JSON.stringify(initialDraft)
      }
      title="Publish Earned Leave Coverage"
      onClose={onClose}
      onSubmit={submit}
      busy={publish.isPending}
      disabled={invalid || publish.isPending}
    >
      <DialogGrid>
        <Choice
          label="Scope"
          value={scope}
          options={scopes}
          onChange={(value) => {
            setScope(value);
            update({ regime: Regime.OrganizationOnly });
          }}
        />
        {scope === 'branch' && (
          <ScopeField
            kind="branch"
            label="Branch"
            context={LookupContext.LeavePolicyTarget}
            value={draft.branchId}
            onChange={(value) => update({ branchId: value })}
          />
        )}
        <Choice
          label="Applies to"
          value={selector}
          options={selectors}
          onChange={(value) => {
            setSelector(value);
            update({ regime: Regime.OrganizationOnly, autoPost: false });
          }}
        />
        {selector !== 'default' && (
          <ScopeField
            kind={selector}
            label={selector === 'employee' ? 'Employee' : 'Designation'}
            value={selector === 'employee' ? draft.employeeId : draft.designationId}
            onChange={(value) =>
              update(selector === 'employee' ? { employeeId: value } : { designationId: value })
            }
          />
        )}
        <div className="space-y-1.5">
          <DateField
            label="Effective date"
            value={draft.effectiveFrom}
            onChange={(value) => update({ effectiveFrom: value })}
          />
          {getErrorStatus(publish.error) === 409 && <FormError error={publish.error} />}
        </div>
        <Choice
          label="Regime"
          value={draft.regime}
          options={choices}
          onChange={(regime) => update({ regime, autoPost: false })}
        />
        {statutory && (
          <TextField
            label="Approval reference"
            value={draft.approvalReference}
            onChange={(approvalReference) => update({ approvalReference })}
            required
            maxLength={200}
          />
        )}
        {osh && (
          <Choice
            label="Appropriate government"
            value={draft.appropriateGovernment}
            options={enumOptions(Government)}
            onChange={(appropriateGovernment) => update({ appropriateGovernment })}
          />
        )}
        {combined && (
          <Choice
            label="Combined treatment"
            value={draft.combinedTreatment}
            options={enumOptions(Treatment)}
            onChange={(combinedTreatment) => update({ combinedTreatment })}
          />
        )}
        {osh && (
          <Choice
            label="Approved worker category"
            value={draft.oshWorkerCategory ?? ''}
            options={[{ value: '', label: 'Review at assessment' }, ...enumOptions(Worker)]}
            onChange={(value) =>
              update(
                value
                  ? { oshWorkerCategory: value }
                  : { oshWorkerCategory: null, approvedOshRounding: null, autoPost: false },
              )
            }
          />
        )}
        {osh && draft.oshWorkerCategory && (
          <Choice
            label="Approved rounding"
            value={draft.approvedOshRounding}
            options={enumOptions(Rounding)}
            onChange={(approvedOshRounding) => update({ approvedOshRounding })}
          />
        )}
        {tamilEmployee && (
          <DateField
            label="Reviewed continuous-service start"
            value={draft.reviewedTamilNaduServiceStart}
            onChange={(value) => update({ reviewedTamilNaduServiceStart: value || null })}
          />
        )}
      </DialogGrid>
      {combined && !draft.combinedTreatment && (
        <p className="text-sm text-muted-foreground">
          Select the reviewed treatment before publishing combined coverage.
        </p>
      )}
      {auto && (
        <CheckField
          label="Post automatically using the approved profile"
          checked={draft.autoPost}
          onChange={(autoPost) => update({ autoPost })}
        />
      )}
      {!canPublish && (
        <p className="text-sm text-muted-foreground">Choose a scope you can manage.</p>
      )}
      {getErrorStatus(publish.error) !== 409 && <FormError error={publish.error} />}
    </PublicationDialog>
  );
}

export function BenefitPublication({ initialBranch, onClose, onPublished }: Props) {
  const { check } = usePermissions();
  const [initialScope] = useState<'organization' | 'branch'>(
    initialBranch || !check('leaves.manage', { global: true }).allowed ? 'branch' : 'organization',
  );
  const [scope, setScope] = useState(initialScope);
  const [branch, setBranch] = useState(initialBranch);
  const [date, setDate] = useState('');
  const [inherit, setInherit] = useState(false);
  const [initialTerms] = useState<Terms>({
    firstCredit: FirstCredit.FirstEligibleBoundary,
    joiningGrantDays: 0,
    creditDays: 0,
    eligibilityAfterDays: 0,
    leaveYearStartMonth: 1,
    maxBalanceDays: 0,
    carryForwardDays: 0,
  });
  const [terms, setTerms] = useState(initialTerms);
  const [joinedAt, setJoinedAt] = useState('');
  const [through, setThrough] = useState('');
  const [openingOrganizationDays, setOpening] = useState<number | undefined>(0);
  const [pendingOrganizationDays, setPending] = useState<number | undefined>(0);
  const publish = usePublishBenefit({ mutation: { onSuccess: onPublished } });
  const preview = usePreviewBenefit();
  const branchId = scope === 'branch' ? branch : null;
  const inheritOrganization = scope === 'branch' && inherit;
  const schedule: Schedule = {
    branchId,
    effectiveFrom: date,
    terms: inheritOrganization ? null : terms,
  };
  const canPublish =
    (scope === 'organization' || !!branchId) &&
    check('leaves.manage', { branchId, global: scope === 'organization' }).allowed;
  const validTerms =
    terms.joiningGrantDays !== undefined &&
    terms.creditDays !== undefined &&
    terms.eligibilityAfterDays !== undefined &&
    terms.maxBalanceDays !== undefined &&
    terms.carryForwardDays !== undefined &&
    !!terms.creditFrequency;
  const invalid = !canPublish || !date || (!inheritOrganization && !validTerms);
  const number = (
    key:
      | 'joiningGrantDays'
      | 'creditDays'
      | 'eligibilityAfterDays'
      | 'maxBalanceDays'
      | 'carryForwardDays',
    label: string,
    step?: number,
  ) => (
    <DaysField
      label={label}
      value={terms[key]}
      step={step}
      onChange={(value) => setTerms({ ...terms, [key]: value })}
    />
  );
  const scenario = {
    schedule,
    joinedAt,
    through,
    openingOrganizationDays,
    pendingOrganizationDays,
  };
  const [previewedScenario, setPreviewedScenario] = useState('');
  const result: BenefitPreview | undefined =
    previewedScenario === JSON.stringify(scenario) ? preview.data : undefined;
  return (
    <PublicationDialog
      isDirty={
        scope !== initialScope ||
        branch !== initialBranch ||
        Boolean(date || inherit || joinedAt || through) ||
        openingOrganizationDays !== 0 ||
        pendingOrganizationDays !== 0 ||
        JSON.stringify(terms) !== JSON.stringify(initialTerms)
      }
      title="Publish Organization Benefits"
      onClose={onClose}
      onSubmit={() => publish.mutate({ data: schedule })}
      busy={publish.isPending || preview.isPending}
      disabled={invalid || publish.isPending || preview.isPending}
      actions={
        <Button
          type="button"
          variant="outline"
          disabled={invalid || !joinedAt || !through || preview.isPending || publish.isPending}
          onClick={() => {
            setPreviewedScenario(JSON.stringify(scenario));
            preview.mutate({ data: scenario });
          }}
        >
          Preview
        </Button>
      }
    >
      <DialogGrid>
        <Choice label="Scope" value={scope} options={scopes} onChange={setScope} />
        {scope === 'branch' && (
          <ScopeField
            kind="branch"
            label="Branch"
            context={LookupContext.LeavePolicyTarget}
            value={branch}
            onChange={setBranch}
          />
        )}
        <div className="space-y-1.5">
          <DateField
            label="Effective date"
            value={date}
            onChange={(value) => {
              publish.reset();
              setDate(value);
            }}
          />
          {getErrorStatus(publish.error) === 409 && <FormError error={publish.error} />}
        </div>
      </DialogGrid>
      {scope === 'branch' && (
        <CheckField
          label="Resume organization inheritance"
          checked={inherit}
          onChange={setInherit}
        />
      )}
      {!inheritOrganization && (
        <>
          <fieldset className="space-y-3">
            <legend className="font-medium">Joining</legend>
            <DialogGrid>
              {number('joiningGrantDays', 'Joining grant (days)')}
              {number('eligibilityAfterDays', 'Eligibility delay (days)', 1)}
            </DialogGrid>
          </fieldset>
          <fieldset className="space-y-3">
            <legend className="font-medium">Recurring credit</legend>
            <DialogGrid>
              {number('creditDays', 'Credit (days)')}
              <Choice
                label="Frequency"
                value={terms.creditFrequency}
                options={frequencies}
                onChange={(creditFrequency) =>
                  setTerms({
                    ...terms,
                    creditFrequency: creditFrequency as Terms['creditFrequency'],
                  })
                }
              />
              <Choice
                label="First credit"
                value={terms.firstCredit}
                options={[
                  { value: FirstCredit.FirstEligibleBoundary, label: 'First eligible boundary' },
                  { value: FirstCredit.ProratedFirstPeriod, label: 'Prorate first period' },
                ]}
                onChange={(firstCredit) => setTerms({ ...terms, firstCredit })}
              />
            </DialogGrid>
          </fieldset>
          <fieldset className="space-y-3">
            <legend className="font-medium">Leave year and encashment</legend>
            <DialogGrid>
              <Choice
                label="Leave-year start"
                value={String(terms.leaveYearStartMonth)}
                options={MONTH_OPTIONS}
                onChange={(value) => setTerms({ ...terms, leaveYearStartMonth: Number(value) })}
              />
              {number('maxBalanceDays', 'Balance cap (days)')}
              {number('carryForwardDays', 'Carry-forward cap (days)')}
            </DialogGrid>
            <CheckField
              label="Allow organization encashment"
              checked={terms.allowOrganizationEncashment}
              onChange={(allowOrganizationEncashment) =>
                setTerms({ ...terms, allowOrganizationEncashment })
              }
            />
          </fieldset>
        </>
      )}
      <fieldset className="space-y-3 border-t pt-4">
        <legend className="font-medium">Preview scenario</legend>
        <DialogGrid>
          <DateField label="Joining date" value={joinedAt} onChange={setJoinedAt} />
          <DateField label="Preview through" value={through} onChange={setThrough} />
          <DaysField
            label="Opening organization days"
            value={openingOrganizationDays}
            onChange={setOpening}
          />
          <DaysField
            label="Pending organization days"
            value={pendingOrganizationDays}
            onChange={setPending}
          />
        </DialogGrid>
        {previewedScenario === JSON.stringify(scenario) && <FormError error={preview.error} />}
        {result && (
          <>
            <p className="text-sm font-medium">
              Closing organization balance: {result.closingOrganizationDays} days
            </p>
            <EarnedTable
              query={{
                data: {
                  data: result.movements.map((movement, index) => ({
                    ...movement,
                    id: String(index),
                  })),
                },
                isPending: false,
                error: null,
              }}
              empty="No movements in this period."
              columns={[
                { label: 'Date', render: (row) => row.date },
                { label: 'Joining', render: (row) => row.joiningDays },
                { label: 'Credit', render: (row) => row.periodDays },
                { label: 'Lapse', render: (row) => row.lapsedDays },
                { label: 'Closing balance', render: (row) => row.closingOrganizationDays },
              ]}
            />
          </>
        )}
      </fieldset>
      {!canPublish && (
        <p className="text-sm text-muted-foreground">Choose a scope you can manage.</p>
      )}
      {getErrorStatus(publish.error) !== 409 && <FormError error={publish.error} />}
    </PublicationDialog>
  );
}
