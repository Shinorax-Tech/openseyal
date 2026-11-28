import { useAppStore } from '@/store';
import { Navigate } from 'react-router-dom';
import { usePermissions } from '@/hooks/usePermissions';
import { AccessDenied } from '@/components/auth/AccessDenied';

export function OrganizationRedirect() {
  const { status, screen } = usePermissions();
  const saved = useAppStore((state) => state.lastTabs.organization);
  const paths = [
    '/organization/branches',
    '/organization/departments',
    '/organization/designations',
  ];
  const accessible = paths.filter((path) => screen(path).allowed);
  const destination = accessible.find((path) => path === `/organization/${saved}`) ?? accessible[0];
  if (status === 'loading') return null;
  return destination ? <Navigate to={destination} replace /> : <AccessDenied />;
}
