import React, { useEffect } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { useAppStore } from '@/store';
import {
  LayoutDashboard,
  Users,
  Network,
  CalendarCheck2,
  CalendarOff,
  UserMinus,
  Wallet,
  ReceiptDollar,
  FileEdit,
  Gift,
  BanknoteStack,
  Coins,
  CashExchange,
  Calculator,
  MinusIcon,
  BankBuilding,
  Layers,
  Megaphone,
  ShieldCheck,
  SlidersHorizontal,
  LogOut,
  PanelLeftClose,
  PanelLeftOpen,
  ChevronDown,
} from '@/components/ui/icons';
import { usePermissions } from '@/hooks/usePermissions';
import { canAccessScreen } from '@/lib/access/screens';

export interface NavChildItem {
  id: string;
  label: string;
  path: string;
}

export interface NavItem {
  id: string;
  label: string;
  icon: React.ElementType;
  path?: string;
  badge?: string | number;
  children?: NavChildItem[];
}

export interface NavSection {
  groupTitle?: string;
  items: NavItem[];
}

export const NAV_SECTIONS: NavSection[] = [
  {
    items: [
      { id: 'dashboard', label: 'Dashboard', icon: LayoutDashboard, path: '/dashboard' },
      { id: 'announcements', label: 'Announcements', icon: Megaphone, path: '/announcements' },
    ],
  },
  {
    groupTitle: 'People',
    items: [
      {
        id: 'employees',
        label: 'Employees',
        icon: Users,
        path: '/employees',
        children: [
          {
            id: 'roster',
            label: 'Directory',
            path: '/employees',
          },
          {
            id: 'candidate-onboarding',
            label: 'Candidates',
            path: '/candidate-onboarding',
          },
          {
            id: 'invitations',
            label: 'Onboarding',
            path: '/employees/invitations',
          },
          {
            id: 'separations',
            label: 'Separations',
            path: '/employees/separations',
          },
          {
            id: 'documents',
            label: 'Documents',
            path: '/employees/documents',
          },
        ],
      },
      {
        id: 'resignations',
        label: 'Resignations',
        icon: UserMinus,
        path: '/resignations/policies',
        children: [
          {
            id: 'resignation-policies',
            label: 'Notice Policies',
            path: '/resignations/policies',
          },
        ],
      },
      {
        id: 'organization',
        label: 'Organization',
        icon: Network,
        path: '/organization/branches',
        children: [
          {
            id: 'branches',
            label: 'Branches',
            path: '/organization/branches',
          },
          {
            id: 'departments',
            label: 'Departments',
            path: '/organization/departments',
          },
          {
            id: 'designations',
            label: 'Designations',
            path: '/organization/designations',
          },
        ],
      },
    ],
  },
  {
    groupTitle: 'Workforce',
    items: [
      {
        id: 'approvals',
        label: 'Approval Center',
        icon: ShieldCheck,
        path: '/approvals',
        children: [
          { id: 'approvals-inbox', label: 'Inbox', path: '/approvals' },
          {
            id: 'approvals-rules',
            label: 'Approval Rules',
            path: '/approvals/rules',
          },
        ],
      },
      {
        id: 'attendance',
        label: 'Attendance & Shifts',
        icon: CalendarCheck2,
        path: '/attendance/me',
        children: [
          { id: 'attendance-me', label: 'My Attendance', path: '/attendance/me' },
          {
            id: 'attendance-regularizations',
            label: 'My Punch Requests',
            path: '/attendance/regularizations',
          },
          {
            id: 'attendance-my-productivity',
            label: 'My Productivity',
            path: '/attendance/my-productivity',
          },
          {
            id: 'attendance-team',
            label: 'Team Monitor',
            path: '/attendance/team',
          },
          {
            id: 'attendance-timesheets',
            label: 'Timesheets',
            path: '/attendance/timesheets',
          },
          {
            id: 'attendance-sessions',
            label: 'Punch Sessions',
            path: '/attendance/sessions',
          },
          {
            id: 'attendance-policies',
            label: 'Policies & Shifts',
            path: '/attendance/policies',
          },
          {
            id: 'attendance-wfh-balances',
            label: 'WFH Balances',
            path: '/attendance/wfh-balances',
          },
          {
            id: 'attendance-productivity',
            label: 'Productivity',
            path: '/attendance/productivity',
          },
        ],
      },
      {
        id: 'leaves',
        label: 'Time Off & Leaves',
        icon: CalendarOff,
        path: '/leaves/my-leaves',
        children: [
          { id: 'leaves-me', label: 'My Leaves', path: '/leaves/my-leaves' },
          {
            id: 'leaves-balances',
            label: 'Balances',
            path: '/leaves/admin/balances',
          },
          {
            id: 'leaves-transactions',
            label: 'Leave Ledger',
            path: '/leaves/admin/transactions',
          },
          {
            id: 'leaves-policies',
            label: 'Policies',
            path: '/leaves/admin/policies',
          },
          {
            id: 'leaves-earned-review',
            label: 'Earned Leave Review',
            path: '/leaves/admin/earned-review',
          },
        ],
      },
    ],
  },
  {
    groupTitle: 'Finance',
    items: [
      { id: 'my-salary', label: 'My Salary', icon: Wallet, path: '/my-salary' },
      { id: 'my-payslips', label: 'My Payslips', icon: ReceiptDollar, path: '/my-payslips' },
      {
        id: 'tax-declarations',
        label: 'Tax Declarations',
        icon: FileEdit,
        children: [
          { id: 'my-tax-declarations', label: 'My Declarations', path: '/tax-declarations' },
          {
            id: 'review-tax-declarations',
            label: 'Review Declarations',
            path: '/tax-declarations/review',
          },
        ],
      },
      {
        id: 'fbp',
        label: 'Flexible Benefit Plan',
        icon: Gift,
        children: [
          { id: 'my-fbp', label: 'My Declarations', path: '/fbp' },
          { id: 'review-fbp', label: 'Review Declarations', path: '/fbp/review' },
        ],
      },
      { id: 'salaries', label: 'Salaries', icon: BanknoteStack, path: '/salaries' },
      {
        id: 'salary-revisions',
        label: 'Salary Revisions',
        icon: Coins,
        path: '/salary-revisions',
      },
      {
        id: 'reimbursements',
        label: 'Reimbursements',
        icon: CashExchange,
        children: [
          { id: 'my-claims', label: 'My Claims', path: '/reimbursements' },
          { id: 'team-claims', label: 'Team Claims', path: '/reimbursements/team' },
        ],
      },
      {
        id: 'payroll',
        label: 'Payroll & Comp',
        icon: Calculator,
        path: '/payroll',
      },
      { id: 'pay-schedules', label: 'Pay Schedules', icon: CalendarCheck2, path: '/pay-schedules' },
      { id: 'pay-deductions', label: 'Pay Deductions', icon: MinusIcon, path: '/pay-deductions' },
      {
        id: 'payroll-adjustments',
        label: 'Payroll Adjustments',
        icon: SlidersHorizontal,
        path: '/payroll-adjustments',
      },
      {
        id: 'components',
        label: 'Components',
        icon: Layers,
        children: [
          { id: 'components-earnings', label: 'Earnings', path: '/components/earnings' },
          { id: 'components-deductions', label: 'Deductions', path: '/components/deductions' },
          { id: 'components-benefits', label: 'Benefits', path: '/components/benefits' },
          {
            id: 'components-reimbursements',
            label: 'Reimbursements',
            path: '/components/reimbursements',
          },
        ],
      },
      {
        id: 'statutory',
        label: 'Statutory Settings',
        icon: BankBuilding,
        children: [
          { id: 'statutory-epf', label: 'EPF', path: '/statutory/epf' },
          { id: 'statutory-esi', label: 'ESI', path: '/statutory/esi' },
          { id: 'statutory-pt', label: 'Professional Tax', path: '/statutory/professional-tax' },
          { id: 'statutory-lwf', label: 'Labour Welfare Fund', path: '/statutory/lwf' },
          { id: 'statutory-tax-details', label: 'Tax Details', path: '/statutory/tax-details' },
        ],
      },
    ],
  },
  {
    groupTitle: 'Workspace',
    items: [
      {
        id: 'roles',
        label: 'Roles & Permissions',
        icon: ShieldCheck,
        path: '/roles',
      },
      {
        id: 'settings',
        label: 'Settings',
        icon: SlidersHorizontal,
        path: '/settings',
        children: [
          {
            id: 'workspace-settings',
            label: 'Workspace',
            path: '/settings',
          },
          {
            id: 'notification-templates',
            label: 'Notification templates',
            path: '/settings/notification-templates',
          },
          {
            id: 'audit-logs',
            label: 'Audit logs',
            path: '/settings/audit-logs',
          },
        ],
      },
    ],
  },
];

