import { useState } from 'react';
import {
  ArrowLeft,
  Building2,
  GitBranch,
  Loader2,
  Network,
  Plus,
  UsersRound,
  X,
} from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import {
  DialogFooter,
  DialogBody,
  Dialog,
  DialogContent,
  DialogTitle,
} from '@/components/ui/dialog';
import type { AudienceOptions } from './api';
import {
  groupComplete,
  groupLabels,
  newAudienceGroup,
  type AudienceDraft,
  type GroupKind,
} from './audienceModel';
import { AudienceGroupEditor } from './AudienceGroupEditor';
import { AudienceGroupList } from './AudienceGroupList';
import { AudienceRecipients } from './AudienceRecipients';
import { ErrorNotice } from './shared';
import { useAudiencePreview } from './useAudiencePreview';

const groupIcons = {
  branches: GitBranch,
  departments: Building2,
  designations: Network,
  team: UsersRound,
};

export function AudienceDialog({
  initial,
  options,
  announcementId,
  teamLabel,
  onApply,
  onClose,
}: {
  initial: AudienceDraft;
  options: AudienceOptions;
  announcementId?: string;
  teamLabel: string;
  onApply: (draft: AudienceDraft) => void;
  onClose: () => void;
}) {
  const [draft, setDraft] = useState<AudienceDraft>(() => structuredClone(initial));
  const [activeKey, setActiveKey] = useState(initial.groups[0]?.key);
  const [adding, setAdding] = useState(initial.groups.length === 0);
  const [view, setView] = useState<'build' | 'groups' | 'recipients'>('build');
  const preview = useAudiencePreview(draft, options, announcementId);
  const active = draft.groups.find((group) => group.key === activeKey);
  const incomplete = draft.groups.find((group) => !groupComplete(group));
  const kinds: GroupKind[] = options.canTargetTeamOnly
    ? ['branches', 'departments', 'designations', 'team']
    : ['branches', 'departments', 'designations'];
  function addGroup(kind: GroupKind) {
    const group = newAudienceGroup(kind);
    setDraft((previous) => ({ everyone: false, groups: [...previous.groups, group] }));
    setActiveKey(group.key);
    setAdding(false);
    setView('build');
  }
  function editGroup(key: string) {
    setActiveKey(key);
    setAdding(false);
    setView('build');
  }
  function removeGroup(key: string) {
    const groups = draft.groups.filter((group) => group.key !== key);
    setDraft({ ...draft, groups });
    if (key === activeKey) {
      setActiveKey(groups[0]?.key);
      setAdding(groups.length === 0);
    }
  }
  return (
    <Dialog
      open
      onOpenChange={(open) => {
        if (!open) onClose();
      }}
    >
      <DialogContent layout="wide" showCloseButton={false}>
        <header className="flex shrink-0 items-start justify-between gap-3 border-b px-4 py-4 sm:px-6">
          <div>
            <DialogTitle>Choose audience</DialogTitle>
          </div>
          <Button
            type="button"
            variant="ghost"
            size="icon-sm"
            aria-label="Close audience picker"
            onClick={onClose}
          >
            <X />
          </Button>
        </header>
        <DialogBody className="p-0">
          {options.canTargetAllEmployees && (
            <div
              role="group"
              aria-label="Audience scope"
              className="flex gap-1 border-b px-4 py-3 sm:px-6"
            >
              <Button
                type="button"
                variant={draft.everyone ? 'secondary' : 'ghost'}
                size="sm"
                aria-pressed={draft.everyone}
                onClick={() => setDraft({ ...draft, everyone: true })}
              >
                Everyone
              </Button>
              <Button
                type="button"
                variant={!draft.everyone ? 'secondary' : 'ghost'}
                size="sm"
                aria-pressed={!draft.everyone}
                onClick={() => setDraft({ ...draft, everyone: false })}
              >
                Specific groups
              </Button>
            </div>
          )}
          {!draft.everyone && (
            <nav
              className="flex gap-2 border-b px-4 py-2 md:hidden"
              aria-label="Audience picker views"
            >
              <Button
                type="button"
                variant={view === 'build' ? 'secondary' : 'ghost'}
                size="sm"
                onClick={() => setView('build')}
              >
                Build audience
              </Button>
              <Button
                type="button"
                variant={view === 'groups' ? 'secondary' : 'ghost'}
                size="sm"
                onClick={() => setView('groups')}
              >
                Groups ({draft.groups.length})
              </Button>
            </nav>
          )}
          <div className="grid min-h-0 flex-1 md:grid-cols-[minmax(0,1fr)_20rem]">
            <main
              className={`min-w-0 overflow-y-auto px-4 py-5 sm:px-6 ${view === 'groups' && !draft.everyone ? 'hidden md:block' : ''}`}
            >
              {view === 'recipients' ? (
                <>
                  <Button
                    type="button"
                    variant="ghost"
                    size="sm"
                    className="mb-4"
                    onClick={() => setView('build')}
                  >
                    <ArrowLeft className="size-3.5" />
                    Back to audience
                  </Button>
                  {preview.data ? (
                    <AudienceRecipients
                      key={preview.signature}
                      signature={preview.signature}
                      enabled={!preview.busy}
                    />
                  ) : (
                    <p role="status" className="text-sm text-muted-foreground">
                      {!preview.valid
                        ? 'Incomplete audience'
                        : preview.query.isError
                          ? 'Recipient preview unavailable.'
                          : 'Updating recipients…'}
                    </p>
                  )}
                </>
              ) : draft.everyone ? (
                <div className="space-y-3 py-6">
                  <UsersRound className="size-7 text-primary" />
                  <h3 className="text-base font-semibold">Everyone in the organization</h3>
                </div>
              ) : adding || !active ? (
                <section className="space-y-4">
                  <div>
                    <h3 className="text-base font-semibold">Add group</h3>
                  </div>
                  <div className="divide-y divide-border">
                    {kinds.map((kind) => {
                      const Icon = groupIcons[kind];
                      return (
                        <button
                          key={kind}
                          type="button"
                          className="flex w-full items-center gap-3 py-4 text-left transition-colors hover:bg-muted/40 disabled:opacity-50"
                          disabled={draft.groups.length >= options.maxAudienceGroups}
                          onClick={() => addGroup(kind)}
                        >
                          <Icon className="size-5 shrink-0 text-primary" />
                          <span className="flex-1">
                            <span className="block text-sm font-medium">
                              {kind === 'team' ? teamLabel : groupLabels[kind]}
                            </span>
                          </span>
                          <Plus className="size-4" />
                        </button>
                      );
                    })}
                  </div>
                </section>
              ) : (
                <AudienceGroupEditor
                  key={active.key}
                  group={active}
                  teamLabel={teamLabel}
                  options={options}
                  onChange={(group) =>
                    setDraft({
                      ...draft,
                      groups: draft.groups.map((current) =>
                        current.key === group.key ? group : current,
                      ),
                    })
                  }
                />
              )}
            </main>
            <aside
              aria-label="Selected audience groups"
              className={`min-w-0 overflow-y-auto px-4 py-5 md:border-l ${view === 'groups' && !draft.everyone ? '' : 'hidden md:block'}`}
            >
              <AudienceGroupList
                everyone={draft.everyone}
                groups={draft.groups}
                activeKey={activeKey}
                adding={adding}
                counts={preview.data?.groups}
                total={preview.data?.recipientCount}
                busy={preview.busy}
                maxGroups={options.maxAudienceGroups}
                onEdit={editGroup}
                onRemove={removeGroup}
                onAdd={() => {
                  setAdding(true);
                  setView('build');
                }}
              />
            </aside>
          </div>
        </DialogBody>
        <DialogFooter className="shrink-0 space-y-3 border-t bg-popover px-4 py-3 sm:px-6">
          <ErrorNotice error={preview.current ? preview.query.error : null} />
          {preview.query.isError && preview.current && (
            <Button
              type="button"
              variant="ghost"
              size="sm"
              onClick={() => void preview.query.refetch()}
            >
              Retry recipient count
            </Button>
          )}
          {!preview.valid && draft.groups.length > 0 && !incomplete && (
            <p role="alert" className="text-xs text-destructive">
              Limit: {options.maxAudienceGroups} groups and {options.maxTargetsPerDimension}{' '}
              selections per type.
            </p>
          )}
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div>
              <p role="status" className="text-sm">
                {preview.busy ? (
                  <span className="flex items-center gap-2">
                    <Loader2 className="size-3.5 animate-spin" />
                    Updating recipients…
                  </span>
                ) : preview.data ? (
                  `${preview.data.recipientCount} unique employees`
                ) : (
                  '-'
                )}
              </p>
              <Button
                type="button"
                variant="link"
                size="sm"
                className="h-auto px-0 py-1 text-xs"
                disabled={!preview.data || preview.busy}
                onClick={() => setView('recipients')}
              >
                <UsersRound className="size-3.5" />
                Review recipients
              </Button>
            </div>
            <div className="flex gap-2">
              <Button type="button" variant="ghost" onClick={onClose}>
                Cancel
              </Button>
              <Button
                type="button"
                disabled={
                  !preview.valid ||
                  !preview.current ||
                  !preview.data ||
                  preview.query.isError ||
                  preview.busy
                }
                onClick={() => onApply(draft)}
              >
                Apply audience
              </Button>
            </div>
          </div>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
