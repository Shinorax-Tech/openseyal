import { canAccessScreen } from '@/lib/access/screens';
import React from 'react';
import { useNavigate } from 'react-router-dom';
import { useSeyalFeaturesIdentityProfileGetMeEndpoint } from '@/api/endpoints/identity-access/identity-access';
import {
  ChevronDown,
  Building,
  ShieldCheck,
  SlidersHorizontal,
  LogOut,
  Bell,
  UserIcon,
  ChevronLeft,
  ChevronRight,
} from '@/components/ui/icons';
import {
  DropdownMenu,
  DropdownMenuTrigger,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuLabel,
} from '@/components/ui/dropdown-menu';
import { ProfileAvatar } from '@/components/ui/avatar';
import { Button } from '@/components/ui/button';
import { useDesktopNavigation } from '@/hooks/useDesktopNavigation';
import { NotificationInbox } from '@/components/notifications/NotificationInbox';

interface TopHeaderProps {
  resolveNotificationAction: (url: string | null) => string | null;
  profileImageUrl?: string | null;
  onOpenModal: (modalKey: string) => void;
}

export const TopHeader: React.FC<TopHeaderProps> = ({
  profileImageUrl,
  onOpenModal,
  resolveNotificationAction,
}) => {
  const navigate = useNavigate();
  const { data: profile } = useSeyalFeaturesIdentityProfileGetMeEndpoint();
  const fullName = [profile?.firstName, profile?.lastName].filter(Boolean).join(' ');
  const { canGoBack, canGoForward, goBack, goForward } = useDesktopNavigation();

  const handleSignOut = () => {
    onOpenModal('logout');
  };

  return (
    <header className="mb-7 flex shrink-0 items-center justify-between gap-4">
      {/* Navigation Controls */}
      <div className="flex items-center gap-2">
        <div className="flex shrink-0 items-center">
          <Button
            variant="ghost"
            size="icon-sm"
            aria-label="Back"
            title="Back"
            disabled={!canGoBack}
            onClick={goBack}
          >
            <ChevronLeft className="size-4" />
          </Button>
          <Button
            variant="ghost"
            size="icon-sm"
            aria-label="Forward"
            title="Forward"
            disabled={!canGoForward}
            onClick={goForward}
          >
            <ChevronRight className="size-4" />
          </Button>
        </div>
      </div>

      <div className="flex min-w-0 items-center gap-2">
        {profile?.organizationId && profile.employeeId && (
          <NotificationInbox
            key={`${profile.organizationId}:${profile.employeeId}`}
            canUpdate
            resolveAction={resolveNotificationAction}
          />
        )}
        <DropdownMenu>
          <DropdownMenuTrigger className="flex min-w-0 cursor-pointer items-center gap-2.5 rounded-full border border-border bg-muted px-3.5 py-2 text-xs font-semibold text-foreground shadow-2xs transition-all outline-none hover:bg-muted/80 focus-visible:ring-2 focus-visible:ring-ring">
            <ProfileAvatar fallback="user" src={profileImageUrl} className="size-5" />
            <span className="truncate">{profile?.firstName || 'Account'}</span>
            <ChevronDown className="size-3.5 text-muted-foreground" />
          </DropdownMenuTrigger>

          <DropdownMenuContent
            align="end"
            className="w-60 animate-in rounded-2xl border border-border bg-popover p-1.5 text-popover-foreground shadow-2xl zoom-in-95 fade-in"
          >
            <DropdownMenuLabel className="border-b border-border/60 px-3 py-2">
              <p className="truncate text-xs font-bold text-foreground">{fullName || 'Account'}</p>
              <p className="truncate text-[11px] font-normal text-muted-foreground">
                {profile?.email}
              </p>
            </DropdownMenuLabel>

            <DropdownMenuItem
              onClick={() => navigate('/my-profile')}
              className="flex cursor-pointer items-center justify-between rounded-xl px-3 py-2 text-xs text-foreground focus:bg-accent focus:text-accent-foreground"
            >
              <span>My Profile</span>
              <UserIcon className="size-3.5 text-muted-foreground" />
            </DropdownMenuItem>

            <DropdownMenuItem
              onClick={() => navigate('/my-notifications')}
              className="flex cursor-pointer items-center justify-between rounded-xl px-3 py-2 text-xs text-foreground focus:bg-accent focus:text-accent-foreground"
            >
              <span>Notification Preferences</span>
              <Bell className="size-3.5 text-muted-foreground" />
            </DropdownMenuItem>

            <DropdownMenuItem
              onClick={() => navigate('/my-access')}
              className="flex cursor-pointer items-center justify-between rounded-xl px-3 py-2 text-xs text-foreground focus:bg-accent focus:text-accent-foreground"
            >
              <span>My Access</span>
              <ShieldCheck className="size-3.5 text-muted-foreground" />
            </DropdownMenuItem>

            <DropdownMenuSeparator className="my-1" />

            {[
              '/organization/branches',
              '/organization/departments',
              '/organization/designations',
            ].some((path) => canAccessScreen(path, profile)) && (
              <DropdownMenuItem
                onClick={() => {
                  navigate('/organization');
                  onOpenModal('organization-profile');
                }}
                className="flex cursor-pointer items-center justify-between rounded-xl px-3 py-2 text-xs text-foreground focus:bg-accent focus:text-accent-foreground"
              >
                <span>Organization Details</span>
                <Building className="size-3.5 text-muted-foreground" />
              </DropdownMenuItem>
            )}

            {canAccessScreen('/roles', profile) && (
              <DropdownMenuItem
                onClick={() => {
                  navigate('/roles');
                  onOpenModal('roles');
                }}
                className="flex cursor-pointer items-center justify-between rounded-xl px-3 py-2 text-xs text-foreground focus:bg-accent focus:text-accent-foreground"
              >
                <span>Role Permissions (RBAC)</span>
                <ShieldCheck className="size-3.5 text-muted-foreground" />
              </DropdownMenuItem>
            )}

            {canAccessScreen('/settings', profile) && (
              <DropdownMenuItem
                onClick={() => {
                  navigate('/settings');
                  onOpenModal('settings');
                }}
                className="flex cursor-pointer items-center justify-between rounded-xl px-3 py-2 text-xs text-foreground focus:bg-accent focus:text-accent-foreground"
              >
                <span>Workspace Settings</span>
                <SlidersHorizontal className="size-3.5 text-muted-foreground" />
              </DropdownMenuItem>
            )}

            <DropdownMenuSeparator className="my-1" />

            <DropdownMenuItem
              onClick={handleSignOut}
              variant="destructive"
              className="flex cursor-pointer items-center justify-between rounded-xl px-3 py-2 text-xs font-medium text-destructive focus:bg-destructive/10 focus:text-destructive"
            >
              <span>Sign Out</span>
              <LogOut className="size-3.5" />
            </DropdownMenuItem>
          </DropdownMenuContent>
        </DropdownMenu>
      </div>
    </header>
  );
};
