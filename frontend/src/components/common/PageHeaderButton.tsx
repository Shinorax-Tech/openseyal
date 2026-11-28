import type { ComponentProps } from 'react';
import { Button } from '@/components/ui/button';
import { PermissionButton } from '@/components/auth/PermissionButton';
import type { Permission } from '@/constants/permissions';
import type { AccessTarget } from '@/lib/access/permissions';

type PageHeaderButtonProps = Omit<
  ComponentProps<typeof Button>,
  'className' | 'style' | 'size' | 'variant'
> & {
  variant?: 'default' | 'outline' | 'ghost' | 'destructive';
  permission?: Permission;
  target?: AccessTarget;
};

export function PageHeaderButton({
  permission,
  target,
  type = 'button',
  ...props
}: PageHeaderButtonProps) {
  const actionProps: ComponentProps<typeof Button> = {
    ...props,
    type,
    size: 'lg',
    className:
      'h-9 min-w-28 cursor-pointer gap-2 rounded-lg px-3.5 text-sm font-medium [&_svg]:size-4',
  };

  return permission ? (
    <PermissionButton {...actionProps} permission={permission} target={target} />
  ) : (
    <Button {...actionProps} />
  );
}
