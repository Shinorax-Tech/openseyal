import type { ComponentProps } from 'react';
import { cn } from 'cn';

/** The only scrolling region between a dialog's header and action footer. */
export function DialogBody({ className, ...props }: ComponentProps<'div'>) {
  return (
    <div
      data-slot="dialog-body"
      className={cn('dialog-body space-y-4 p-4', className)}
      {...props}
    />
  );
}

/** Responsive form columns, capped by the enclosing dialog's layout budget. */
export function DialogGrid({
  columns,
  className,
  ...props
}: ComponentProps<'div'> & { columns?: 1 | 2 | 3 }) {
  return (
    <div
      data-slot="dialog-grid"
      data-columns={columns}
      className={cn('dialog-grid gap-4', className)}
      {...props}
    />
  );
}
