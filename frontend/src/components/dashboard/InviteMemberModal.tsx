import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { loadOnboardingReferenceOptions } from '@/components/employees/onboarding/options';
import { PermissionButton } from '@/components/auth/PermissionButton';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { useEffect, useRef, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  DialogBody,
  DialogGrid,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogDescription,
  DialogFooter,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Plus, Send } from '@/components/ui/icons';
import { SearchSelect } from '@/components/common/SearchSelect';
import { DatePicker } from '@/components/common/DatePicker';

import {
  useSeyalFeaturesCoreHRBranchesGetBranchEndpoint,
  useSeyalFeaturesCoreHRInvitationsCreateOnboardingInvitationEndpoint,
} from '@/api/endpoints/core-hr/core-hr';
import { getErrorMessage } from '@/lib/errorUtils';
import { toast } from '@/components/ui/toast';
import { type SeyalFeaturesCoreHRInvitationsInitialAssignmentInput as Assignment } from '@/api/models';
import {
  SupervisorEditor,
  type SupervisorDraft,
} from '@/components/employees/onboarding/SupervisorEditor';
import { OptionSelect } from '@/components/employees/onboarding/OptionSelect';
import { RoleGrant } from '@/components/employees/onboarding/RoleGrant';
import {
  canGrant,
  toRoleAssignment,
  type Grant,
} from '@/components/employees/onboarding/roleScopes';
import type { GridifyPagingOfSeyalFeaturesCoreHRInvitationsOnboardingRoleOption as RoleOptions } from '@/api/models';
import {
  onboardingOptionsQueryKey,
  onboardingRolesQueryKey,
  useOnboardingOptions,
} from '@/components/employees/onboarding/options';

const { loadBranchOptions } = createLookupLoaders(LookupContext.OnboardingTarget);

