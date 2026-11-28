import {
  Fragment,
  Suspense,
  lazy,
  useEffect,
  useLayoutEffect,
  useState,
  type ReactNode,
} from 'react';
import {
  createBrowserRouter,
  createRoutesFromElements,
  matchRoutes,
  RouterProvider,
  Outlet,
  Route,
  Navigate,
  useSearchParams,
} from 'react-router-dom';
import { ClerkProvider, useAuth } from '@clerk/react';
import { isAxiosError } from 'axios';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { clearConcurrencyTokens, setClerkTokenGetter } from './api/axios-client';
import { removeLocalBrowserPushSubscription } from '@/lib/browserPush';
import { EmployeeIndex } from './components/employees/EmployeeIndex';
import { ProtectedRoute } from './components/auth/ProtectedRoute';
import { Toaster } from './components/ui/toast';
import { TooltipProvider } from './components/ui/tooltip';
import { ErrorBoundary } from './components/common/ErrorBoundary';

const OrganizationLayout = lazy(() =>
  import('./components/organization/OrganizationLayout').then((m) => ({
    default: m.OrganizationLayout,
  })),
);
const DashboardLayout = lazy(() =>
  import('./components/layout/DashboardLayout').then((m) => ({ default: m.DashboardLayout })),
);
const EmployeeDirectoryLayout = lazy(() =>
  import('./components/employees/EmployeeDirectoryLayout').then((m) => ({
    default: m.EmployeeDirectoryLayout,
  })),
);
const LeavesLayout = lazy(() =>
  import('./components/leaves/LeavesLayout').then((m) => ({ default: m.LeavesLayout })),
);
const AttendanceLayout = lazy(() =>
  import('./components/attendance/AttendanceLayout').then((m) => ({
    default: m.AttendanceLayout,
  })),
);
const AnnouncementsLayout = lazy(() =>
  import('./components/announcements/AnnouncementsLayout').then((m) => ({
    default: m.AnnouncementsLayout,
  })),
);

