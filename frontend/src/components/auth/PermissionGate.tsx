import type { ReactNode } from 'react';
import { usePermissions } from '@/hooks/usePermissions';
import type { AccessTarget } from '@/lib/access/permissions';
import type { Permission } from '@/constants/permissions';

interface PermissionGateProps {
  has?: Permission;
  target?: AccessTarget;
  hasAny?: Permission[];
  hasAll?: Permission[];
  fallback?: ReactNode;
  children: ReactNode;
}

export function PermissionGate({
  has,
  target,
  hasAny,
  hasAll,
  fallback = null,
  children,
}: Readonly<PermissionGateProps>) {
  const { check } = usePermissions();
  const can = (permission: Permission) => check(permission, target).allowed;
  const allowed =
    (!has || can(has)) && (!hasAny || hasAny.some(can)) && (!hasAll || hasAll.every(can));
  return allowed ? <>{children}</> : <>{fallback}</>;
}
