import { SeyalFeaturesAttendanceTimesheetsTimesheetDenialCode as TimesheetDenial } from '@/api/models/seyalFeaturesAttendanceTimesheetsTimesheetDenialCode';
import { SeyalFeaturesApprovalsApprovalConfigurationDenialCode as ApprovalDenial } from '@/api/models/seyalFeaturesApprovalsApprovalConfigurationDenialCode';
import { SeyalFeaturesCommonRecordActionDenialCode as RecordDenial } from '@/api/models/seyalFeaturesCommonRecordActionDenialCode';
import { SeyalFeaturesCoreHREmployeesRoleAssignmentDenialCode as GrantDenial } from '@/api/models/seyalFeaturesCoreHREmployeesRoleAssignmentDenialCode';
import type {
  SeyalFeaturesIdentityProfileMeResponse as Profile,
  SeyalFeaturesIdentityProfileUserPermissionScopeDto as Scope,
} from '@/api/models';
import type { Permission } from '@/constants/permissions';
import { SeyalFeaturesFilesAttachmentsFileActionDenialCode as FileDenial } from '@/api/models/seyalFeaturesFilesAttachmentsFileActionDenialCode';

export interface AccessTarget {
  branchId?: string | null;
  departmentId?: string | null;
  isDirectReport?: boolean;
  global?: boolean;
}

export interface AccessDecision {
  status: 'allowed' | 'denied' | 'unknown';
  allowed: boolean;
  reason?: string;
  mutation?: boolean;
}

export const allowed: AccessDecision = { status: 'allowed', allowed: true };
export const denied = (reason = 'You do not have permission for this action.'): AccessDecision => ({
  status: 'denied',
  allowed: false,
  reason,
});
export const unknown = (): AccessDecision => ({
  status: 'unknown',
  allowed: false,
  reason: 'Access could not be verified. Reload to try again.',
});

export function hasScope(scope?: Scope): boolean {
  return Boolean(
    scope &&
    (scope.isGlobal ||
      scope.branchIds?.length ||
      scope.departmentIds?.length ||
      scope.directReportsOnly),
  );
}

/** Ignore serialization order while detecting every effective-access change. */
export function accessFingerprint(profile?: Profile): string {
  return JSON.stringify([
    profile?.userId,
    profile?.organizationId,
    profile?.employeeId,
    [...(profile?.permissions ?? [])].sort(),
    Object.entries(profile?.scopes ?? {})
      .sort(([a], [b]) => a.localeCompare(b))
      .map(([permission, scope]) => [
        permission,
        Boolean(scope.isGlobal),
        [...(scope.branchIds ?? [])].sort(),
        [...(scope.departmentIds ?? [])].sort(),
        Boolean(scope.directReportsOnly),
      ]),
  ]);
}

export function createPermissions(profile?: Profile) {
  const codes = new Set(profile?.permissions ?? []);
  const scopeFor = (permission: Permission) => profile?.scopes?.[permission];
  const can = (permission: Permission) => codes.has(permission) && hasScope(scopeFor(permission));
  const check = (permission: Permission, target?: AccessTarget): AccessDecision => {
    if (!profile) return unknown();
    if (!can(permission)) return denied();
    const scope = scopeFor(permission)!;
    if (scope.isGlobal) return allowed;
    if (!target) return allowed;
    if (target.global) return denied('This action requires organization-wide access.');
    if (
      (target.branchId && scope.branchIds?.includes(target.branchId)) ||
      (target.departmentId && scope.departmentIds?.includes(target.departmentId)) ||
      (scope.directReportsOnly && target.isDirectReport === true)
    )
      return allowed;
    if (
      (scope.directReportsOnly && target.isDirectReport === undefined) ||
      (Boolean(scope.branchIds?.length) && target.branchId === undefined) ||
      (Boolean(scope.departmentIds?.length) && target.departmentId === undefined)
    )
      return unknown();
    return denied('This record is outside your access.');
  };
  return {
    can,
    check,
    scopeFor,
    userCodes: codes,
    canAny: (permissions: readonly Permission[]) => permissions.some(can),
    canAll: (permissions: readonly Permission[]) => permissions.every(can),
  };
}

type CapabilityDenialCode =
  ApprovalDenial | RecordDenial | FileDenial | GrantDenial | TimesheetDenial;

