import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { capability } from '@/lib/access/permissions';
import { useTabState } from '@/hooks/useTabState';
import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { toast } from '@/components/ui/toast';
import { PageTabs } from '@/components/common/PageTabs';
import { PageHeader } from '@/components/common/PageHeader';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { getEnumLabel } from '@/schema';
import {
  archiveAnnouncement,
  cancelSchedule,
  createDraft,
  deleteAnnouncement,
  getManagementItem,
  publishAnnouncement,
  updateAnnouncement,
  Status,
  PublicationFailure,
  type Announcement,
  type AudienceOptions,
  type EditorInput,
} from './api';
import { displayTime, toAudience, toEditor, validateInput } from './model';
import {
  ErrorNotice,
  requestHeaders,
  statusOf,
  useAnnouncementContext,
  useOperation,
} from './shared';
import { EditorFields } from './EditorFields';
import { AnnouncementReport } from './AnnouncementReport';

export function PublisherEditor() {
  const { id } = useParams();
  const { scope, enabled, manage, options } = useAnnouncementContext();
  const query = useQuery({
    queryKey: [...scope, 'management', 'detail', id],
    queryFn: ({ signal }) => getManagementItem(id!, undefined, signal),
    enabled: enabled && manage && Boolean(id),
    retry: false,
  });
  if (!manage && !query.data) return <div className="p-6">Publisher access is unavailable.</div>;
  if (options.isPending || (id && query.isPending))
    return <div className="p-6">Loading editor…</div>;
  if (!options.data)
    return (
      <div className="space-y-3 p-6">
        <ErrorNotice error={options.error} />
        <div className="flex gap-2">
          <Button
            variant="outline"
            disabled={options.isFetching}
            onClick={() => void options.refetch()}
          >
            {options.isFetching ? 'Loading…' : 'Retry'}
          </Button>
          <Button variant="ghost" nativeButton={false} render={<Link to="/announcements" />}>
            Back to announcements
          </Button>
        </div>
      </div>
    );
  if (!id && !options.data.canCreate)
    return <div className="p-6">Publisher access is unavailable.</div>;
  if (id && !query.data)
    return (
      <div className="space-y-3 p-6">
        <Link to="/announcements/publisher">← Publisher workspace</Link>
        <ErrorNotice error={query.error} />
      </div>
    );
  return <Editor key={id ?? 'new'} initial={query.data} options={options.data} />;
}

