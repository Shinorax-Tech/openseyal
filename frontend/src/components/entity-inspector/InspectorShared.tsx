import { isAxiosError } from 'axios';
import type { ReactNode } from 'react';
import { cn } from 'cn';
import { AlertCircle } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { useEntityInspector } from '@/hooks/useEntityInspector';

export function InspectorSection({
  title,
  children,
  className,
}: {
  title: string;
  children: ReactNode;
  className?: string;
}) {
  return (
    <Card className={cn('gap-3', className)}>
      <CardHeader>
        <CardTitle className="text-sm">{title}</CardTitle>
      </CardHeader>
      <CardContent>{children}</CardContent>
    </Card>
  );
}

export function DetailField({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="min-w-0">
      <dt className="mb-1 text-xs text-muted-foreground">{label}</dt>
      <dd className="text-sm font-medium wrap-break-word">{children ?? '-'}</dd>
    </div>
  );
}

export function QueryContent({
  query,
  children,
  empty = false,
}: {
  query: { isPending: boolean; isError: boolean; error?: unknown; refetch: () => unknown };
  children: ReactNode;
  empty?: boolean;
}) {
  const { back } = useEntityInspector();
  if (query.isPending)
    return (
      <div role="status" aria-label="Loading details" className="space-y-3 p-4">
        <Skeleton className="h-8 w-2/3" />
        <Skeleton className="h-24 w-full" />
        <Skeleton className="h-24 w-full" />
      </div>
    );
  if (query.isError && isAxiosError(query.error) && query.error.response?.status === 403)
    return (
      <div role="alert" className="space-y-3 p-4">
        <p>You do not have access to this record.</p>
        <Button variant="outline" onClick={back}>
          Go back
        </Button>
      </div>
    );
  if (query.isError)
    return (
      <div role="alert" className="space-y-3 p-4">
        <AlertCircle className="size-5 text-muted-foreground" />
        <p>This record is unavailable. It may have been removed, or you may not have access.</p>
        <div className="flex gap-2">
          <Button variant="outline" onClick={() => query.refetch()}>
            Try again
          </Button>
          <Button variant="ghost" onClick={back}>
            Go back
          </Button>
        </div>
      </div>
    );
  if (empty) return <p className="p-4 text-sm text-muted-foreground">No records found.</p>;
  return <>{children}</>;
}

export function useInspectorPage(key: string) {
  const { params, setParam } = useEntityInspector();
  const value = Number(params.get(key));
  return {
    page: Number.isSafeInteger(value) && value > 0 ? value : 1,
    setPage: (page: number) => setParam(key, String(page)),
  };
}
