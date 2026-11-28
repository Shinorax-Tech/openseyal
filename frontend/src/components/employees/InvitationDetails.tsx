import { usePermissions } from '@/hooks/usePermissions';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { isAxiosError } from 'axios';
import { onboardingOptionsQueryKey } from './onboarding/options';
import { getErrorMessage } from '@/lib/errorUtils';
import type { SeyalFeaturesCoreHRInvitationsInvitationResponse as Invitation } from '@/api/models';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { Send, Ban, Loader2 } from '@/components/ui/icons';
import { loadEmployeeOptionsByIds } from '@/api/searchLoaders';
import { useOnboardingOptions } from './onboarding/options';
import {
  useSeyalFeaturesCoreHRInvitationsGetInvitationEndpoint,
  seyalFeaturesCoreHRInvitationsResendInvitationEndpoint,
  seyalFeaturesCoreHRInvitationsRevokeInvitationEndpoint,
  getSeyalFeaturesCoreHRInvitationsGetInvitationsEndpointQueryKey,
  getSeyalFeaturesCoreHRInvitationsGetInvitationEndpointQueryKey,
  seyalFeaturesCoreHRInvitationsGetInvitationEndpoint,
} from '@/api/endpoints/core-hr/core-hr';
import {
  Sheet,
  SheetContent,
  SheetHeader,
  SheetTitle,
  SheetBody,
  SheetFooter,
} from '@/components/ui/sheet';
import { Button } from '@/components/ui/button';
import { QueryContent, DetailField } from '@/components/entity-inspector/InspectorShared';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { getEnumLabel } from '@/schema';

