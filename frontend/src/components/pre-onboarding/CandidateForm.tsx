import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogBody,
  DialogFooter,
  DialogGrid,
} from '@/components/ui/dialog';
import { loadOnboardingReferenceOptions } from '@/components/employees/onboarding/options';
import { NumberInput } from '@/components/common/NumberInput';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { DatePicker } from '@/components/common/DatePicker';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Label } from '@/components/ui/label';
import { getErrorMessage } from '@/lib/errorUtils';
import { CompensationEditor } from './CompensationEditor';
import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { seyalFeaturesCoreHRPreOnboardingGetOnboardingCompensationOptionsEndpoint as compensationOptions } from '@/api/endpoints/core-hr/core-hr';
import type {
  SeyalFeaturesCoreHRPreOnboardingCandidateInput as InputType,
  SeyalFeaturesCoreHRPreOnboardingCandidateDetailResponse as Candidate,
} from '@/api/models';
import { Input } from '@/components/ui/input';
import { Button } from '@/components/ui/button';
import { SearchSelect } from '@/components/common/SearchSelect';

import { useOnboardingOptions } from '@/components/employees/onboarding/options';
import { OptionSelect } from '@/components/employees/onboarding/OptionSelect';
import { RoleGrant } from '@/components/employees/onboarding/RoleGrant';
import { toRoleAssignment, type Grant } from '@/components/employees/onboarding/roleScopes';
import {
  SupervisorEditor,
  type SupervisorDraft,
} from '@/components/employees/onboarding/SupervisorEditor';
import { CreateCandidateEndpoint, UpdateCandidateEndpoint } from './api';
import { match, useAction } from './shared';

const { loadBranchOptions } = createLookupLoaders(LookupContext.OnboardingTarget);

