import type { ComponentProps } from 'react';
import { Button } from '@/components/ui/button';
import { usePermissions } from '@/hooks/usePermissions';
import type { Permission } from '@/constants/permissions';
import type { AccessTarget } from '@/lib/access/permissions';

export function PermissionButton({
  permission,
  target,
  access,
  ...props
}: ComponentProps<typeof Button> & { permission: Permission; target?: AccessTarget }) {
  const { check } = usePermissions();
  const permissionAccess = check(permission, target);
  return (
    <Button
      {...props}
      access={!permissionAccess.allowed ? permissionAccess : (access ?? permissionAccess)}
    />
  );
}
