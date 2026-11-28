import { Progress } from '@/components/ui/progress';

export function BatchProgress({ completed, total }: { completed: number; total: number }) {
  return (
    <div className="space-y-2 rounded-md border bg-card px-3 py-2 text-sm" role="status">
      <div className="flex justify-between text-muted-foreground">
        <span>Updating selected requests</span>
        <span>
          {completed} / {total}
        </span>
      </div>
      <Progress value={total ? (completed / total) * 100 : 0} aria-label="Batch request progress" />
    </div>
  );
}