export function getActiveNavFromPath(pathname: string): string {
  if (pathname.startsWith('/my-salary')) return 'my-salary';
  if (pathname.startsWith('/my-payslips')) return 'my-payslips';
  if (pathname.startsWith('/fbp')) return 'fbp';
  if (pathname.startsWith('/tax-declarations')) return 'tax-declarations';
  if (pathname.startsWith('/salaries')) return 'salaries';
  if (pathname.startsWith('/salary-revisions')) return 'salary-revisions';
  if (pathname.startsWith('/approvals')) return 'approvals';
  if (pathname.startsWith('/reimbursements')) return 'reimbursements';
  if (pathname.startsWith('/employees') || pathname.startsWith('/candidate-onboarding'))
    return 'employees';
  if (pathname.startsWith('/resignations')) return 'resignations';
  if (pathname.startsWith('/organization')) return 'organization';
  if (pathname.startsWith('/attendance')) return 'attendance';
  if (pathname.startsWith('/leaves')) return 'leaves';
  if (pathname.startsWith('/payroll-adjustments')) return 'payroll-adjustments';
  if (pathname.startsWith('/payroll')) return 'payroll';
  if (pathname.startsWith('/pay-schedules')) return 'pay-schedules';
  if (pathname.startsWith('/pay-deductions')) return 'pay-deductions';
  if (pathname.startsWith('/components')) return 'components';
  if (pathname.startsWith('/statutory')) return 'statutory';
  if (pathname.startsWith('/announcements')) return 'announcements';
  if (pathname.startsWith('/roles')) return 'roles';
  if (pathname.startsWith('/settings')) return 'settings';
  return 'dashboard';
}

