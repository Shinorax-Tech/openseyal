import type { ReactNode } from 'react';
import { cn } from '@/lib/utils';
import { Avatar, AvatarFallback, AvatarImage } from '@/components/ui/avatar';
import { Badge } from '@/components/ui/badge';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import type { EntityType } from '@/lib/entityInspector';

interface EntityLinkProps {
  type: EntityType;
  id?: string | null;
  label?: string | null;
  children?: ReactNode;
  subLabel?: string | null;
  code?: string | null;
  avatarUrl?: string | null;
  className?: string;
}

export function EntityLink({
  type,
  id,
  label,
  children,
  subLabel,
  code,
  avatarUrl,
  className,
}: EntityLinkProps) {
  const { inspect, permitted } = useEntityInspector();
  const content = (
    <>
      {avatarUrl !== undefined && (
        <Avatar className="size-6">
          <AvatarImage src={avatarUrl ?? undefined} alt="" />
          <AvatarFallback variant={type === 'employee' ? 'user' : 'unknown'} />
        </Avatar>
      )}
      {children ?? label ?? '-'}
      {(subLabel || code) && (
        <span className="text-xs text-muted-foreground">{subLabel || code}</span>
      )}
    </>
  );
  return id && permitted(type) ? (
    <button
      type="button"
      className={cn(
        'inline-flex max-w-full cursor-pointer items-center gap-1.5 rounded-sm text-left font-medium underline-offset-4 hover:underline focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none',
        className,
      )}
      onClick={(event) => {
        event.stopPropagation();
        inspect(type, id);
      }}
    >
      {content}
    </button>
  ) : (
    <span className={cn('inline-flex items-center gap-1.5', className)}>{content}</span>
  );
}

export function EntityBadge(props: EntityLinkProps) {
  return (
    <Badge variant="secondary">
      <EntityLink {...props} />
    </Badge>
  );
}
