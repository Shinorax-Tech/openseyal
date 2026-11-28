import { RefreshCw, WifiOff } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';

interface NetworkUnavailableProps {
  onRetry: () => void;
  className?: string;
  title?: string;
  description?: string;
}

export function NetworkUnavailable({
  onRetry,
  className,
  title = 'Unable to load this content',
  description = 'Check your connection and try again.',
}: NetworkUnavailableProps) {
  return (
    <div
      role="alert"
      className={cn('flex flex-col items-center justify-center gap-3 p-8 text-center', className)}
    >
      <div className="flex size-11 items-center justify-center rounded-xl bg-muted text-muted-foreground">
        <WifiOff className="size-5" />
      </div>
      <div className="space-y-1">
        <h3 className="text-sm font-semibold text-foreground">{title}</h3>
        <p className="max-w-xs text-sm text-muted-foreground">{description}</p>
      </div>
      <Button type="button" variant="outline" size="sm" onClick={onRetry}>
        <RefreshCw data-icon="inline-start" />
        Retry
      </Button>
    </div>
  );
}
