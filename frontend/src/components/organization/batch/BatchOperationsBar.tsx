import React from 'react';
import { Trash2, X, CheckSquare } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import type { AccessDecision } from '@/lib/access/permissions';

interface BatchOperationsBarProps {
  selectedCount: number;
  onClearSelection: () => void;
  onOpenBatchDelete?: () => void;
  entityNamePlural?: string;
  maxBatchSize?: number;
  customActions?: React.ReactNode;
  deleteAccess?: AccessDecision;
}

export const BatchOperationsBar: React.FC<BatchOperationsBarProps> = ({
  selectedCount,
  onClearSelection,
  onOpenBatchDelete,
  entityNamePlural = 'items',
  customActions,
  deleteAccess,
}) => {
  if (selectedCount === 0) return null;

  return (
    <div className="pointer-events-none fixed inset-x-0 bottom-6 z-30 flex animate-in justify-center px-4 pb-[env(safe-area-inset-bottom,0px)] duration-200 slide-in-from-bottom-5">
      <div className="pointer-events-auto flex items-center gap-3.5 rounded-2xl border border-border bg-foreground px-4 py-2.5 text-background shadow-xl dark:bg-card dark:text-foreground">
        <div className="flex items-center gap-2 border-r border-background/20 pr-2 dark:border-border">
          <CheckSquare className="h-4 w-4 text-primary" />
          <span className="text-xs font-bold tracking-tight">
            {selectedCount} {entityNamePlural} selected
          </span>
        </div>

        <div className="flex items-center gap-2">
          {customActions}
          {onOpenBatchDelete && (
            <Button
              access={deleteAccess}
              type="button"
              size="xs"
              variant="destructive"
              onClick={onOpenBatchDelete}
              className="h-7 cursor-pointer gap-1.5 text-xs font-semibold"
            >
              <Trash2 className="h-3.5 w-3.5" />
              <span>Delete Selected</span>
            </Button>
          )}

          <Button
            type="button"
            size="xs"
            variant="ghost"
            onClick={onClearSelection}
            className="h-7 cursor-pointer px-2 text-xs text-background/80 hover:text-background dark:text-muted-foreground dark:hover:text-foreground"
          >
            <X className="h-3.5 w-3.5" />
            <span>Clear</span>
          </Button>
        </div>
      </div>
    </div>
  );
};
