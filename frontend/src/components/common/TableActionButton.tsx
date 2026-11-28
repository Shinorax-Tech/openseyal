import type { ComponentProps, ReactElement } from 'react';
import { Button } from '@/components/ui/button';
import { PermissionButton } from '@/components/auth/PermissionButton';
import type { Permission } from '@/constants/permissions';
import type { AccessTarget } from '@/lib/access/permissions';

type TableActionButtonProps = Omit<
  ComponentProps<typeof Button>,
  'variant' | 'size' | 'className' | 'aria-label'
> & {
  label: string;
  children: ReactElement;
  tone?: 'default' | 'destructive' | 'success';
  permission?: Permission;
  target?: AccessTarget;
};

export function TableActionButton({
  label,
  tone = 'default',
  permission,
  target,
  title,
  onClick,
  type = 'button',
  ...props
}: TableActionButtonProps) {
  const actionProps: ComponentProps<typeof Button> = {
    ...props,
    type,
    variant: 'ghost',
    size: 'icon-sm',
    'aria-label': label,
    title: title ?? label,
    className: `cursor-pointer rounded-full text-muted-foreground [&_svg]:size-3.5 ${
      tone === 'destructive'
        ? 'hover:bg-destructive-soft hover:text-destructive dark:hover:bg-destructive-soft'
        : tone === 'success'
          ? 'hover:bg-success-soft hover:text-success dark:hover:bg-success-soft'
          : 'hover:bg-primary-soft hover:text-primary dark:hover:bg-primary-soft'
    }`,
    onClick: (event) => {
      event.stopPropagation();
      onClick?.(event);
    },
  };
  return permission ? (
    <PermissionButton {...actionProps} permission={permission} target={target} />
  ) : (
    <Button {...actionProps} />
  );
}
