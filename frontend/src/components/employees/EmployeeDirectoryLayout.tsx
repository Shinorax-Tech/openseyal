import { useAppStore } from '@/store';
import { usePermissions } from '@/hooks/usePermissions';
import React, { useEffect, useState } from 'react';
import { Outlet, useLocation, useOutletContext } from 'react-router-dom';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderActionsProvider } from '@/components/common/PageHeaderActions';

export interface EmployeeDirectoryLayoutProps {
  children?: React.ReactNode;
  onOpenInviteModal?: () => void;
}

export const EmployeeDirectoryLayout: React.FC<EmployeeDirectoryLayoutProps> = ({
  children,
  onOpenInviteModal: onOpenInviteModalProp,
}) => {
  const { pathname } = useLocation();
  const page = pathname.split('/').filter(Boolean).pop();
  const { screen, status } = usePermissions();
  const canRemember =
    status === 'ready' &&
    screen(pathname).allowed &&
    ['invitations', 'separations', 'documents'].includes(page ?? '');
  const setLastTab = useAppStore((state) => state.setLastTab);
  useEffect(() => {
    if (canRemember) setLastTab('employees', pathname);
  }, [canRemember, pathname, setLastTab]);
  const title =
    page === 'invitations'
      ? 'Employee Onboarding'
      : page === 'separations'
        ? 'Employee Separations'
        : page === 'documents'
          ? 'Employee Documents'
          : 'Employee Directory';
  const parentContext = useOutletContext<{ onOpenInviteModal?: () => void }>() || {};
  const handleOpenInvite = onOpenInviteModalProp || parentContext.onOpenInviteModal || (() => {});
  const [actionsTarget, setActionsTarget] = useState<HTMLDivElement | null>(null);

  return (
    <div className="flex flex-1 animate-in flex-col gap-5 fade-in">
      <PageHeader title={title} actions={<div ref={setActionsTarget} />} />
      <PageHeaderActionsProvider value={actionsTarget}>
        <div className="mt-0 flex flex-1 flex-col">
          {children ?? <Outlet context={{ onOpenInviteModal: handleOpenInvite }} />}
        </div>
      </PageHeaderActionsProvider>
    </div>
  );
};
