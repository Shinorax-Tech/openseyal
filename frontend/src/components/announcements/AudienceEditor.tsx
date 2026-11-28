import { useState } from 'react';
import { Pencil, Plus, UsersRound } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import type { Announcement, AudienceOptions, EditorInput } from './api';
import { AudienceDialog } from './AudienceDialog';
import { draftInput, groupSummary, initialAudience, type AudienceDraft } from './audienceModel';
import { useAudiencePreview } from './useAudiencePreview';
import { ErrorNotice, useAnnouncementContext } from './shared';

export function AudienceEditor({
  input,
  item,
  onChange,
  options,
  readOnly = false,
}: {
  input: EditorInput;
  item?: Announcement;
  onChange: (input: EditorInput) => void;
  options: AudienceOptions;
  readOnly?: boolean;
}) {
  const { employeeId } = useAnnouncementContext();
  const [selection, setSelection] = useState(() => initialAudience(input, item));
  const [open, setOpen] = useState(false);
  const preview = useAudiencePreview(selection, options, item?.id, !readOnly);
  function apply(draft: AudienceDraft) {
    setSelection(draft);
    onChange({ ...input, ...draftInput(draft) });
    setOpen(false);
  }
  return (
    <section className="space-y-3" aria-label="Announcement audience">
      <div className="flex items-center justify-between gap-2">
        <h3 className="text-sm font-medium">Audience</h3>
        {!readOnly && (
          <Button type="button" variant="ghost" size="sm" onClick={() => setOpen(true)}>
            {selection.everyone || selection.groups.length ? (
              <Pencil className="size-3.5" />
            ) : (
              <Plus className="size-3.5" />
            )}
            {selection.everyone || selection.groups.length ? 'Edit' : 'Choose audience'}
          </Button>
        )}
      </div>
      {selection.everyone ? (
        <p className="text-sm">Everyone in the organization</p>
      ) : selection.groups.length ? (
        <ol className="space-y-2">
          {selection.groups.map((group, index) => (
            <li key={group.key} className="text-sm leading-relaxed">
              {index > 0 && <span className="mr-1 text-xs font-medium text-primary">+</span>}
              {groupSummary(group)}
            </li>
          ))}
        </ol>
      ) : (
        <p className="text-xs text-muted-foreground">No audience selected.</p>
      )}
      {!readOnly && preview.valid && (
        <div className="flex items-center gap-2 text-xs text-muted-foreground">
          <UsersRound className="size-3.5" />
          <span>
            {preview.busy
              ? 'Updating recipients…'
              : preview.data
                ? `${preview.data.recipientCount} unique employees`
                : 'Recipient count unavailable'}
          </span>
        </div>
      )}
      <ErrorNotice error={!readOnly && preview.current ? preview.query.error : null} />
      {open && (
        <AudienceDialog
          initial={selection}
          options={options}
          announcementId={item?.id}
          teamLabel={item && item.authorEmployeeId !== employeeId ? 'Author’s team' : 'My team'}
          onApply={apply}
          onClose={() => setOpen(false)}
        />
      )}
    </section>
  );
}
