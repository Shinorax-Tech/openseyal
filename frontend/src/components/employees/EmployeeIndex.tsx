import { useEffect, type ReactNode } from 'react';
import { Navigate, useSearchParams } from 'react-router-dom';
import { usePermissions } from '@/hooks/usePermissions';
import { useAppStore } from '@/store';

const destinations = [
  '/employees/invitations',
  '/employees/separations',
  '/employees/documents',
  '/candidate-onboarding',
];

export function EmployeeIndex({ children }: { children: ReactNode }) {
  const [params] = useSearchParams();
  const { screen } = usePermissions();
  const saved = useAppStore((state) => state.lastTabs.employees);
  const setLastTab = useAppStore((state) => state.setLastTab);
  const destination =
    params.size === 0 && saved && destinations.includes(saved) && screen(saved).allowed
      ? saved
      : null;

  useEffect(() => {
    if (!destination && saved !== '/employees') setLastTab('employees', '/employees');
  }, [destination, saved, setLastTab]);

  return destination ? <Navigate to={destination} replace /> : children;
}