const ApprovalInboxPage = lazy(() =>
  import('./components/approvals/ApprovalInboxPage').then((m) => ({
    default: m.ApprovalInboxPage,
  })),
);
const NotFoundPage = lazy(() =>
  import('./components/common/NotFoundPage').then((m) => ({ default: m.NotFoundPage })),
);
const PreOnboardingPage = lazy(() =>
  import('./components/pre-onboarding/PreOnboardingPage').then((m) => ({
    default: m.PreOnboardingPage,
  })),
);
const CustomSignInPage = lazy(() =>
  import('./pages/auth/CustomSignInPage').then((m) => ({ default: m.CustomSignInPage })),
);
const CustomSignUpPage = lazy(() =>
  import('./pages/auth/CustomSignUpPage').then((m) => ({ default: m.CustomSignUpPage })),
);
const SSOCallbackPage = lazy(() =>
  import('./pages/auth/SSOCallbackPage').then((m) => ({ default: m.SSOCallbackPage })),
);
const CandidatePortalPage = lazy(() =>
  import('./pages/onboarding/CandidatePortalPage').then((m) => ({
    default: m.CandidatePortalPage,
  })),
);
const OrganizationRedirect = lazy(() =>
  import('./components/organization/OrganizationRedirect').then((m) => ({
    default: m.OrganizationRedirect,
  })),
);
const DashboardOverview = lazy(() =>
  import('./components/dashboard/DashboardOverview').then((m) => ({
    default: m.DashboardOverview,
  })),
);
const EmployeeRosterTab = lazy(() =>
  import('./components/employees/EmployeeRosterTab').then((m) => ({
    default: m.EmployeeRosterTab,
  })),
);
const EmployeeInvitationsTab = lazy(() =>
  import('./components/employees/EmployeeInvitationsTab').then((m) => ({
    default: m.EmployeeInvitationsTab,
  })),
);
const EmployeeSeparationsTab = lazy(() =>
  import('./components/employees/EmployeeSeparationsTab').then((m) => ({
    default: m.EmployeeSeparationsTab,
  })),
);
const EmployeeDocumentsTab = lazy(() =>
  import('./components/documents/EmployeeDocumentsTab').then((m) => ({
    default: m.EmployeeDocumentsTab,
  })),
);
const ResignationPoliciesView = lazy(() =>
  import('./components/resignations/ResignationPoliciesView').then((m) => ({
    default: m.ResignationPoliciesView,
  })),
);
const BranchesTab = lazy(() =>
  import('./components/organization/branches/BranchesTab').then((m) => ({
    default: m.BranchesTab,
  })),
);
const DepartmentsTab = lazy(() =>
  import('./components/organization/departments/DepartmentsTab').then((m) => ({
    default: m.DepartmentsTab,
  })),
);
const DesignationsTab = lazy(() =>
  import('./components/organization/designations/DesignationsTab').then((m) => ({
    default: m.DesignationsTab,
  })),
);
const MyLeavesView = lazy(() =>
  import('./components/leaves/MyLeavesView').then((m) => ({ default: m.MyLeavesView })),
);
const LeaveBalancesView = lazy(() =>
  import('./components/leaves/LeaveBalancesView').then((m) => ({ default: m.LeaveBalancesView })),
);
const LeaveTransactionsView = lazy(() =>
  import('./components/leaves/LeaveTransactionsView').then((m) => ({
    default: m.LeaveTransactionsView,
  })),
);
const EarnedReviewPage = lazy(() =>
  import('./components/leaves/earned/EarnedReviewPage').then((m) => ({
    default: m.EarnedReviewPage,
  })),
);
const LeavePoliciesView = lazy(() =>
  import('./components/leaves/LeavePoliciesView').then((m) => ({ default: m.LeavePoliciesView })),
);
const ApprovalsCenterPage = lazy(() =>
  import('./components/approvals/ApprovalsCenterPage').then((m) => ({
    default: m.ApprovalsCenterPage,
  })),
);
const ReimbursementClaimsPage = lazy(() =>
  import('./components/payroll/ReimbursementClaimsPage').then((m) => ({
    default: m.ReimbursementClaimsPage,
  })),
);
const MyPayslipsPage = lazy(() =>
  import('./components/payroll/MyPayslipsPage').then((m) => ({ default: m.MyPayslipsPage })),
);
const FbpPage = lazy(() =>
  import('./components/fbp/FbpPage').then((m) => ({ default: m.FbpPage })),
);
const TaxDeclarationsPage = lazy(() =>
  import('./components/tax-declarations/TaxDeclarationsPage').then((m) => ({
    default: m.TaxDeclarationsPage,
  })),
);
const RolesManagementView = lazy(() =>
  import('./components/roles/RolesManagementView').then((m) => ({
    default: m.RolesManagementView,
  })),
);
const AttendanceHubView = lazy(() =>
  import('./components/attendance/me/AttendanceHubView').then((m) => ({
    default: m.AttendanceHubView,
  })),
);
const TeamLiveMonitorTab = lazy(() =>
  import('./components/attendance/team/TeamLiveMonitorTab').then((m) => ({
    default: m.TeamLiveMonitorTab,
  })),
);
const TimesheetsAdminTab = lazy(() =>
  import('./components/attendance/admin/TimesheetsAdminTab').then((m) => ({
    default: m.TimesheetsAdminTab,
  })),
);
const AttendanceBackfillView = lazy(() =>
  import('./components/attendance/admin/AttendanceBackfillView').then((m) => ({
    default: m.AttendanceBackfillView,
  })),
);
const AttendanceSessionsAdminTab = lazy(() =>
  import('./components/attendance/sessions/AttendanceSessionsAdminTab').then((m) => ({
    default: m.AttendanceSessionsAdminTab,
  })),
);
const WfhBalancesView = lazy(() =>
  import('./components/attendance/admin/WfhBalancesView').then((m) => ({
    default: m.WfhBalancesView,
  })),
);
const PoliciesAndSchedulesTab = lazy(() =>
  import('./components/attendance/admin/PoliciesAndSchedulesTab').then((m) => ({
    default: m.PoliciesAndSchedulesTab,
  })),
);
const ProductivityAnalyticsTab = lazy(() =>
  import('./components/attendance/productivity/ProductivityAnalyticsTab').then((m) => ({
    default: m.ProductivityAnalyticsTab,
  })),
);
const MyProductivityView = lazy(() =>
  import('./components/attendance/productivity/MyProductivityView').then((m) => ({
    default: m.MyProductivityView,
  })),
);
const NotificationTemplatesPage = lazy(() =>
  import('./components/settings/notification-templates/NotificationTemplatesPage').then((m) => ({
    default: m.NotificationTemplatesPage,
  })),
);
const AuditLogsPage = lazy(() =>
  import('./components/audit-logs/AuditLogsPage').then((m) => ({ default: m.AuditLogsPage })),
);
const RegularizationsView = lazy(() =>
  import('./components/attendance/RegularizationsView').then((m) => ({
    default: m.RegularizationsView,
  })),
);
const PayrollView = lazy(() =>
  import('./components/payroll/PayrollPage').then((m) => ({ default: m.PayrollPage })),
);
const PaySchedulesPage = lazy(() =>
  import('./components/payroll/PaySchedulesPage').then((m) => ({ default: m.PaySchedulesPage })),
);
const MySalaryPage = lazy(() =>
  import('./components/salaries/MySalaryPage').then((m) => ({ default: m.MySalaryPage })),
);
const SalariesPage = lazy(() =>
  import('./components/salaries/SalariesPage').then((m) => ({ default: m.SalariesPage })),
);
const SalaryRevisionsPage = lazy(() =>
  import('./components/salary-revisions/SalaryRevisionsPage').then((m) => ({
    default: m.SalaryRevisionsPage,
  })),
);
const PayDeductionsPage = lazy(() =>
  import('./components/pay-deductions/PayDeductionsPage').then((m) => ({
    default: m.PayDeductionsPage,
  })),
);
const PayrollAdjustmentsPage = lazy(() =>
  import('./components/payroll-adjustments/PayrollAdjustmentsPage').then((m) => ({
    default: m.PayrollAdjustmentsPage,
  })),
);
const ComponentsPage = lazy(() =>
  import('./components/payroll/ComponentsPage').then((m) => ({ default: m.ComponentsPage })),
);
const EpfSettingsPage = lazy(() =>
  import('./components/statutory/EpfSettingsPage').then((m) => ({ default: m.EpfSettingsPage })),
);
const EsiSettingsPage = lazy(() =>
  import('./components/statutory/EsiSettingsPage').then((m) => ({ default: m.EsiSettingsPage })),
);
const LwfSettingsPage = lazy(() =>
  import('./components/statutory/LwfSettingsPage').then((m) => ({ default: m.LwfSettingsPage })),
);
const ProfessionalTaxPage = lazy(() =>
  import('./components/statutory/ProfessionalTaxPage').then((m) => ({
    default: m.ProfessionalTaxPage,
  })),
);
const TaxDetailsPage = lazy(() =>
  import('./components/statutory/TaxDetailsPage').then((m) => ({ default: m.TaxDetailsPage })),
);
const WorkspaceSettingsView = lazy(() =>
  import('./components/views/PlaceholderViews').then((m) => ({ default: m.WorkspaceSettingsView })),
);
const AnnouncementsPage = lazy(() =>
  import('./components/announcements/AnnouncementsPage').then((m) => ({
    default: m.AnnouncementsPage,
  })),
);
const EmployeeReader = lazy(() =>
  import('./components/announcements/EmployeeReader').then((m) => ({ default: m.EmployeeReader })),
);
const PublisherEditor = lazy(() =>
  import('./components/announcements/PublisherEditor').then((m) => ({
    default: m.PublisherEditor,
  })),
);
const MyProfilePage = lazy(() =>
  import('./components/profile/SelfServicePages').then((m) => ({ default: m.MyProfilePage })),
);
const MyNotificationPreferencesPage = lazy(() =>
  import('./components/profile/SelfServicePages').then((m) => ({
    default: m.MyNotificationPreferencesPage,
  })),
);
const MyAccessPage = lazy(() =>
  import('./components/profile/SelfServicePages').then((m) => ({ default: m.MyAccessPage })),
);
const PUBLISHABLE_KEY = import.meta.env.VITE_CLERK_PUBLISHABLE_KEY;

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30 * 1000,
      refetchOnWindowFocus: false,
      retry: (failureCount, error) => {
        const status = isAxiosError(error) ? error.response?.status : undefined;
        if (status === 404 || status === 401 || status === 403) {
          return false;
        }
        return failureCount < 1;
      },
    },
  },
});

