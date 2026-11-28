import type { SeyalFeaturesCoreHRInvitationsOnboardingRoleOption as Role } from '@/api/models';

export type Scope = 'Global' | 'Branch' | 'Department' | 'DirectReports';
export interface Grant {
  id: string;
  roleId: string;
  scope: Scope;
  branchId: string;
  departmentId: string;
}

export function roleScopes(role?: Role) {
  return [
    { value: 'Global' as const, label: 'Entire organization', disabled: !role?.canAssignGlobal },
    {
      value: 'Branch' as const,
      label: 'One branch',
      disabled: role?.name === 'Admin' || !role?.canAssignBranch,
    },
    {
      value: 'Department' as const,
      label: 'One department',
      disabled: role?.name === 'Admin' || !role?.canAssignDepartment,
    },
    {
      value: 'DirectReports' as const,
      label: 'Direct reports',
      disabled: role?.name === 'Admin' || !role?.canAssignDirectReports,
    },
  ];
}

export function canGrant(grant: Grant, role?: Role) {
  return (
    role?.id === grant.roleId &&
    !roleScopes(role).find((scope) => scope.value === grant.scope)?.disabled &&
    (!(grant.scope === 'Branch' || grant.scope === 'Department') || Boolean(grant.branchId)) &&
    (grant.scope !== 'Department' || Boolean(grant.departmentId))
  );
}

export function toRoleAssignment(grant: Grant) {
  return {
    roleId: grant.roleId,
    branchId: grant.scope === 'Branch' || grant.scope === 'Department' ? grant.branchId : null,
    departmentId: grant.scope === 'Department' ? grant.departmentId : null,
    directReportsOnly: grant.scope === 'DirectReports',
  };
}