export interface InviteMemberModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  organizationName?: string;
}
export function InviteMemberModal(props: InviteMemberModalProps) {
  return props.open ? <InviteForm {...props} /> : null;
}
function InviteForm({ onOpenChange, organizationName }: InviteMemberModalProps) {
  const client = useQueryClient();
  const mutation = useSeyalFeaturesCoreHRInvitationsCreateOnboardingInvitationEndpoint();
  const [step, setStep] = useState(0);
  const [email, setEmail] = useState('');
  const [firstName, setFirstName] = useState('');
  const [lastName, setLastName] = useState('');
  const [joinedAt, setJoinedAt] = useState('');
  const [code, setCode] = useState('');
  const [assignment, setAssignment] = useState<Assignment>({
    branchId: '',
    departmentId: '',
    designationId: '',
    shiftId: '',
    workWeekProfileId: '',
  });
  const [grants, setGrants] = useState<Grant[]>([]);
  const [supervisors, setSupervisors] = useState<SupervisorDraft[]>([]);
  const [error, setError] = useState<string | null>(null);
  const branch = useSeyalFeaturesCoreHRBranchesGetBranchEndpoint(assignment.branchId, {
    query: { enabled: Boolean(assignment.branchId) },
  });
  const options = useOnboardingOptions(
    assignment.branchId,
    assignment.departmentId,
    joinedAt,
    true,
    assignment,
  );
  const busy = mutation.isPending;
  const scrollArea = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (scrollArea.current) scrollArea.current.scrollTop = 0;
  }, [step, error]);
  const steps = ['Employee details', 'Initial assignment', 'Access & review'];
  const changeAssignment = (field: keyof Assignment, value: string) => {
    setAssignment((current) => ({
      ...current,
      [field]: value,
      ...(field === 'branchId'
        ? { departmentId: '', designationId: '', shiftId: '', workWeekProfileId: '' }
        : {}),
      ...(field === 'departmentId' ? { designationId: '' } : {}),
    }));
    if (field === 'branchId') setGrants([]);
  };
  const completeAssignment = Object.values(assignment).every(Boolean);
  const submit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (busy) return;
    setError(null);
    if (!firstName.trim() || !lastName.trim() || !email.trim()) {
      setError('Enter the employee’s name and email.');
      return;
    }
    if (step < 2) {
      if (step === 0 && !joinedAt) {
        setError('Choose a joining date.');
        return;
      }
      if (step === 1 && (!completeAssignment || options.isFetching || options.isError)) {
        setError('Complete all five assignment fields before continuing.');
        return;
      }
      setStep(step + 1);
      return;
    }
    if (
      !completeAssignment ||
      !joinedAt ||
      !grants.length ||
      grants.some(
        (grant) =>
          !grant.roleId ||
          ((grant.scope === 'Branch' || grant.scope === 'Department') && !grant.branchId) ||
          (grant.scope === 'Department' && !grant.departmentId),
      )
    ) {
      setError('Complete the assignment and add at least one role with its access scope.');
      return;
    }
    const invalidScope = grants.some((grant) => {
      const queryKey = [
        ...onboardingRolesQueryKey(grant.branchId || assignment.branchId, grant.departmentId),
        grant.roleId,
      ] as const;
      const data = client.getQueryData<{
        data: NonNullable<RoleOptions['data']>;
        selected?: NonNullable<RoleOptions['data']>[number];
      }>(queryKey);
      return (
        client.getQueryState(queryKey)?.fetchStatus === 'fetching' ||
        !canGrant(grant, data?.selected)
      );
    });
    if (invalidScope) {
      setError('Choose an available role and access scope for each assignment.');
      return;
    }
    const roleAssignments = grants.map(toRoleAssignment);
    if (new Set(roleAssignments.map((grant) => JSON.stringify(grant))).size !== grants.length) {
      setError('Remove duplicate role assignments.');
      return;
    }
    if (
      supervisors.some((item) => !item.supervisorId) ||
      new Set(supervisors.map((item) => item.supervisorId)).size !== supervisors.length
    ) {
      setError('Select each supervisor and remove duplicates.');
      return;
    }
    try {
      await mutation.mutateAsync({
        data: {
          email: email.trim(),
          firstName: firstName.trim(),
          lastName: lastName.trim(),
          joinedAt,
          initialAssignment: assignment,
          roleAssignments,
          supervisors: supervisors.map(({ supervisorId, type }) => ({ supervisorId, type })),
          customEmployeeCode: code.trim() || null,
        },
      });
      void client.invalidateQueries({ queryKey: ['/api/v1/onboarding/invitations'] });
      void client.invalidateQueries({ queryKey: onboardingOptionsQueryKey });
      toast.add({
        title: 'Invitation sent',
        description: `An invitation has been sent to ${email.trim()}.`,
        type: 'success',
      });
      onOpenChange(false);
    } catch (err) {
      setError(getErrorMessage(err, 'Could not send the invitation.'));
      void options.refetch();
    }
  };
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      step > 0 ||
      Boolean(
        email || firstName || lastName || joinedAt || code || grants.length || supervisors.length,
      ) ||
      Object.values(assignment).some(Boolean),
    disabled: busy,
    onClose: () => onOpenChange(false),
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column" showCloseButton={!busy}>
        <DialogHeader>
          <DialogTitle>Invite employee</DialogTitle>
          <DialogDescription>
            Set up their first day{organizationName ? ` at ${organizationName}` : ''} before sending
            an invitation.
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={submit} className="dialog-form gap-4">
          <DialogBody ref={scrollArea}>
            <ol className="flex gap-2 text-xs" aria-label="Invitation progress">
              {steps.map((label, index) => (
                <li
                  key={label}
                  aria-current={step === index ? 'step' : undefined}
                  className={`flex-1 rounded-md px-2 py-2 ${index === step ? 'bg-primary/10 font-semibold text-primary' : 'bg-muted text-muted-foreground'}`}
                >
                  {index + 1}. {label}
                </li>
              ))}
            </ol>

            {error && (
              <Alert variant="destructive" role="alert">
                <AlertDescription>{error}</AlertDescription>
              </Alert>
            )}
            <fieldset disabled={busy} className="space-y-4">
              {step === 0 && (
                <>
                  <DialogGrid columns={2} className="gap-4">
                    <div className="space-y-1.5">
                      <Label htmlFor="invite-first">First name</Label>
                      <Input
                        id="invite-first"
                        value={firstName}
                        onChange={(e) => setFirstName(e.target.value)}
                        maxLength={200}
                        required
                        autoComplete="given-name"
                      />
                    </div>
                    <div className="space-y-1.5">
                      <Label htmlFor="invite-last">Last name</Label>
                      <Input
                        id="invite-last"
                        value={lastName}
                        onChange={(e) => setLastName(e.target.value)}
                        maxLength={200}
                        required
                        autoComplete="family-name"
                      />
                    </div>
                  </DialogGrid>
                  <div className="space-y-1.5">
                    <Label htmlFor="invite-email">Work email</Label>
                    <Input
                      id="invite-email"
                      type="email"
                      value={email}
                      onChange={(e) => setEmail(e.target.value)}
                      required
                      autoComplete="email"
                    />
                  </div>
                  <div className="space-y-1.5">
                    <Label>Joining date</Label>
                    <DatePicker
                      value={joinedAt}
                      onChange={(value) => setJoinedAt(value || '')}
                      clearable={false}
                    />
                  </div>
                </>
              )}
              {step === 1 && (
                <>
                  <div className="space-y-1.5">
                    <Label>Branch</Label>
                    <SearchSelect
                      value={assignment.branchId || null}
                      onValueChange={(value) => changeAssignment('branchId', value || '')}
                      loadOptions={loadBranchOptions}
                      initialOption={
                        branch.data?.id
                          ? { value: branch.data.id, label: branch.data.name || 'Branch' }
                          : null
                      }
                      clearable={false}
                      placeholder="Select branch"
                    />
                  </div>
                  {options.isFetching && (
                    <p className="text-xs text-muted-foreground" role="status">
                      Loading eligible assignments…
                    </p>
                  )}
                  {options.isError && (
                    <Alert variant="destructive">
                      <AlertDescription>
                        {getErrorMessage(options.error, 'Could not load onboarding options.')}{' '}
                        <Button type="button" variant="link" onClick={() => void options.refetch()}>
                          Retry
                        </Button>
                      </AlertDescription>
                    </Alert>
                  )}
                  <DialogGrid columns={2} className="gap-4">
                    {(
                      [
                        ['departmentId', 'Department', 'departments'],
                        ['designationId', 'Designation', 'designations'],
                        ['shiftId', 'Shift', 'shifts'],
                        ['workWeekProfileId', 'Work week profile', 'workWeekProfiles'],
                      ] as const
                    ).map(([field, label, collection]) => (
                      <OptionSelect
                        key={field}
                        loadOptions={(search, signal) =>
                          loadOnboardingReferenceOptions(collection, assignment, search, signal)
                        }
                        label={label}
                        value={assignment[field]}
                        onChange={(value) => changeAssignment(field, value)}
                        options={(options.data?.[collection]?.data ?? []).map((item) => ({
                          value: item.id!,
                          label: item.name || 'Unnamed option',
                        }))}
                        disabled={
                          (!assignment.branchId &&
                            (field === 'departmentId' || field === 'designationId')) ||
                          options.isFetching ||
                          options.isError ||
                          (field === 'designationId' && !assignment.departmentId)
                        }
                        placeholder={
                          field === 'designationId' && !assignment.departmentId
                            ? 'Select department first'
                            : `Select ${label.toLowerCase()}`
                        }
                      />
                    ))}
                  </DialogGrid>
                  <div className="space-y-1.5">
                    <Label htmlFor="invite-code">
                      Employee code <span className="text-muted-foreground">(optional)</span>
                    </Label>
                    <Input
                      id="invite-code"
                      value={code}
                      onChange={(e) => setCode(e.target.value)}
                      maxLength={64}
                      placeholder={options.data?.employeeCode?.example || 'Automatic'}
                    />
                  </div>
                </>
              )}
              {step === 2 && (
                <>
                  <div className="rounded-lg bg-muted p-3 text-xs">
                    <p className="font-semibold">
                      {firstName} {lastName} · {email}
                    </p>
                    <p className="mt-1 text-muted-foreground">{branch.data?.name}</p>
                    <p className="mt-1 text-muted-foreground">
                      Joining {joinedAt} · Employee code:{' '}
                      {code || options.data?.employeeCode?.example || 'Automatic'}
                    </p>
                    <p className="mt-1 text-muted-foreground">
                      {(['departments', 'designations', 'shifts', 'workWeekProfiles'] as const)
                        .map(
                          (key, i) =>
                            options.data?.[key]?.data?.find(
                              (item) =>
                                item.id ===
                                assignment[
                                  (
                                    [
                                      'departmentId',
                                      'designationId',
                                      'shiftId',
                                      'workWeekProfileId',
                                    ] as const
                                  )[i]
                                ],
                            )?.name,
                        )
                        .join(' · ')}
                    </p>
                  </div>
                  <div className="flex items-center justify-between">
                    <Label>Roles & access</Label>
                    <PermissionButton
                      permission="employees.manage"
                      type="button"
                      size="xs"
                      variant="outline"
                      onClick={() =>
                        setGrants((items) => [
                          ...items,
                          {
                            id: crypto.randomUUID(),
                            roleId: '',
                            scope: 'Branch',
                            branchId: assignment.branchId,
                            departmentId: '',
                          },
                        ])
                      }
                    >
                      <Plus className="size-3" />
                      Add role
                    </PermissionButton>
                  </div>
                  {!grants.length && (
                    <p className="text-xs text-muted-foreground">
                      Add at least one role. Available scopes depend on your access.
                    </p>
                  )}
                  {grants.map((grant) => (
                    <RoleGrant
                      key={grant.id}
                      grant={grant}
                      homeBranchId={assignment.branchId}
                      disabled={busy}
                      onChange={(patch) =>
                        setGrants((items) =>
                          items.map((item) =>
                            item.id === grant.id ? { ...item, ...patch } : item,
                          ),
                        )
                      }
                      onRemove={() =>
                        setGrants((items) => items.filter((item) => item.id !== grant.id))
                      }
                    />
                  ))}
                  <SupervisorEditor value={supervisors} onChange={setSupervisors} disabled={busy} />
                  <p className="text-xs text-muted-foreground">
                    The invitation expires after 7 days. Their assignment and access will be ready
                    when they accept.
                  </p>
                </>
              )}
            </fieldset>
          </DialogBody>
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              disabled={busy}
              onClick={() => {
                if (step > 0) {
                  setStep(step - 1);
                  setError(null);
                } else requestClose();
              }}
            >
              {step > 0 ? 'Back' : 'Cancel'}
            </Button>
            <PermissionButton
              permission="employees.manage"
              type="submit"
              disabled={
                busy ||
                (step === 1 && (!completeAssignment || options.isFetching || options.isError))
              }
            >
              {busy ? (
                'Sending…'
              ) : step === 2 ? (
                <>
                  <Send className="size-3.5" />
                  Send invitation
                </>
              ) : (
                'Continue'
              )}
            </PermissionButton>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