function RootRedirect() {
  const [searchParams] = useSearchParams();
  const ticket = searchParams.get('__clerk_ticket') || searchParams.get('ticket');

  if (ticket) {
    return (
      <Navigate to={{ pathname: '/sign-up', search: `?${searchParams.toString()}` }} replace />
    );
  }

  return <Navigate to="/dashboard" replace />;
}

function AuthTokenSync({ children }: { children: ReactNode }) {
  const { getToken, isSignedIn, isLoaded, sessionId } = useAuth();
  const identity = sessionId || 'signed-out';
  const [readyIdentity, setReadyIdentity] = useState<string | null>(null);

  useLayoutEffect(() => {
    if (!isLoaded) return;
    queryClient.clear();
    clearConcurrencyTokens();
    setReadyIdentity(identity);
    return () => {
      void queryClient.cancelQueries();
      queryClient.clear();
      clearConcurrencyTokens();
    };
  }, [identity, isLoaded]);

  useLayoutEffect(() => {
    setClerkTokenGetter((opts) => getToken(opts));
    return () => setClerkTokenGetter(null);
  }, [getToken]);

  useEffect(() => {
    if (isSignedIn === false) {
      void removeLocalBrowserPushSubscription().catch(() => undefined);
    }
  }, [isSignedIn]);

  if (!isLoaded || readyIdentity !== identity) return null;
  return <Fragment key={identity}>{children}</Fragment>;
}