function getActiveChildId(children: NavChildItem[], pathname: string): string | null {
  return (
    children
      .filter((child) => pathname === child.path || pathname.startsWith(`${child.path}/`))
      .sort((left, right) => right.path.length - left.path.length)[0]?.id ?? null
  );
}

export interface SidebarProps {
  activeNav?: string;
  onNavSelect?: (navId: string) => void;
  onSignOutRequest: () => void;
  organizationName?: string;
}

export const Sidebar: React.FC<SidebarProps> = ({
  activeNav: activeNavProp,
  onNavSelect,
  onSignOutRequest,
  organizationName,
}) => {
  const location = useLocation();
  const navigate = useNavigate();

  const currentNav = activeNavProp ?? getActiveNavFromPath(location.pathname);
  const { profile } = usePermissions();

  const isCollapsed = useAppStore((s) => s.isSidebarCollapsed);
  const toggleCollapse = useAppStore((s) => s.toggleSidebar);
  const expandedSections = useAppStore((s) => s.expandedSidebarSections);
  const toggleSidebarSection = useAppStore((s) => s.toggleSidebarSection);
  const setSidebarSectionExpanded = useAppStore((s) => s.setSidebarSectionExpanded);

  // Automatically expand the section matching current path
  useEffect(() => {
    if (location.pathname.startsWith('/approvals')) {
      setSidebarSectionExpanded('approvals', true);
    } else if (location.pathname.startsWith('/reimbursements')) {
      setSidebarSectionExpanded('reimbursements', true);
    } else if (location.pathname.startsWith('/fbp')) {
      setSidebarSectionExpanded('fbp', true);
    } else if (location.pathname.startsWith('/tax-declarations')) {
      setSidebarSectionExpanded('tax-declarations', true);
    } else if (
      location.pathname.startsWith('/employees') ||
      location.pathname.startsWith('/candidate-onboarding')
    ) {
      setSidebarSectionExpanded('employees', true);
    } else if (location.pathname.startsWith('/resignations')) {
      setSidebarSectionExpanded('resignations', true);
    } else if (location.pathname.startsWith('/organization')) {
      setSidebarSectionExpanded('organization', true);
    } else if (location.pathname.startsWith('/attendance')) {
      setSidebarSectionExpanded('attendance', true);
    } else if (location.pathname.startsWith('/leaves')) {
      setSidebarSectionExpanded('leaves', true);
    } else if (location.pathname.startsWith('/components')) {
      setSidebarSectionExpanded('components', true);
    } else if (location.pathname.startsWith('/statutory')) {
      setSidebarSectionExpanded('statutory', true);
    } else if (location.pathname.startsWith('/settings')) {
      setSidebarSectionExpanded('settings', true);
    }
  }, [location.pathname, setSidebarSectionExpanded]);

  const toggleSubMenu = (id: string, e?: React.MouseEvent) => {
    e?.stopPropagation();
    toggleSidebarSection(id);
  };

  const visibleSections = NAV_SECTIONS.map((section) => ({
    ...section,
    items: section.items
      .map((item) => ({
        ...item,
        children: item.children?.filter((child) => canAccessScreen(child.path, profile)),
      }))
      .filter((item) =>
        item.children
          ? item.children.length > 0
          : Boolean(item.path && canAccessScreen(item.path, profile)),
      ),
  })).filter((section) => section.items.length > 0);

  const handleNavClick = (item: NavItem) => {
    const targetPath = item.children?.[0]?.path || item.path || '/dashboard';
    const restoreSection = item.id === 'employees' && canAccessScreen('/employees', profile);
    navigate(
      item.id === 'organization' ? '/organization' : restoreSection ? '/employees' : targetPath,
    );
    onNavSelect?.(item.id);
    if (item.children) {
      setSidebarSectionExpanded(item.id, true);
    }
  };

  return (
    <aside
      className={`relative z-30 flex h-screen max-h-screen shrink-0 flex-col items-center justify-between overflow-hidden border-r border-border bg-primary-foreground px-2.5 py-4 text-foreground shadow-[4px_0_24px_rgba(0,0,0,0.08)] transition-all duration-300 ease-in-out select-none md:py-6 dark:shadow-[4px_0_24px_rgba(0,0,0,0.4)] ${
        isCollapsed ? 'w-20' : 'w-64'
      }`}
    >
      {/* Top Header & Grouped Navigation Container */}
      <div className="sidebar-scrollbar flex min-h-0 w-full flex-1 flex-col items-center gap-5 overflow-x-hidden overflow-y-auto">
        {/* Brand Header Area */}
        {isCollapsed ? (
          /* Collapsed Mode: Clean vertical stack of seyal_icon.svg and Expand Toggle */
          <div className="flex w-full shrink-0 flex-col items-center gap-2.5">
            <button
              type="button"
              onClick={() => {
                navigate('/dashboard');
                onNavSelect?.('dashboard');
              }}
              title="Seyal HRMS"
              className="flex size-10 cursor-pointer items-center justify-center rounded-xl"
            >
              <img src="/seyal_icon.svg" alt="Seyal" className="size-8 object-contain" />
            </button>

            <button
              type="button"
              onClick={toggleCollapse}
              title="Expand Sidebar"
              className="cursor-pointer rounded-xl p-2 text-muted-foreground transition-colors hover:bg-muted hover:text-foreground"
            >
              <PanelLeftOpen className="size-4" />
            </button>
          </div>
        ) : (
          /* Expanded Mode: seyal_primary_logo.svg and Collapse Toggle */
          <div className="flex w-full shrink-0 items-center justify-between px-2">
            <button
              type="button"
              onClick={() => {
                navigate('/dashboard');
                onNavSelect?.('dashboard');
              }}
              title="Seyal HRMS"
              className="group flex min-w-0 cursor-pointer flex-col items-start gap-1 overflow-hidden text-left"
            >
              <img
                src="/seyal_primary_logo.svg"
                alt="Seyal HRMS"
                className="h-8 w-auto max-w-[130px] shrink-0 object-contain"
              />
              {organizationName && (
                <span className="max-w-[120px] truncate text-[10px] font-medium tracking-tight text-muted-foreground">
                  {organizationName}
                </span>
              )}
            </button>

            <button
              type="button"
              onClick={toggleCollapse}
              title="Collapse Sidebar"
              className="shrink-0 cursor-pointer rounded-xl p-1.5 text-muted-foreground transition-colors hover:bg-muted hover:text-foreground"
            >
              <PanelLeftClose className="size-4" />
            </button>
          </div>
        )}

        {/* Categorized Nav Groups */}
        <div className="flex w-full flex-col items-center gap-3.5">
          {visibleSections.map((section, sIdx) => (
            <div
              key={section.groupTitle || `sec-${sIdx}`}
              className="flex w-full min-w-0 flex-col items-center gap-1.5"
            >
              {/* Group Title Header */}
              {section.groupTitle && (
                <div
                  className={`flex w-full items-center px-2 pt-1 ${
                    isCollapsed ? 'justify-center' : 'justify-start'
                  }`}
                >
                  {!isCollapsed && (
                    <span className="truncate text-[10px] font-semibold tracking-wider text-muted-foreground/70 uppercase">
                      {section.groupTitle}
                    </span>
                  )}
                </div>
              )}

              {/* Navigation Items */}
              {section.items.map((item) => {
                const IconComponent = item.icon;
                const isActive = currentNav === item.id;
                const hasChildren = Boolean(item.children && item.children.length > 0);
                const isExpanded = Boolean(expandedSections[item.id]);

                const itemTitle = item.label;

                if (isCollapsed) {
                  return (
                    <div key={item.id} className="group relative flex items-center justify-center">
                      <button
                        type="button"
                        onClick={() => handleNavClick(item)}
                        title={itemTitle}
                        className={`relative flex size-11 cursor-pointer items-center justify-center overflow-hidden rounded-2xl p-2.5 transition-all duration-200 md:p-3 ${
                          isActive
                            ? 'bg-primary font-semibold text-primary-foreground shadow-xs'
                            : 'text-muted-foreground hover:bg-muted hover:text-foreground'
                        }`}
                      >
                        <IconComponent className="size-5 shrink-0" />

                        {item.badge && (
                          <span className="absolute top-1.5 right-1.5 size-2 rounded-full bg-accent ring-2 ring-background" />
                        )}
                      </button>

                      {/* Floating Flyout Menu on Hover in Collapsed Mode */}
                      <div className="pointer-events-auto absolute left-full z-50 ml-2.5 hidden min-w-40 animate-in flex-col rounded-xl border border-border bg-popover px-2 py-2 text-popover-foreground shadow-xl duration-150 fade-in slide-in-from-left-2 group-hover:flex">
                        <div className="mb-1 border-b border-border/50 px-2 py-1 text-xs font-bold text-foreground">
                          {item.label}
                        </div>
                        {hasChildren ? (
                          <div className="flex flex-col gap-0.5">
                            {item.children!.map((child) => {
                              const isChildActive =
                                getActiveChildId(item.children!, location.pathname) === child.id;
                              return (
                                <button
                                  key={child.id}
                                  type="button"
                                  onClick={() => {
                                    navigate(
                                      child.path === '/employees'
                                        ? '/employees?directory=1'
                                        : child.path,
                                    );
                                    onNavSelect?.(item.id);
                                  }}
                                  className={`cursor-pointer rounded-lg px-2 py-1.5 text-left text-xs transition-colors ${
                                    isChildActive
                                      ? 'bg-primary font-semibold text-primary-foreground'
                                      : 'text-muted-foreground hover:bg-muted hover:text-foreground'
                                  }`}
                                >
                                  {child.label}
                                </button>
                              );
                            })}
                          </div>
                        ) : (
                          <button
                            type="button"
                            onClick={() => handleNavClick(item)}
                            className="cursor-pointer px-2 py-1 text-left text-xs text-muted-foreground hover:text-foreground"
                          >
                            Open {item.label}
                          </button>
                        )}
                      </div>
                    </div>
                  );
                }

                // Expanded mode
                return (
                  <div key={item.id} className="flex w-full flex-col items-center">
                    <div
                      className={`group relative flex w-full cursor-pointer items-center justify-between gap-2 rounded-2xl px-3 py-2.5 transition-all duration-200 ${
                        isActive
                          ? 'bg-primary font-semibold text-primary-foreground shadow-xs'
                          : 'text-muted-foreground hover:bg-muted hover:text-foreground'
                      }`}
                      onClick={() => handleNavClick(item)}
                      title={itemTitle}
                      role="button"
                    >
                      <div className="flex min-w-0 items-center gap-3 overflow-hidden">
                        <IconComponent className="size-5 shrink-0" />
                        <span className="truncate text-left text-xs">{item.label}</span>
                      </div>

                      <div className="flex shrink-0 items-center gap-1.5">
                        {item.badge && (
                          <span className="size-2 shrink-0 rounded-full bg-accent ring-2 ring-background" />
                        )}
                        {hasChildren && (
                          <button
                            type="button"
                            onClick={(e) => toggleSubMenu(item.id, e)}
                            className={`cursor-pointer rounded-lg p-1 transition-transform duration-200 hover:bg-foreground/10 ${
                              isExpanded ? 'rotate-180' : ''
                            }`}
                            title={isExpanded ? 'Collapse' : 'Expand'}
                          >
                            <ChevronDown className="h-3.5 w-3.5" />
                          </button>
                        )}
                      </div>
                    </div>

                    {/* Collapsible Sub-Menu for Children */}
                    {hasChildren && isExpanded && (
                      <div className="relative flex w-full animate-in flex-col gap-0.5 py-1 pr-1 pl-12 duration-150 fade-in slide-in-from-top-1 before:absolute before:top-2 before:bottom-4 before:left-6 before:w-px before:bg-border">
                        {item.children!.map((child) => {
                          const isChildActive =
                            getActiveChildId(item.children!, location.pathname) === child.id;
                          return (
                            <button
                              key={child.id}
                              type="button"
                              onClick={() => {
                                navigate(
                                  child.path === '/employees'
                                    ? '/employees?directory=1'
                                    : child.path,
                                );
                                onNavSelect?.(item.id);
                              }}
                              className={`relative flex w-full cursor-pointer items-center justify-between rounded-xl px-3 py-1.5 text-left text-xs transition-colors before:absolute before:top-1/2 before:-left-6 before:w-6 before:border-t before:border-border ${
                                isChildActive
                                  ? 'bg-primary-soft font-bold text-primary'
                                  : 'text-muted-foreground hover:bg-muted/60 hover:text-foreground'
                              }`}
                            >
                              <span>{child.label}</span>
                            </button>
                          );
                        })}
                      </div>
                    )}
                  </div>
                );
              })}
            </div>
          ))}
        </div>
      </div>

      {/* Bottom Sign Out Trigger */}
      <div className="flex w-full shrink-0 justify-center pt-2 md:pt-4">
        <button
          type="button"
          onClick={onSignOutRequest}
          title="Sign Out of Session"
          className={`flex cursor-pointer items-center overflow-hidden rounded-2xl text-muted-foreground transition-colors hover:bg-destructive-soft hover:text-destructive ${
            isCollapsed
              ? 'size-11 justify-center p-2.5 md:p-3'
              : 'w-full justify-start gap-3 px-3 py-2.5'
          }`}
        >
          <LogOut className="size-5 shrink-0" />
          {!isCollapsed && <span className="truncate text-xs font-semibold">Sign Out</span>}
        </button>
      </div>
    </aside>
  );
};