const reasons: Record<CapabilityDenialCode, string> = {
  [RecordDenial.record_deleted]: 'This record has been deleted.',
  [TimesheetDenial.timesheet_edit_forbidden]: 'You cannot edit this timesheet.',
  [ApprovalDenial.organization_default_requires_global_approvals_manage]:
    'Changing organization defaults requires organization-wide access.',
  [ApprovalDenial.approval_configuration_outside_management_scope]:
    'This rule is outside your management access.',
  [ApprovalDenial.invalid_employee]: 'This employee is no longer available.',
  [ApprovalDenial.invalid_department]: 'This department is no longer available.',
  [RecordDenial.record_not_deleted]: 'This record is already active.',
  [RecordDenial.management_permission_required]:
    'You do not have permission to change this record.',
  [RecordDenial.outside_management_scope]: 'This record is outside your management access.',
  [RecordDenial.session_overlap]: 'Restoring this session would overlap another session.',
  [RecordDenial.leave_encashment_in_progress]:
    'An open leave encashment is linked to this balance.',
  [RecordDenial.statutory_leave_balance]: 'Statutory entitlement remains on this balance.',
  [RecordDenial.balance_already_exists]:
    'An active balance already exists for this employee and leave type.',

  [FileDenial.employees_manage_required]: 'You cannot review employee documents.',
  [FileDenial.file_outside_mutation_scope]: 'This document is outside your editing access.',
  [FileDenial.file_purpose_not_verifiable]: 'This document does not require verification.',
  [FileDenial.file_already_verified]: 'This document is already verified.',
  [FileDenial.file_already_rejected]: 'This document is already rejected.',
  [FileDenial.file_delete_forbidden]: 'You cannot delete this document.',
  [FileDenial.file_already_processed]: 'This document has already been processed.',
  [FileDenial.processed_reimbursement_proof]: 'This proof belongs to a processed reimbursement.',
  [FileDenial.processed_leave_proof]: 'This proof belongs to a processed leave request.',
  [FileDenial.submitted_tax_proof]: 'This proof belongs to a submitted tax declaration.',
  [GrantDenial.role_assignments_manage_required]: 'You cannot manage role assignments.',
  [GrantDenial.delegated_self_edit_forbidden]: 'You cannot change your own role assignments.',
  [GrantDenial.employee_outside_management_scope]:
    'This employee is outside your management access.',
  [GrantDenial.global_grant_requires_global_roles_manage]:
    'Changing organization-wide grants requires global role management.',
  [GrantDenial.direct_reports_grant_requires_global_roles_manage]:
    'Changing direct-report grants requires global role management.',
  [GrantDenial.role_not_scoped_assignable]:
    'This role cannot be assigned within a branch or department.',
  [GrantDenial.grant_outside_management_scope]: 'This grant is outside your management access.',
  [GrantDenial.role_permissions_outside_management_scope]:
    'This role grants access beyond your authority.',
  [GrantDenial.last_global_admin]: 'The last organization-wide administrator must keep this grant.',
  [GrantDenial.grant_unavailable]: 'This grant is no longer available.',
};

function isCapabilityDenialCode(reason: string): reason is CapabilityDenialCode {
  return Object.hasOwn(reasons, reason);
}

export function capability(value: boolean | undefined, reason?: string | null): AccessDecision {
  return value === true
    ? allowed
    : value === false
      ? denied(
          reason
            ? isCapabilityDenialCode(reason)
              ? reasons[reason]
              : 'You cannot perform this action.'
            : undefined,
        )
      : unknown();
}

export function allAccess(decisions: AccessDecision[]): AccessDecision {
  if (!decisions.length) return denied('Select at least one record.');
  const blocked = decisions.filter((decision) => !decision.allowed).length;
  return blocked
    ? denied(
        `${blocked} selected record${blocked === 1 ? '' : 's'} cannot be included in this action.`,
      )
    : allowed;
}

export function roleAssignmentAccess(
  permissions: Pick<ReturnType<typeof createPermissions>, 'check' | 'scopeFor'>,
  employee: Parameters<typeof employeeTarget>[0] & { id?: string },
  actorId?: string | null,
): AccessDecision {
  if (permissions.scopeFor('roles.manage')?.isGlobal)
    return permissions.check('roles.manage', { global: true });
  if (actorId && employee.id === actorId)
    return denied('You cannot change your own role assignments.');
  return permissions.check('role_assignments.manage', employeeTarget(employee, actorId));
}

export function employeeTarget(
  employee: {
    branchId?: string | null;
    departmentId?: string | null;
    supervisors?: { employeeId?: string }[];
  },
  actorId?: string | null,
): AccessTarget {
  return {
    branchId: employee.branchId,
    departmentId: employee.departmentId,
    isDirectReport:
      employee.supervisors === undefined
        ? undefined
        : Boolean(
            actorId && employee.supervisors.some((supervisor) => supervisor.employeeId === actorId),
          ),
  };
}