export function InvitationDetails({ id, onClose }: { id: string; onClose: () => void }) {
  const { can, canAny, check } = usePermissions();
  const queryClient = useQueryClient();
  const [actionError, setActionError] = useState<string | null>(null);
  const [actionSuccess, setActionSuccess] = useState<string | null>(null);
  const [processingId, setProcessingId] = useState<string | null>(null);
  const [targetRevokeInvitation, setTargetRevokeInvitation] = useState<Invitation | null>(null);
  const query = useSeyalFeaturesCoreHRInvitationsGetInvitationEndpoint(id);
  const invitation = query.data;
  const assignment = invitation?.initialAssignment;
  const options = useOnboardingOptions(
    assignment?.branchId || '',
    assignment?.departmentId || '',
    invitation?.joinedAt || '',
    canAny(['employees.manage', 'organization.manage']),
    assignment ?? undefined,
  );
  const supervisorIds = (invitation?.supervisors ?? []).map((item) => item.supervisorId);
  const supervisors = useQuery({
    queryKey: ['invitation-supervisors', supervisorIds],
    enabled: supervisorIds.length > 0 && can('employees.read'),
    queryFn: ({ signal }) => loadEmployeeOptionsByIds(supervisorIds, signal),
  });
  const optionName = (
    key: 'departments' | 'designations' | 'shifts' | 'workWeekProfiles',
    id?: string,
  ) => options.data?.[key]?.data?.find((item) => item.id === id)?.name;

  const refreshInvitations = () =>
    Promise.all([
      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesCoreHRInvitationsGetInvitationsEndpointQueryKey(),
      }),
      queryClient.invalidateQueries({ queryKey: onboardingOptionsQueryKey }),
      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesCoreHRInvitationsGetInvitationEndpointQueryKey(id),
      }),
    ]);
  const runAction = async (invitation: Invitation, action: 'resend' | 'revoke') => {
    if (!invitation.id || processingId) return false;
    setProcessingId(invitation.id);
    setActionError(null);
    setActionSuccess(null);
    try {
      const latest = query.data ?? invitation;
      const current = latest.concurrencyToken
        ? latest
        : await seyalFeaturesCoreHRInvitationsGetInvitationEndpoint(invitation.id);
      if (!current.concurrencyToken)
        throw new Error('Refresh this invitation before trying again.');
      const request = { headers: { 'If-Match': current.concurrencyToken } };
      if (action === 'resend')
        await seyalFeaturesCoreHRInvitationsResendInvitationEndpoint(invitation.id, request);
      else await seyalFeaturesCoreHRInvitationsRevokeInvitationEndpoint(invitation.id, request);
      setActionSuccess(
        action === 'resend'
          ? `Invitation sent to ${invitation.email}.`
          : `Invitation revoked for ${invitation.email}.`,
      );
      await refreshInvitations();
      return true;
    } catch (error) {
      if (isAxiosError(error) && error.response?.status === 412) {
        setActionError('This invitation has changed. Review the refreshed record and try again.');
        await refreshInvitations();
      } else setActionError(getErrorMessage(error, `Could not ${action} the invitation.`));
      return false;
    } finally {
      setProcessingId(null);
    }
  };

  const date = (value?: string | null) => (value ? new Date(value).toLocaleString() : '-');
  return (
    <Sheet
      open
      onOpenChange={(open) => {
        if (!open && !processingId) onClose();
      }}
    >
      <SheetContent>
        <SheetHeader>
          <SheetTitle>Invitation details</SheetTitle>
        </SheetHeader>
        <SheetBody className="space-y-4">
          {actionError && (
            <Alert variant="destructive" className="py-2.5">
              <AlertDescription className="text-xs">{actionError}</AlertDescription>
            </Alert>
          )}

          {actionSuccess && (
            <Alert className="border-success/20 bg-success-soft py-2.5 text-success">
              <AlertDescription className="text-xs">{actionSuccess}</AlertDescription>
            </Alert>
          )}

          <QueryContent query={query}>
            {invitation && (
              <dl className="grid gap-5 sm:grid-cols-2">
                <DetailField label="First name">{invitation.firstName || '-'}</DetailField>
                <DetailField label="Last name">{invitation.lastName || '-'}</DetailField>
                <DetailField label="Email">{invitation.email}</DetailField>
                <DetailField label="Status">
                  {invitation.status
                    ? getEnumLabel('Invitations', 'status', invitation.status)
                    : '-'}
                </DetailField>
                <DetailField label="Roles & access">
                  <div className="space-y-2">
                    {(invitation.roleAssignments ?? []).map((grant, index) => (
                      <div key={index}>
                        <EntityLink type="role" id={grant.roleId} label={grant.roleName} />
                        <div className="text-xs text-muted-foreground">
                          {grant.directReportsOnly ? (
                            'Direct reports'
                          ) : grant.departmentId ? (
                            <>
                              <EntityLink type="branch" id={grant.branchId} label="Branch" /> ·{' '}
                              <EntityLink
                                type="department"
                                id={grant.departmentId}
                                label="Department"
                              />
                            </>
                          ) : grant.branchId ? (
                            <EntityLink type="branch" id={grant.branchId} label="Branch" />
                          ) : (
                            'Entire organization'
                          )}
                        </div>
                      </div>
                    ))}
                  </div>
                </DetailField>
                <DetailField label="Branch">
                  <EntityLink
                    type="branch"
                    id={invitation.initialAssignment?.branchId || invitation.branchId}
                    label={invitation.branchName || 'Branch'}
                  />
                </DetailField>
                <DetailField label="Department">
                  <EntityLink
                    type="department"
                    id={invitation.initialAssignment?.departmentId}
                    label={optionName('departments', assignment?.departmentId) || 'Department'}
                  />
                </DetailField>
                <DetailField label="Designation">
                  <EntityLink
                    type="designation"
                    id={invitation.initialAssignment?.designationId}
                    label={optionName('designations', assignment?.designationId) || 'Designation'}
                  />
                </DetailField>
                <DetailField label="Shift">
                  <EntityLink
                    type="shift"
                    id={invitation.initialAssignment?.shiftId}
                    label={optionName('shifts', assignment?.shiftId) || 'Shift'}
                  />
                </DetailField>
                <DetailField label="Work week profile">
                  <EntityLink
                    type="workWeekProfile"
                    id={invitation.initialAssignment?.workWeekProfileId}
                    label={
                      optionName('workWeekProfiles', assignment?.workWeekProfileId) ||
                      'Work week profile'
                    }
                  />
                </DetailField>
                <DetailField label="Supervisors">
                  <div className="space-y-2">
                    {invitation.supervisors?.length
                      ? invitation.supervisors.map((supervisor) => (
                          <div key={supervisor.supervisorId}>
                            <EntityLink
                              type="employee"
                              id={supervisor.supervisorId}
                              label={
                                supervisors.data?.find(
                                  (item) => item.value === supervisor.supervisorId,
                                )?.label || 'Supervisor'
                              }
                            />{' '}
                            · {supervisor.type}
                          </div>
                        ))
                      : 'None'}
                  </div>
                </DetailField>
                <DetailField label="Invited by">{invitation.invitedByName || '-'}</DetailField>
                <DetailField label="Employee code">
                  {invitation.customEmployeeCode || 'Automatic'}
                </DetailField>
                <DetailField label="Joining date">{invitation.joinedAt || '-'}</DetailField>
                <DetailField label="Sent">{date(invitation.createdAt)}</DetailField>
                <DetailField label="Expires">{date(invitation.expiresAt)}</DetailField>
                <DetailField label="Accepted">{date(invitation.acceptedAt)}</DetailField>
                <DetailField label="Revoked">{date(invitation.revokedAt)}</DetailField>
              </dl>
            )}
          </QueryContent>
        </SheetBody>
        <SheetFooter>
          <Button variant="outline" disabled={processingId !== null} onClick={onClose}>
            Close
          </Button>
          {invitation?.status === 'Pending' && !query.isError && (
            <>
              <Button
                variant="outline"
                access={check('employees.manage', invitation)}
                disabled={processingId !== null}
                onClick={() => void runAction(invitation, 'resend')}
              >
                {processingId ? (
                  <Loader2 className="size-4 animate-spin" />
                ) : (
                  <Send className="size-4" />
                )}{' '}
                Resend
              </Button>
              <Button
                variant="destructive"
                access={check('employees.manage', invitation)}
                disabled={processingId !== null}
                onClick={() => {
                  setActionError(null);
                  setTargetRevokeInvitation(invitation);
                }}
              >
                <Ban className="size-4" /> Revoke
              </Button>
            </>
          )}
        </SheetFooter>
        <ConfirmDialog
          open={Boolean(targetRevokeInvitation)}
          onOpenChange={(open) => !open && setTargetRevokeInvitation(null)}
          title="Revoke Invitation"
          description={
            <>
              <p>
                Revoke the invitation for {targetRevokeInvitation?.email || 'this candidate'}? Their
                link will stop working, and their employee code will be released.
              </p>
              {actionError && (
                <p role="alert" className="mt-2 text-destructive">
                  {actionError}
                </p>
              )}
            </>
          }
          confirmLabel="Revoke Invitation"
          isLoading={processingId !== null}
          onConfirm={async () => {
            if (!targetRevokeInvitation) return false;
            const succeeded = await runAction(targetRevokeInvitation, 'revoke');
            if (succeeded) setTargetRevokeInvitation(null);
            return succeeded;
          }}
        />
      </SheetContent>
    </Sheet>
  );
}
