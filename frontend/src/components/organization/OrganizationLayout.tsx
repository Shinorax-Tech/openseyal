import { useAppStore } from '@/store';
import { usePermissions } from '@/hooks/usePermissions';
import React, { lazy, useEffect, useState } from 'react';
import { useLocation, useOutlet } from 'react-router-dom';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderActionsProvider } from '@/components/common/PageHeaderActions';

const BranchesTab = lazy(() =>
  import('./branches/BranchesTab').then((module) => ({ default: module.BranchesTab })),
);

export interface OrganizationLayoutProps {
  children?: React.ReactNode;
  onBackToDashboard?: () => void;
  initialTab?: 'branches' | 'departments' | 'designations';
}

export const OrganizationLayout: React.FC<OrganizationLayoutProps> = ({ children }) => {
  const outlet = useOutlet();
  const { pathname } = useLocation();
  const [actionsTarget, setActionsTarget] = useState<HTMLDivElement | null>(null);
  const page = pathname.split('/')[2];
  const { screen, status } = usePermissions();
  const canRemember =
    status === 'ready' &&
    screen(pathname).allowed &&
    ['branches', 'departments', 'designations'].includes(page);
  const setLastTab = useAppStore((state) => state.setLastTab);
  useEffect(() => {
    if (canRemember) setLastTab('organization', page);
  }, [canRemember, page, setLastTab]);
  const title =
    page === 'departments' ? 'Departments' : page === 'designations' ? 'Designations' : 'Branches';

  return (
    <div className="flex flex-1 animate-in flex-col gap-6 duration-200 fade-in">
      <PageHeader title={title} actions={<div ref={setActionsTarget} />} />
      <PageHeaderActionsProvider value={actionsTarget}>
        <div className="mt-0 flex flex-1 flex-col">{children ?? outlet ?? <BranchesTab />}</div>
      </PageHeaderActionsProvider>
    </div>
  );
};
