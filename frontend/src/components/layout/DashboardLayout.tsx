import { usePermissions } from '@/hooks/usePermissions';
import { EntityInspectorDrawer } from '@/components/entity-inspector/EntityInspectorDrawer';
import React, { useState } from 'react';
import { Outlet, useLocation, useNavigate } from 'react-router-dom';
import { useClerk } from '@clerk/react';
import { useAppStore } from '@/store';
import { Sidebar, getActiveNavFromPath } from './Sidebar';
import { TopHeader } from './TopHeader';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { InviteMemberModal } from '@/components/dashboard/InviteMemberModal';
import { ApplyLeaveModal } from '@/components/dashboard/ApplyLeaveModal';
import { ExpenseClaimModal } from '@/components/dashboard/ExpenseClaimModal';
import { useSeyalFeaturesIdentityProfileGetMeEndpoint } from '@/api/endpoints/identity-access/identity-access';
import { useSeyalFeaturesCoreHROrganizationsGetOrganizationEndpoint } from '@/api/endpoints/core-hr/core-hr';
import { ContinuousAttendanceLocationTracking } from '@/components/attendance/ContinuousAttendanceLocationTracking';
import { ProductivityTelemetryTracker } from '@/components/attendance/ProductivityTelemetryTracker';
import { DesktopNavigationShortcuts } from './DesktopNavigationShortcuts';
import { disconnectBrowserPushOnSignOut } from '@/lib/browserPush';
import { getErrorMessage } from '@/lib/errorUtils';
import { toast } from '@/components/ui/toast';

export interface DashboardOutletContext {
  searchQuery: string;
  onSearchChange: (query: string) => void;
  organizationName: string;
  onOpenInviteModal: () => void;
  onOpenActionModal: (modalKey: string) => void;
}

export interface DashboardLayoutProps {
  resolveNotificationAction: (url: string | null) => string | null;
  children?: React.ReactNode;
  activeNav?: string;
  onNavSelect?: (navId: string) => void;
  organizationName?: string;
  searchQuery?: string;
  onSearchChange?: (query: string) => void;
}

export const DashboardLayout: React.FC<DashboardLayoutProps> = ({
  children,
  resolveNotificationAction,
  activeNav: activeNavProp,
  onNavSelect,
  organizationName: organizationNameProp,
  searchQuery: searchQueryProp,
  onSearchChange: onSearchChangeProp,
}) => {
  const { signOut } = useClerk();
  const { can } = usePermissions();
  const location = useLocation();
  const navigate = useNavigate();

  const { activeModal, openModal, closeModal } = useAppStore();
  const [localSearchQuery, setLocalSearchQuery] = useState('');

  const searchQuery = searchQueryProp !== undefined ? searchQueryProp : localSearchQuery;
  const onSearchChange = onSearchChangeProp || setLocalSearchQuery;

  // Resolve organization name if not provided in props
  const meQuery = useSeyalFeaturesIdentityProfileGetMeEndpoint();
  const organizationId = meQuery.data?.organizationId;
  const organizationQuery = useSeyalFeaturesCoreHROrganizationsGetOrganizationEndpoint(
    organizationId || '',
    {
      query: {
        enabled: Boolean(organizationId && !organizationNameProp) && can('organization.manage'),
      },
    },
  );
  const organizationName =
    organizationNameProp || organizationQuery.data?.name || meQuery.data?.organizationName || '';

  const activeNav = activeNavProp ?? getActiveNavFromPath(location.pathname);

  const handleNavSelect = (navId: string) => {
    onNavSelect?.(navId);
  };

  const handleSignOut = async () => {
    try {
      await disconnectBrowserPushOnSignOut();
      await signOut({ redirectUrl: '/sign-in' });
    } catch (error) {
      toast.add({
        title: 'Could not sign out',
        description: getErrorMessage(error),
        type: 'error',
      });
    }
  };

  const outletContext: DashboardOutletContext = {
    searchQuery,
    onSearchChange,
    organizationName,
    onOpenInviteModal: () => {
      if (can('employees.manage')) openModal('invite');
    },
    onOpenActionModal: (modalKey: string) => {
      if (modalKey !== 'invite' || can('employees.manage')) openModal(modalKey);
    },
  };

  return (
    <div className="flex h-screen max-h-screen w-full overflow-hidden bg-background font-sans text-foreground antialiased select-none">
      {meQuery.data?.employeeId && <ContinuousAttendanceLocationTracking />}
      {meQuery.data?.employeeId && <ProductivityTelemetryTracker />}
      <DesktopNavigationShortcuts />
      {/* Sidebar Navigation */}
      <Sidebar
        activeNav={activeNav}
        onNavSelect={handleNavSelect}
        onSignOutRequest={() => openModal('logout')}
        organizationName={organizationName}
      />

      {/* Main Workspace Frame */}
      <div className="flex h-full min-w-0 flex-1 flex-col overflow-y-auto border border-border bg-card p-4 shadow-xs sm:p-6 md:p-8">
        <div className="mx-auto flex w-full max-w-[1520px] flex-1 flex-col">
          {/* Reusable Header */}
          <TopHeader
            resolveNotificationAction={resolveNotificationAction}
            profileImageUrl={meQuery.data?.profileImageUrl}
            onOpenModal={(modalKey) => {
              if (modalKey === 'logout') {
                openModal('logout');
              } else if (modalKey === 'organization-profile') {
                navigate('/organization');
              } else if (modalKey === 'roles') {
                navigate('/roles');
              } else if (modalKey === 'settings') {
                navigate('/settings');
              } else {
                openModal(modalKey);
              }
            }}
          />

          {/* Page Content Canvas */}
          <div className="flex flex-1 flex-col">
            {children ?? <Outlet context={outletContext} />}
          </div>
        </div>
      </div>

      <EntityInspectorDrawer />

      {/* Interactive Workflow Modals */}
      <InviteMemberModal
        open={activeModal === 'invite' && can('employees.manage')}
        onOpenChange={(open) => !open && closeModal()}
        organizationName={organizationName}
      />

      <ApplyLeaveModal
        open={activeModal === 'leave' && Boolean(meQuery.data?.employeeId)}
        onOpenChange={(open) => !open && closeModal()}
      />

      <ExpenseClaimModal
        open={activeModal === 'expense' && Boolean(meQuery.data?.employeeId)}
        onOpenChange={(open) => !open && closeModal()}
      />

      {/* Sign Out Confirmation Modal */}
      <ConfirmDialog
        open={activeModal === 'logout'}
        onOpenChange={(open) => !open && closeModal()}
        title="Sign Out of Seyal HRMS"
        description="Are you sure you want to end your current session? You will need to authenticate again."
        confirmLabel="Sign Out"
        onConfirm={handleSignOut}
      />
    </div>
  );
};