export function CandidateForm({
  candidate,
  onDone,
}: {
  candidate?: Candidate;
  onDone: () => void;
}) {
  const [initialDraft] = useState<InputType>(
    candidate
      ? {
          ...candidate,
          additionalSalaryLines: (candidate.salaryBreakdown?.lines ?? []).filter(
            (l) => !l.componentId,
          ),
          salaryComponents: (candidate.salaryBreakdown?.lines ?? [])
            .filter((l) => l.componentId)
            .map((l) => ({
              componentId: l.componentId!,
              componentType: l.category as NonNullable<
                InputType['salaryComponents']
              >[number]['componentType'],
              calculationType: l.calculationType,
              value: l.value,
            })),
        }
      : {
          initialAssignment: {
            branchId: '',
            departmentId: '',
            designationId: '',
            shiftId: '',
            workWeekProfileId: '',
          },
          salaryComponents: [],
        },
  );
  const [draft, setDraft] = useState<InputType>(initialDraft);
  const [initialGrants] = useState<Grant[]>(
    (candidate?.roleAssignments ?? []).map((r) => ({
      id: crypto.randomUUID(),
      roleId: r.roleId,
      branchId: r.branchId ?? '',
      departmentId: r.departmentId ?? '',
      scope: r.directReportsOnly
        ? 'DirectReports'
        : r.departmentId
          ? 'Department'
          : r.branchId
            ? 'Branch'
            : 'Global',
    })),
  );
  const [grants, setGrants] = useState<Grant[]>(initialGrants);
  const [initialSupervisors] = useState<SupervisorDraft[]>(
    (candidate?.supervisors ?? []).map((r) => ({ ...r, id: crypto.randomUUID() })),
  );
  const [supervisors, setSupervisors] = useState<SupervisorDraft[]>(initialSupervisors);
  const action = useAction();
  const assignment = draft.initialAssignment!;
  const options = useOnboardingOptions(
    assignment.branchId,
    assignment.departmentId,
    String(draft.proposedJoiningDate ?? ''),
    true,
    assignment,
  );
  const compensation = useQuery({
    queryKey: [
      '/api/v1/onboarding/compensation-options',
      assignment.branchId,
      assignment.departmentId,
    ],
    enabled: Boolean(assignment.branchId && assignment.departmentId),
    queryFn: ({ signal }) =>
      compensationOptions(
        {
          branchId: assignment.branchId,
          departmentId: assignment.departmentId,
          page: 1,
          pageSize: 1,
        },
        undefined,
        signal,
      ),
  });
  const canAddPayrollComponents = Boolean(
    compensation.data?.payrollAvailable && compensation.data.components?.count,
  );
  const manualCategories = (compensation.data?.manualCategories ?? []).map((category) => ({
    value: category.value,
    label: category.label,
  }));
  const componentNames = Object.fromEntries(
    (candidate?.salaryBreakdown?.lines ?? [])
      .filter((line) => line.componentId)
      .map((line) => [line.componentId!, line.name]),
  );
  const set = (patch: Partial<InputType>) => setDraft({ ...draft, ...patch });
  const [submitAttempted, setSubmitAttempted] = useState(false);
  const missingFields: string[] = (
    [
      ['branchId', 'Branch'],
      ['departmentId', 'Department'],
      ['designationId', 'Designation'],
      ['shiftId', 'Shift'],
      ['workWeekProfileId', 'Work week'],
    ] as const
  )
    .filter(([key]) => !assignment[key])
    .map(([, label]) => label);
  if (!draft.proposedJoiningDate) missingFields.push('Joining date');
  if (draft.salaryComponents?.some((component) => !component.componentId))
    missingFields.push('A selected component for each salary row');

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      JSON.stringify(draft) !== JSON.stringify(initialDraft) ||
      JSON.stringify(grants) !== JSON.stringify(initialGrants) ||
      JSON.stringify(supervisors) !== JSON.stringify(initialSupervisors),
    disabled: action.isPending,
    onClose: onDone,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout={'three-column'}>
        <DialogHeader>
          <DialogTitle>{candidate ? 'Edit candidate' : 'Candidate'}</DialogTitle>
        </DialogHeader>
        <form
          className="dialog-form"
          onSubmit={(e) => {
            e.preventDefault();
            setSubmitAttempted(true);
            if (missingFields.length) return;
            const value = {
              ...draft,
              roleAssignments: grants.map(toRoleAssignment),
              supervisors: supervisors.map(({ supervisorId, type }) => ({ supervisorId, type })),
            };
            action.mutate(async () => {
              if (candidate?.id)
                await UpdateCandidateEndpoint(
                  candidate.id,
                  value,
                  match(candidate.concurrencyToken),
                );
              else await CreateCandidateEndpoint(value);
              onDone();
            });
          }}
        >
          <DialogBody className="space-y-6">
            <h3 className="font-medium">Candidate details</h3>
            <DialogGrid columns={3} className="items-end gap-x-4 gap-y-4">
              {(['firstName', 'lastName', 'email', 'phone', 'customEmployeeCode'] as const).map(
                (key) => (
                  <Label
                    key={key}
                    className="flex min-w-0 flex-col items-stretch gap-1.5 text-xs leading-4 font-medium"
                  >
                    {
                      {
                        firstName: 'First name',
                        lastName: 'Last name',
                        email: 'Email',
                        phone: 'Phone',
                        customEmployeeCode: 'Employee code (optional)',
                      }[key]
                    }
                    <Input
                      required={key !== 'customEmployeeCode'}
                      type={key === 'email' ? 'email' : 'text'}
                      value={draft[key] ?? ''}
                      onChange={(e) => set({ [key]: e.target.value })}
                    />
                  </Label>
                ),
              )}
              <div className="flex min-w-0 flex-col gap-1.5">
                <Label htmlFor="candidate-joining-date" className="text-xs leading-4">
                  Joining date
                </Label>
                <DatePicker
                  id="candidate-joining-date"
                  clearable={false}
                  value={String(draft.proposedJoiningDate ?? '') || null}
                  onChange={(date) => set({ proposedJoiningDate: date ?? '' })}
                />
              </div>
            </DialogGrid>
            <section className="space-y-3 border-t pt-5">
              <h3 className="font-medium">Assignment & offer</h3>
              <DialogGrid columns={3} className="items-end gap-x-4 gap-y-4">
                <Label className="flex min-w-0 flex-col items-stretch gap-1.5 text-xs leading-4 font-medium">
                  Annual CTC
                  <NumberInput
                    required
                    min="0.01"
                    step="0.01"
                    value={draft.offeredAnnualCtc ?? ''}
                    onChange={(e) => set({ offeredAnnualCtc: Number(e.target.value) })}
                  />
                </Label>
                <div className="flex min-w-0 flex-col gap-1.5">
                  <Label className="text-xs leading-4 font-medium" id="candidate-branch-label">
                    Branch
                  </Label>
                  <SearchSelect
                    aria-labelledby="candidate-branch-label"
                    aria-label="Branch"
                    placeholder="Branch"
                    value={assignment.branchId}
                    initialOption={
                      candidate?.branchName
                        ? { value: assignment.branchId, label: candidate.branchName }
                        : null
                    }
                    loadOptions={loadBranchOptions}
                    onValueChange={(v) =>
                      set({
                        initialAssignment: {
                          branchId: v ?? '',
                          departmentId: '',
                          designationId: '',
                          shiftId: '',
                          workWeekProfileId: '',
                        },
                      })
                    }
                  />
                </div>
                {(['departmentId', 'designationId', 'shiftId', 'workWeekProfileId'] as const).map(
                  (key, i) => (
                    <OptionSelect
                      key={key}
                      loadOptions={(search, signal) =>
                        loadOnboardingReferenceOptions(
                          (['departments', 'designations', 'shifts', 'workWeekProfiles'] as const)[
                            i
                          ],
                          assignment,
                          search,
                          signal,
                        )
                      }
                      label={['Department', 'Designation', 'Shift', 'Work week'][i]}
                      value={assignment[key]}
                      options={(
                        options.data?.[
                          (['departments', 'designations', 'shifts', 'workWeekProfiles'] as const)[
                            i
                          ]
                        ]?.data ?? []
                      ).map((o) => ({ value: o.id!, label: o.name ?? 'Option' }))}
                      onChange={(v) =>
                        set({
                          initialAssignment: {
                            ...assignment,
                            [key]: v,
                            ...(key === 'departmentId' ? { designationId: '' } : {}),
                          },
                        })
                      }
                    />
                  ),
                )}
              </DialogGrid>
            </section>
            {options.isError && (
              <Alert variant="destructive">
                <AlertDescription>
                  {getErrorMessage(options.error, 'Could not load assignment options.')}
                </AlertDescription>
              </Alert>
            )}
            {compensation.isError && (
              <Alert variant="destructive">
                <AlertDescription>
                  {getErrorMessage(compensation.error, 'Could not load compensation options.')}
                </AlertDescription>
              </Alert>
            )}
            {(canAddPayrollComponents || Boolean(draft.salaryComponents?.length)) && (
              <CompensationEditor
                value={draft.salaryComponents ?? []}
                onChange={(salaryComponents) => set({ salaryComponents })}
                branchId={assignment.branchId}
                departmentId={assignment.departmentId}
                allowAdd={canAddPayrollComponents}
                componentNames={componentNames}
              />
            )}
            {compensation.data &&
              !compensation.data.payrollAvailable &&
              Boolean(draft.salaryComponents?.length) && (
                <div className="space-y-2">
                  <p className="text-sm text-muted-foreground">
                    This draft uses payroll components that are no longer available. Keep the
                    offered amounts as manual salary lines to continue.
                  </p>
                  <Button
                    type="button"
                    variant="outline"
                    onClick={() =>
                      set({
                        salaryComponents: [],
                        additionalSalaryLines: [
                          ...(draft.additionalSalaryLines ?? []),
                          ...(candidate?.salaryBreakdown?.lines ?? [])
                            .filter((line) => line.componentId)
                            .map((line) => ({
                              ...line,
                              componentId: null,
                              calculationType: 'FlatAmount' as const,
                              value: line.monthly,
                            })),
                        ],
                      })
                    }
                  >
                    Use manual salary breakdown
                  </Button>
                </div>
              )}
            <section className="space-y-3">
              <h3 className="font-medium">Manual salary breakdown (optional)</h3>
              {(draft.additionalSalaryLines ?? []).map((line, i) => (
                <DialogGrid columns={2} className="items-end gap-4 rounded-lg border p-4" key={i}>
                  <Label className="flex min-w-0 flex-col items-stretch gap-1.5 text-xs leading-4 font-medium">
                    Name
                    <Input
                      required
                      value={line.name}
                      onChange={(e) =>
                        set({
                          additionalSalaryLines: draft.additionalSalaryLines!.map((l, j) =>
                            i === j ? { ...l, name: e.target.value } : l,
                          ),
                        })
                      }
                    />
                  </Label>
                  <OptionSelect
                    label="Line type"
                    value={line.category}
                    options={manualCategories}
                    onChange={(category) =>
                      set({
                        additionalSalaryLines: draft.additionalSalaryLines!.map((l, j) =>
                          i === j ? { ...l, category } : l,
                        ),
                      })
                    }
                  />
                  <Label className="flex min-w-0 flex-col items-stretch gap-1.5 text-xs leading-4 font-medium">
                    Monthly amount
                    <NumberInput
                      min={0}
                      step="any"
                      required
                      value={line.monthly}
                      onChange={(e) =>
                        set({
                          additionalSalaryLines: draft.additionalSalaryLines!.map((l, j) =>
                            i === j ? { ...l, monthly: Number(e.target.value) } : l,
                          ),
                        })
                      }
                    />
                  </Label>
                  <Button
                    type="button"
                    variant="ghost"
                    className="justify-self-end"
                    onClick={() =>
                      set({
                        additionalSalaryLines: draft.additionalSalaryLines!.filter(
                          (_, j) => j !== i,
                        ),
                      })
                    }
                  >
                    Remove salary line
                  </Button>
                </DialogGrid>
              ))}
              <Button
                type="button"
                variant="outline"
                disabled={!manualCategories.length}
                onClick={() =>
                  set({
                    additionalSalaryLines: [
                      ...(draft.additionalSalaryLines ?? []),
                      {
                        componentId: null,
                        name: '',
                        category: manualCategories[0]!.value,
                        calculationType: 'FlatAmount',
                        value: 0,
                        monthly: 0,
                        annual: 0,
                      },
                    ],
                  })
                }
              >
                Add manual salary line
              </Button>
            </section>
            {grants.map((g) => (
              <RoleGrant
                key={g.id}
                grant={g}
                homeBranchId={assignment.branchId}
                disabled={action.isPending}
                onChange={(patch) =>
                  setGrants(grants.map((r) => (r.id === g.id ? { ...r, ...patch } : r)))
                }
                onRemove={() => setGrants(grants.filter((r) => r.id !== g.id))}
              />
            ))}
            <h3 className="font-medium">Roles</h3>
            <Button
              type="button"
              variant="outline"
              onClick={() =>
                setGrants([
                  ...grants,
                  {
                    id: crypto.randomUUID(),
                    roleId: '',
                    branchId: '',
                    departmentId: '',
                    scope: 'Global',
                  },
                ])
              }
            >
              Add role
            </Button>
            <SupervisorEditor
              value={supervisors}
              onChange={setSupervisors}
              disabled={action.isPending}
            />
            {action.isError && (
              <Alert variant="destructive">
                <AlertDescription>
                  {getErrorMessage(action.error, 'Could not save. Check the fields above.')}
                </AlertDescription>
              </Alert>
            )}
            {submitAttempted && missingFields.length > 0 && (
              <Alert variant="destructive">
                <AlertDescription className="space-y-2">
                  <p>Complete the following before saving:</p>
                  <ul className="list-disc space-y-1 pl-5">
                    {missingFields.map((field) => (
                      <li key={field}>{field}</li>
                    ))}
                  </ul>
                </AlertDescription>
              </Alert>
            )}
          </DialogBody>
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              disabled={action.isPending}
              onClick={requestClose}
            >
              Cancel
            </Button>
            <Button type="submit" disabled={action.isPending}>
              {action.isPending ? 'Saving…' : 'Save candidate'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
