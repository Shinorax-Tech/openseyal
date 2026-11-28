import { Fragment } from 'react';
import { Pencil, Plus, Trash2 } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import type { AudienceGroupCount } from './api';
import { groupComplete, groupSummary, type AudienceGroup } from './audienceModel';

export function AudienceGroupList({
  everyone,
  groups,
  activeKey,
  adding,
  counts,
  total,
  busy,
  maxGroups,
  onEdit,
  onRemove,
  onAdd,
}: {
  everyone: boolean;
  groups: AudienceGroup[];
  activeKey?: string;
  adding: boolean;
  counts?: AudienceGroupCount[];
  total?: number;
  busy: boolean;
  maxGroups: number;
  onEdit: (key: string) => void;
  onRemove: (key: string) => void;
  onAdd: () => void;
}) {
  return (
    <>
      <h3 className="text-sm font-semibold">Included audiences</h3>
      {everyone ? (
        <p className="mt-3 text-sm">Everyone in the organization</p>
      ) : (
        <>
          {!groups.length && (
            <p className="mt-3 text-xs text-muted-foreground">No groups selected.</p>
          )}
          <div className="mt-2">
            {groups.map((group, index) => {
              const count = counts?.find((entry) => entry.groupIndex === index)?.recipientCount;
              return (
                <Fragment key={group.key}>
                  {index > 0 && (
                    <p className="py-1 text-[10px] font-semibold tracking-wide text-primary">
                      PLUS
                    </p>
                  )}
                  <div
                    className={`border-l-2 py-2 pl-3 ${group.key === activeKey && !adding ? 'border-primary' : 'border-border'}`}
                  >
                    <button
                      type="button"
                      className="w-full text-left text-sm leading-relaxed hover:text-primary"
                      onClick={() => onEdit(group.key)}
                    >
                      {groupSummary(group)}
                    </button>
                    {groupComplete(group) && (
                      <p className="mt-1 text-xs text-muted-foreground">
                        {busy
                          ? 'Updating…'
                          : count === undefined
                            ? 'Count unavailable'
                            : `${count} ${count === 1 ? 'employee' : 'employees'}`}
                      </p>
                    )}

                    <div className="mt-1 flex gap-1">
                      <Button
                        type="button"
                        size="sm"
                        variant="ghost"
                        className="h-6 px-1 text-xs"
                        aria-label={`Edit audience group ${index + 1}`}
                        onClick={() => onEdit(group.key)}
                      >
                        <Pencil className="size-3" />
                        Edit
                      </Button>
                      <Button
                        type="button"
                        size="sm"
                        variant="ghost"
                        className="h-6 px-1 text-xs text-muted-foreground"
                        aria-label={`Remove audience group ${index + 1}`}
                        onClick={() => onRemove(group.key)}
                      >
                        <Trash2 className="size-3" />
                        Remove
                      </Button>
                    </div>
                  </div>
                </Fragment>
              );
            })}
          </div>
          <Button
            type="button"
            variant="ghost"
            size="sm"
            className="mt-3"
            disabled={groups.length >= maxGroups}
            onClick={onAdd}
          >
            <Plus className="size-3.5" />
            Add group
          </Button>
        </>
      )}
      <div className="mt-5 border-t pt-4" aria-live="polite">
        <p className="text-xs text-muted-foreground">Unique recipients</p>
        <p className="mt-1 text-xl font-semibold">{busy ? '…' : (total ?? '-')}</p>
      </div>
    </>
  );
}
