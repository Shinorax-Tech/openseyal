import { cloneElement, type ReactElement } from 'react';
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip';
import type { AccessDecision } from '@/lib/access/permissions';

/** Keeps denied actions explainable by mouse and keyboard. */
export function AccessAction({
  access,
  children,
  className,
}: {
  access: AccessDecision;
  className?: string;
  children: ReactElement<{ disabled?: boolean; 'aria-disabled'?: boolean }>;
}) {
  if (access.allowed) return className ? <span className={className}>{children}</span> : children;
  return (
    <Tooltip>
      <TooltipTrigger
        render={
          <span
            tabIndex={0}
            aria-label={access.reason}
            className={`inline-flex cursor-not-allowed ${className ?? ''}`}
          />
        }
      >
        <span className={className ? 'pointer-events-none size-full' : 'pointer-events-none'}>
          {cloneElement(children, { disabled: true, 'aria-disabled': true })}
        </span>
      </TooltipTrigger>
      <TooltipContent>{access.reason}</TooltipContent>
    </Tooltip>
  );
}