function Editor({ initial, options }: { initial?: Announcement; options: AudienceOptions }) {
  const { scope, manage } = useAnnouncementContext();
  const client = useQueryClient();
  const navigate = useNavigate();
  const [item, setItem] = useState(initial);
  const [input, setInput] = useState<EditorInput>(() => toEditor(initial));
  const [revision, setRevision] = useState(0);
  const [conflict, setConflict] = useState(false);
  const [unavailable, setUnavailable] = useState(false);
  const [params, setSearchParams] = useSearchParams();
  const legacyReport = params.get('report');
  const section = useTabState({
    storageKey: 'announcement-detail',
    tabs: item?.capabilities?.canViewStatistics ? ['details', 'report'] : ['details'],
    defaultTab: 'details',
    requestedTab: legacyReport === '1' ? 'report' : legacyReport === '0' ? 'details' : null,
    enabled: Boolean(item),
  });
  const reportOpen = section === 'report';
  function toggleReport() {
    setSearchParams(
      (previous) => {
        const next = new URLSearchParams(previous);
        next.set('tab', reportOpen ? 'details' : 'report');
        next.delete('page');
        return next;
      },
      { replace: true },
    );
  }
  const [confirm, setConfirm] = useState<'archive' | 'delete' | null>(null);
  const operation = useOperation();
  const scheduled = item?.status === Status.Scheduled;
  const key = [...scope, 'management', 'detail', item?.id];
  const detail = useQuery({
    queryKey: key,
    queryFn: ({ signal }) => getManagementItem(item!.id!, undefined, signal),
    enabled: manage && Boolean(item?.id) && !unavailable,
    refetchInterval: scheduled ? 45_000 : false,
    retry: false,
  });
  const latest = useRef(item);
  latest.current = item;
  useEffect(() => {
    if (!detail.data) return;
    if (detail.data.concurrencyToken !== latest.current?.concurrencyToken) {
      setItem(detail.data);
      setConflict(true);
    }
  }, [detail.data]);
  useEffect(() => {
    if ([403, 404].includes(statusOf(detail.error) ?? 0)) {
      setUnavailable(true);
      void client.invalidateQueries({ queryKey: [...scope, 'management', 'list'] });
      void client.invalidateQueries({ queryKey: [...scope, 'employee'] });
      void client.invalidateQueries({ queryKey: [...scope, 'options'] });
      void client.invalidateQueries({ queryKey: [...scope, 'audience'] });
      void client.invalidateQueries({ queryKey: ['/api/v1/me'] });
    }
  }, [detail.error, client, scope]);
  function replace(resource: Announcement) {
    setItem(resource);
    latest.current = resource;
    setInput(toEditor(resource));
    setConflict(false);
    setRevision((value) => value + 1);
    client.setQueryData([...scope, 'management', 'detail', resource.id], resource);
  }
  async function invalidate() {
    await client.invalidateQueries({ queryKey: scope });
  }
  async function recover(error: unknown) {
    const status = statusOf(error);
    if ([409, 412].includes(status ?? 0) && latest.current?.id) {
      setConflict(true);
      const resourceId = latest.current.id!;
      try {
        const fresh = await client.fetchQuery({
          queryKey: [...scope, 'management', 'detail', resourceId],
          queryFn: ({ signal }) => getManagementItem(resourceId, undefined, signal),
          staleTime: 0,
        });
        setItem(fresh);
        latest.current = fresh;
      } catch (refreshError) {
        if ([403, 404].includes(statusOf(refreshError) ?? 0)) setUnavailable(true);
      }
    }
    if ([403, 404].includes(status ?? 0)) {
      setUnavailable(true);
      await client.invalidateQueries({ queryKey: [...scope, 'management', 'list'] });
      await client.invalidateQueries({ queryKey: [...scope, 'employee'] });
      await client.invalidateQueries({ queryKey: [...scope, 'options'] });
      await client.invalidateQueries({ queryKey: [...scope, 'audience'] });
      await client.invalidateQueries({ queryKey: ['/api/v1/me'] });
    }
  }
  const caps = item?.capabilities;
  const published = item?.status === Status.Published;
  const archived = item?.status === Status.Archived;
  const canEdit = manage && !unavailable && !archived && (!item || caps?.canEdit);
  const locked = operation.locked || conflict || unavailable || !manage;
  function change(next: EditorInput) {
    setInput(next);
  }
  function save(publish: boolean) {
    if (item && !item.concurrencyToken) {
      toast.add({ title: 'Reload the announcement before saving.', type: 'error' });
      return;
    }
    const payload: EditorInput = {
      ...input,
      ...toAudience(input),
      ...(published
        ? {
            requiresAcknowledgment: item?.requiresAcknowledgment,
            targetAllEmployees: item?.targetAllEmployees,
            audienceGroups: toEditor(item).audienceGroups,
            scheduledFor: null,
          }
        : {}),
    };
    const validation = validateInput(payload, item?.status);
    if (validation) {
      toast.add({ title: validation, type: 'error' });
      return;
    }
    if (
      (payload.title?.length ?? 0) > options.titleMaxLength ||
      (payload.content?.length ?? 0) > options.contentMaxLength
    ) {
      toast.add({ title: 'The title or content exceeds the allowed length.', type: 'error' });
      return;
    }
    const original = item;
    const saveHeaders = requestHeaders(original?.concurrencyToken);
    const publishHeaders = requestHeaders();
    let saved: Announcement | undefined;
    void operation.run(async () => {
      try {
        if (!saved) {
          saved = original?.id
            ? await updateAnnouncement(original.id, payload, saveHeaders)
            : await createDraft(payload, saveHeaders);
          replace(saved);
          // The saved draft remains available if the following publication fails.
          await invalidate();
        }
        if (publish) {
          if (!saved.capabilities?.canPublish)
            throw new Error('This draft can no longer be published.');
          if (!saved.id || !saved.concurrencyToken)
            throw new Error('Reload the saved draft before publishing.');
          publishHeaders.headers = {
            ...publishHeaders.headers,
            'If-Match': `"${saved.concurrencyToken}"`,
          };
          const result = await publishAnnouncement(
            saved.id,
            { scheduledFor: payload.scheduledFor ?? null },
            publishHeaders,
          );
          replace(result);
          await invalidate();
          toast.add({
            title: getEnumLabel('Announcements', 'status', result.status ?? ''),
            type: 'success',
          });
        } else
          toast.add({
            title: getEnumLabel('Announcements', 'status', saved.status ?? ''),
            type: 'success',
          });
        if (!original?.id && saved.id)
          navigate(`/announcements/publisher/${saved.id}`, { replace: true });
      } catch (error) {
        await recover(error);
        throw error;
      }
    });
  }
  function lifecycle(action: 'cancel' | 'archive' | 'delete') {
    if (!item?.id || !item.concurrencyToken) return;
    const resource = item;
    const headers = requestHeaders(resource.concurrencyToken);
    setConfirm(null);
    void operation.run(async () => {
      try {
        if (action === 'delete') {
          await deleteAnnouncement(resource.id!, headers);
          client.removeQueries({ queryKey: [...scope, 'management', 'detail', resource.id] });
          client.removeQueries({ queryKey: [...scope, 'reports', resource.id] });
          client.removeQueries({ queryKey: [...scope, 'employee', 'detail', resource.id] });
          await invalidate();
          navigate('/announcements/publisher');
          return;
        }
        const result = await (action === 'cancel' ? cancelSchedule : archiveAnnouncement)(
          resource.id!,
          headers,
        );
        replace(result);
        await invalidate();
        toast.add({
          title: getEnumLabel('Announcements', 'status', result.status ?? ''),
          type: 'success',
        });
      } catch (error) {
        await recover(error);
        throw error;
      }
    });
  }
  return (
    <div className="w-full space-y-4 pt-2">
      <PageHeader
        title={item ? (item.title ?? 'Announcement') : 'Write an announcement'}
        actions={
          <>
            <PageHeaderButton
              variant="outline"
              nativeButton={false}
              render={<Link to="/announcements/publisher" />}
            >
              Back to posts
            </PageHeaderButton>
            <>
              {!unavailable && manage && (
                <PageHeaderButton
                  type="button"
                  variant="outline"
                  disabled={locked}
                  access={capability(caps?.canCancelSchedule)}
                  onClick={() => lifecycle('cancel')}
                >
                  Cancel schedule
                </PageHeaderButton>
              )}
              {!unavailable && manage && (
                <PageHeaderButton
                  type="button"
                  variant="outline"
                  disabled={locked}
                  access={capability(caps?.canArchive)}
                  onClick={() => setConfirm('archive')}
                >
                  Archive
                </PageHeaderButton>
              )}
              {!unavailable && manage && (
                <PageHeaderButton
                  type="button"
                  variant="destructive"
                  disabled={locked}
                  access={capability(caps?.canDelete)}
                  onClick={() => setConfirm('delete')}
                >
                  Delete
                </PageHeaderButton>
              )}
              {!reportOpen && (
                <PageHeaderButton
                  type="submit"
                  access={capability(Boolean(canEdit))}
                  form="announcement-editor"
                  variant={!item || caps?.canPublish ? 'outline' : 'default'}
                  disabled={locked}
                >
                  Save {item ? 'changes' : 'draft'}
                </PageHeaderButton>
              )}
              {!unavailable && manage && !reportOpen && (
                <PageHeaderButton
                  type="button"
                  disabled={locked || !canEdit}
                  access={capability(!item || caps?.canPublish)}
                  onClick={() => save(true)}
                >
                  {input.scheduledFor ? 'Schedule announcement' : 'Publish announcement'}
                </PageHeaderButton>
              )}
            </>
          </>
        }
      />
      {item && caps?.canViewStatistics && !unavailable && manage && (
        <PageTabs
          value={reportOpen ? 'report' : 'details'}
          tabs={[
            { value: 'details', label: 'Details' },
            { value: 'report', label: 'Reporting' },
          ]}
          onValueChange={(value) => {
            if ((value === 'report') !== reportOpen) toggleReport();
          }}
        />
      )}
      {item && !reportOpen && (
        <p className="text-sm text-muted-foreground">
          {getEnumLabel('Announcements', 'status', item.status ?? '')} · {item.authorName}
          {(item.authorDesignationName || item.authorDepartmentName) &&
            ` · ${[item.authorDesignationName, item.authorDepartmentName].filter(Boolean).join(' · ')}`}
          {item.scheduledFor && ` · Scheduled ${displayTime(item.scheduledFor)}`}
          {item.expiresAt &&
            ` · ${Date.parse(item.expiresAt) <= Date.now() ? 'Expired' : 'Expires'} ${displayTime(item.expiresAt)}`}
        </p>
      )}
      {item?.publicationFailure && (
        <p
          role="alert"
          className="rounded-xl border border-warning/20 bg-warning-soft p-3 text-sm text-warning"
        >
          {item.publicationFailure === PublicationFailure.AuthorityRevoked
            ? 'Publishing authority changed. A global announcement manager may need to handle this draft.'
            : item.publicationFailure === PublicationFailure.InvalidAudience
              ? 'Review unavailable or invalid audience selections before publishing.'
              : 'Choose a new expiry and schedule before publishing.'}
        </p>
      )}
      {(unavailable || !manage) && (
        <p role="alert">
          This announcement is no longer available for management. Your text remains below for
          copying.
        </p>
      )}
      {conflict && (
        <div
          role="alert"
          className="space-y-2 rounded-xl border border-warning/20 bg-warning-soft p-3 text-sm text-warning"
        >
          <p>
            The announcement changed. Your text is preserved below. Copy any changes you want to
            keep, then load the latest version before saving.
          </p>
          <Button
            variant="outline"
            disabled={operation.locked}
            onClick={() => {
              if (detail.data) replace(detail.data);
            }}
          >
            Load latest version
          </Button>
        </div>
      )}
      {operation.feedback}
      <ErrorNotice error={detail.error} />
      <form
        id="announcement-editor"
        hidden={reportOpen && Boolean(caps?.canViewStatistics) && !unavailable && manage}
        className="space-y-5"
        onSubmit={(event) => {
          event.preventDefault();
          if (!locked && canEdit) save(false);
        }}
      >
        <EditorFields
          input={input}
          item={item}
          options={options}
          onChange={change}
          busy={operation.locked}
          readOnly={conflict || !canEdit}
          revision={revision}
        />
      </form>
      {item?.id && !initial && (
        <p className="text-sm">
          Draft saved.{' '}
          <Link className="text-primary underline" to={`/announcements/publisher/${item.id}`}>
            Open saved draft
          </Link>
        </p>
      )}
      {reportOpen && item && caps?.canViewStatistics && !unavailable && manage && (
        <AnnouncementReport item={item} />
      )}
      <ConfirmDialog
        open={confirm != null}
        onOpenChange={(open) => {
          if (!open) setConfirm(null);
        }}
        title={confirm === 'delete' ? 'Delete announcement?' : 'Archive announcement?'}
        description={
          confirm === 'delete'
            ? 'This permanently deletes the announcement.'
            : 'Employees will lose access and any pending publication will be canceled.'
        }
        confirmLabel={confirm === 'delete' ? 'Delete' : 'Archive'}
        onConfirm={() => {
          if (confirm) lifecycle(confirm);
        }}
      />
    </div>
  );
}