export default function App() {
  if (!PUBLISHABLE_KEY) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-background p-6 text-center text-foreground">
        <div className="max-w-md rounded-xl border border-border bg-card p-6">
          <h2 className="mb-2 text-xl font-bold text-destructive">Clerk Configuration Missing</h2>
          <p className="text-xs text-muted-foreground">
            Please define <code>VITE_CLERK_PUBLISHABLE_KEY</code> in your <code>.env</code> file.
          </p>
        </div>
      </div>
    );
  }

  return (
    <ClerkProvider publishableKey={PUBLISHABLE_KEY}>
      <QueryClientProvider client={queryClient}>
        <TooltipProvider>
          <AuthTokenSync>
            <Suspense
              fallback={
                <div className="flex min-h-48 items-center justify-center text-sm text-muted-foreground">
                  Loading page…
                </div>
              }
            >
              <RouterProvider router={router} />
            </Suspense>
          </AuthTokenSync>
        </TooltipProvider>
        <Toaster />
      </QueryClientProvider>
    </ClerkProvider>
  );
}

function AppRoutesLayout() {
  return (
    <>
      <ErrorBoundary>
        <Outlet />
      </ErrorBoundary>
    </>
  );
}

const router = createBrowserRouter(
  createRoutesFromElements(
    <Route element={<AppRoutesLayout />}>
      {/* Auth Routes */}
      <Route path="/onboarding/portal" element={<CandidatePortalPage />} />
      <Route path="/sign-in/*" element={<CustomSignInPage />} />
      <Route path="/sign-up/*" element={<CustomSignUpPage />} />
      <Route path="/sso-callback" element={<SSOCallbackPage />} />

      {/* Protected Workspace Layout & Nested Routes */}
      <Route
        element={
          <ProtectedRoute>
            <DashboardLayout resolveNotificationAction={resolveNotificationAction} />
          </ProtectedRoute>
        }
      >
        <Route path="/dashboard" element={<DashboardOverview />} />
        <Route path="/approvals" element={<ApprovalInboxPage />} />
        <Route
          path="/approvals/rules"
          element={
            <ProtectedRoute>
              <ApprovalsCenterPage />
            </ProtectedRoute>
          }
        />
        <Route path="/reimbursements" element={<ReimbursementClaimsPage />} />
        <Route path="/reimbursements/team" element={<ReimbursementClaimsPage key="team" team />} />
        <Route path="/my-payslips" element={<MyPayslipsPage />} />
        <Route path="/fbp" element={<FbpPage />} />
        <Route path="/fbp/review" element={<FbpPage key="fbp-review" review />} />
        <Route path="/tax-declarations" element={<TaxDeclarationsPage />} />
        <Route
          path="/tax-declarations/review"
          element={<TaxDeclarationsPage key="review" review />}
        />

        <Route path="/my-profile" element={<MyProfilePage />} />
        <Route path="/my-notifications" element={<MyNotificationPreferencesPage />} />
        <Route path="/my-access" element={<MyAccessPage />} />
        <Route
          path="/candidate-onboarding"
          element={
            <ProtectedRoute>
              <PreOnboardingPage />
            </ProtectedRoute>
          }
        />
        <Route path="/employees" element={<EmployeeDirectoryLayout />}>
          <Route
            index
            element={
              <ProtectedRoute>
                <EmployeeIndex>
                  <EmployeeRosterTab />
                </EmployeeIndex>
              </ProtectedRoute>
            }
          />
          <Route
            path="invitations"
            element={
              <ProtectedRoute>
                <EmployeeInvitationsTab />
              </ProtectedRoute>
            }
          />
          <Route
            path="separations"
            element={
              <ProtectedRoute>
                <EmployeeSeparationsTab />
              </ProtectedRoute>
            }
          />
          <Route
            path="documents"
            element={
              <ProtectedRoute>
                <EmployeeDocumentsTab />
              </ProtectedRoute>
            }
          />
        </Route>

        <Route
          path="/resignations/policies"
          element={
            <ProtectedRoute>
              <ResignationPoliciesView />
            </ProtectedRoute>
          }
        />
        <Route path="/organization" element={<OrganizationLayout />}>
          <Route index element={<OrganizationRedirect />} />
          <Route
            path="branches"
            element={
              <ProtectedRoute>
                <BranchesTab />
              </ProtectedRoute>
            }
          />
          <Route
            path="departments"
            element={
              <ProtectedRoute>
                <DepartmentsTab />
              </ProtectedRoute>
            }
          />
          <Route
            path="designations"
            element={
              <ProtectedRoute>
                <DesignationsTab />
              </ProtectedRoute>
            }
          />
        </Route>
        <Route path="/attendance" element={<AttendanceLayout />}>
          <Route index element={<Navigate to="/attendance/me" replace />} />
          <Route path="me" element={<AttendanceHubView />} />
          <Route
            path="wfh-balances"
            element={
              <ProtectedRoute>
                <WfhBalancesView />
              </ProtectedRoute>
            }
          />
          <Route path="regularizations" element={<RegularizationsView />} />

          <Route path="my-productivity" element={<MyProductivityView />} />

          <Route
            path="team"
            element={
              <ProtectedRoute>
                <TeamLiveMonitorTab />
              </ProtectedRoute>
            }
          />
          <Route
            path="timesheets"
            element={
              <ProtectedRoute>
                <TimesheetsAdminTab />
              </ProtectedRoute>
            }
          />
          <Route
            path="backfill"
            element={
              <ProtectedRoute>
                <AttendanceBackfillView />
              </ProtectedRoute>
            }
          />
          <Route
            path="sessions"
            element={
              <ProtectedRoute>
                <AttendanceSessionsAdminTab />
              </ProtectedRoute>
            }
          />
          <Route
            path="policies"
            element={
              <ProtectedRoute>
                <PoliciesAndSchedulesTab />
              </ProtectedRoute>
            }
          />
          <Route
            path="productivity"
            element={
              <ProtectedRoute>
                <ProductivityAnalyticsTab />
              </ProtectedRoute>
            }
          />
        </Route>
        <Route path="/leaves" element={<LeavesLayout />}>
          <Route index element={<Navigate to="/leaves/my-leaves" replace />} />
          <Route path="my-leaves" element={<MyLeavesView />} />

          <Route
            path="admin/balances"
            element={
              <ProtectedRoute>
                <LeaveBalancesView />
              </ProtectedRoute>
            }
          />
          <Route
            path="admin/transactions"
            element={
              <ProtectedRoute>
                <LeaveTransactionsView />
              </ProtectedRoute>
            }
          />
          <Route
            path="admin/earned-review"
            element={
              <ProtectedRoute>
                <EarnedReviewPage />
              </ProtectedRoute>
            }
          />
          <Route
            path="admin/policies"
            element={
              <ProtectedRoute>
                <LeavePoliciesView />
              </ProtectedRoute>
            }
          />
        </Route>
        <Route
          path="/payroll"
          element={
            <ProtectedRoute>
              <PayrollView />
            </ProtectedRoute>
          }
        />
        <Route
          path="/pay-schedules"
          element={
            <ProtectedRoute>
              <PaySchedulesPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/my-salary"
          element={
            <ProtectedRoute>
              <MySalaryPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/salaries"
          element={
            <ProtectedRoute>
              <SalariesPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/salary-revisions"
          element={
            <ProtectedRoute>
              <SalaryRevisionsPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/pay-deductions"
          element={
            <ProtectedRoute>
              <PayDeductionsPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/payroll-adjustments"
          element={
            <ProtectedRoute>
              <PayrollAdjustmentsPage />
            </ProtectedRoute>
          }
        />
        {(['earnings', 'deductions', 'benefits', 'reimbursements'] as const).map((section) => (
          <Route
            key={section}
            path={`/components/${section}`}
            element={
              <ProtectedRoute>
                <ComponentsPage key={section} section={section} />
              </ProtectedRoute>
            }
          />
        ))}
        <Route
          path="/statutory/epf"
          element={
            <ProtectedRoute>
              <EpfSettingsPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/statutory/esi"
          element={
            <ProtectedRoute>
              <EsiSettingsPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/statutory/lwf"
          element={
            <ProtectedRoute>
              <LwfSettingsPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/statutory/professional-tax"
          element={
            <ProtectedRoute>
              <ProfessionalTaxPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/statutory/tax-details"
          element={
            <ProtectedRoute>
              <TaxDetailsPage />
            </ProtectedRoute>
          }
        />
        <Route path="/announcements" element={<AnnouncementsLayout />}>
          <Route index element={<AnnouncementsPage />} />
          <Route path="publisher" element={<AnnouncementsPage publisher />} />
          <Route path="publisher/new" element={<PublisherEditor />} />
          <Route path="publisher/:id" element={<PublisherEditor />} />
          <Route path=":id" element={<EmployeeReader />} />
        </Route>
        <Route
          path="/roles"
          element={
            <ProtectedRoute>
              <RolesManagementView />
            </ProtectedRoute>
          }
        />
        <Route
          path="/settings"
          element={
            <ProtectedRoute>
              <WorkspaceSettingsView />
            </ProtectedRoute>
          }
        />
        <Route
          path="/settings/notification-templates"
          element={
            <ProtectedRoute>
              <NotificationTemplatesPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/settings/audit-logs"
          element={
            <ProtectedRoute>
              <AuditLogsPage />
            </ProtectedRoute>
          }
        />
      </Route>

      {/* Root and Fallback redirects */}
      <Route path="/" element={<RootRedirect />} />
      <Route path="*" element={<NotFoundPage />} />
    </Route>,
  ),
);

function resolveNotificationAction(actionUrl: string | null) {
  if (!actionUrl?.startsWith('/')) return null;
  try {
    const url = new URL(actionUrl, window.location.origin);
    if (url.origin !== window.location.origin || url.pathname.startsWith('//')) return null;
    const route = matchRoutes(router.routes, url.pathname)?.at(-1)?.route;
    return route && route.path !== '*' ? url.pathname + url.search + url.hash : null;
  } catch {
    return null;
  }
}
