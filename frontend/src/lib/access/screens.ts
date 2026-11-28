import type { Permission } from '@/constants/permissions';
import type { SeyalFeaturesIdentityProfileMeResponse as Profile } from '@/api/models';
import { createPermissions } from './permissions';

export interface ScreenPolicy {
  any?: readonly Permission[];
  employee?: boolean;
  global?: readonly Permission[];
}
export const SCREEN_POLICIES = {
  '/dashboard': {},
  '/upgrade': {},
  '/organization': {},
  '/attendance': { employee: true },
  '/leaves': { employee: true },
  '/my-profile': {},
  '/my-access': {},
  '/my-notifications': {},
  '/employees': { any: ['employees.read'] },
  '/employees/invitations': { any: ['employees.read', 'employees.manage'] },
  '/employees/separations': { any: ['employees.read'] },
  '/employees/documents': { any: ['employees.read'] },
  '/candidate-onboarding': { any: ['employees.manage', 'notification_templates.manage'] },
  '/organization/branches': {
    any: [
      'organization.manage',
      'employees.read',
      'employees.manage',
      'attendance.manage',
      'payroll.read',
    ],
  },
  '/organization/departments': { any: ['employees.read', 'departments.manage'] },
  '/organization/designations': { any: ['employees.read', 'designations.manage'] },
  '/approvals': { employee: true },
  '/approvals/rules': { any: ['approvals.manage'] },
  '/attendance/me': { employee: true },
  '/attendance/regularizations': { employee: true },
  '/attendance/my-productivity': { employee: true },
  '/attendance/team': { employee: true, any: ['attendance.read'] },
  '/attendance/timesheets': { employee: true, any: ['attendance.read'] },
  '/attendance/backfill': { any: ['attendance.manage'] },
  '/attendance/sessions': { employee: true, any: ['attendance.read'] },
  '/attendance/wfh-balances': { employee: true, any: ['attendance.read'] },
  '/attendance/policies': {
    any: ['attendance.read', 'attendance.manage', 'public_holidays.manage'],
  },
  '/attendance/productivity': { employee: true, any: ['attendance.read'] },
  '/leaves/my-leaves': { employee: true },
  '/leaves/admin/balances': { employee: true, any: ['leaves.read'] },
  '/leaves/admin/transactions': { employee: true, any: ['leaves.read'] },
  '/leaves/admin/earned-review': { any: ['leaves.manage'] },
  '/leaves/admin/policies': { any: ['leaves.read'] },
  '/resignations/policies': { any: ['resignations.manage'] },
  '/reimbursements': { employee: true },
  '/announcements': { employee: true },
  '/announcements/publisher': { any: ['announcements.manage'] },
  '/payroll': { any: ['payroll.read'] },
  '/payroll-adjustments': { employee: true, any: ['payroll.read', 'payroll.manage'] },
  '/pay-schedules': { any: ['payroll.read', 'payroll.manage'] },
  '/my-salary': { employee: true },
  '/my-payslips': { employee: true },
  '/fbp': { employee: true },
  '/fbp/review': { employee: true, any: ['payroll.read', 'payroll.approve'] },
  '/tax-declarations': { employee: true },
  '/tax-declarations/review': { employee: true, any: ['payroll.read', 'tax_declarations.approve'] },
  '/salaries': { employee: true, any: ['payroll.read'] },
  '/salary-revisions': { any: ['payroll.read', 'payroll.manage', 'payroll.approve'] },
  '/pay-deductions': {
    employee: true,
    any: ['pay_deductions.manage', 'attendance.read', 'payroll.read'],
  },
  '/components': { any: ['payroll.read'] },
  '/statutory': { any: ['payroll.read', 'payroll.manage'] },
  '/roles': { global: ['roles.manage'] },
  '/settings': { any: ['organization.manage'] },
  '/settings/notification-templates': { any: ['notification_templates.manage'] },
  '/settings/audit-logs': { any: ['audit_logs.read'] },
} as const satisfies Record<string, ScreenPolicy>;

export function screenPolicy(pathname: string): ScreenPolicy | undefined {
  const path = pathname.split('?')[0].replace(/\/$/, '') || '/';
  const key = Object.keys(SCREEN_POLICIES)
    .sort((a, b) => b.length - a.length)
    .find((candidate) => path === candidate || path.startsWith(`${candidate}/`));
  return key ? SCREEN_POLICIES[key as keyof typeof SCREEN_POLICIES] : undefined;
}

export function canAccessScreen(pathname: string, profile?: Profile): boolean {
  if (!profile) return false;
  const policy = screenPolicy(pathname);
  if (!policy) return false;
  const permissions = createPermissions(profile);
  return (
    (!policy.employee || Boolean(profile.employeeId)) &&
    (!policy.any || permissions.canAny(policy.any)) &&
    (!policy.global ||
      policy.global.every((permission) => permissions.check(permission, { global: true }).allowed))
  );
}
