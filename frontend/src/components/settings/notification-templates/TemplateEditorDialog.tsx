import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { usePermissions } from '@/hooks/usePermissions';
import { useEffect, useState } from 'react';
import { isAxiosError } from 'axios';
import { useQueryClient } from '@tanstack/react-query';
import { Loader2, Trash2 } from '@/components/ui/icons';
import {
  getSeyalFeaturesNotificationsTemplatesGetTemplateEndpointQueryKey,
  getSeyalFeaturesNotificationsTemplatesGetTemplatesEndpointQueryKey,
  useSeyalFeaturesNotificationsTemplatesGetTemplateEndpoint,
  useSeyalFeaturesNotificationsTemplatesCreateTemplateEndpoint,
  useSeyalFeaturesNotificationsTemplatesUpdateTemplateEndpoint,
  useSeyalFeaturesNotificationsTemplatesDeleteTemplateEndpoint,
} from '@/api/endpoints/notifications-templating/notifications-templating';
import type {
  SeyalFeaturesNotificationsTemplatesTemplateCatalogResponse as Catalog,
  SeyalFeaturesNotificationsTemplatesNotificationTemplateResponse as Template,
  SeyalDomainEnumsNotificationEventType as EventType,
  SeyalDomainEnumsNotificationChannel as Channel,
} from '@/api/models';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import {
  DialogBody,
  DialogGrid,
  DialogFooter,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { toast } from '@/components/ui/toast';
import { getEnumLabel } from '@/schema';
import { getErrorMessage } from '@/lib/errorUtils';
import { TemplatePreview } from './TemplatePreview';
import { TemplateIdentityFields, TemplateMessageFields } from './TemplateEditorFields';
import { templateFieldErrors } from './templateUtils';

interface EditorProps {
  templateId: string | null;
  catalog: Catalog;
  onClose: () => void;
}

export function TemplateEditorDialog({ templateId, catalog, onClose }: EditorProps) {
  const query = useSeyalFeaturesNotificationsTemplatesGetTemplateEndpoint(templateId ?? '', {
    query: { enabled: Boolean(templateId), retry: false, refetchOnWindowFocus: false },
  });
  const [dirty, setDirty] = useState(false);
  const [busy, setBusy] = useState(false);
  const [version, setVersion] = useState(0);
  const status = isAxiosError(query.error) ? query.error.response?.status : undefined;

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: dirty,
    disabled: busy,
    onClose: onClose,
  });
  return (
    <>
      <Dialog open onOpenChange={handleOpenChange}>
        <DialogContent layout="wide">
          <DialogHeader className="shrink-0 border-b p-6 pr-14">
            <DialogTitle>
              {templateId ? 'Notification template' : 'Create notification template'}
            </DialogTitle>
          </DialogHeader>
          {templateId && query.isLoading ? (
            <div role="status" className="flex items-center justify-center gap-2 p-12">
              <Loader2 className="size-5 animate-spin" />
              Loading template…
            </div>
          ) : templateId && query.isError && !query.data ? (
            status === 403 || status === 404 ? (
              <p role="alert" className="p-8 text-sm text-muted-foreground">
                {status === 404
                  ? 'This template is no longer available.'
                  : 'You do not have access to this template.'}
              </p>
            ) : (
              <NetworkUnavailable onRetry={() => void query.refetch()} />
            )
          ) : !templateId || query.data ? (
            <TemplateEditorForm
              key={`${templateId ?? 'new'}-${version}`}
              template={templateId ? query.data : undefined}
              catalog={catalog}
              onDirtyChange={setDirty}
              onBusyChange={setBusy}
              onClose={requestClose}
              onSaved={onClose}
              onReload={async () => {
                const result = await query.refetch();
                if (result.isError) throw result.error;
                setVersion((value) => value + 1);
              }}
            />
          ) : null}
          {discardDialog}
        </DialogContent>
      </Dialog>
    </>
  );
}

interface FormProps {
  template?: Template;
  catalog: Catalog;
  onDirtyChange: (value: boolean) => void;
  onBusyChange: (value: boolean) => void;
  onClose: () => void;
  onSaved: () => void;
  onReload: () => Promise<void>;
}

function TemplateEditorForm({
  template: incomingTemplate,
  catalog,
  onDirtyChange,
  onBusyChange,
  onClose,
  onSaved,
  onReload,
}: FormProps) {
  const [template] = useState(incomingTemplate);
  const client = useQueryClient();
  const [eventType, setEventType] = useState<EventType | ''>(template?.eventType ?? '');
  const [channel, setChannel] = useState<Channel | ''>(template?.channel ?? '');
  const [scope, setScope] = useState(
    template
      ? template.branchId
        ? 'branch'
        : 'organization'
      : catalog.canManageOrganization
        ? 'organization'
        : 'branch',
  );
  const { check } = usePermissions();
  const [branchId, setBranchId] = useState<string | null>(template?.branchId ?? null);
  const [subjectTemplate, setSubject] = useState(template?.subjectTemplate ?? '');
  const [bodyTemplate, setBody] = useState(template?.bodyTemplate ?? '');
  const [confirmation, setConfirmation] = useState<'defaults' | 'delete' | 'reload' | null>(null);
  const [conflict, setConflict] = useState(false);
  const [unavailable, setUnavailable] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const [reloading, setReloading] = useState(false);
  const definition = catalog.events.find((event) => event.eventType === eventType);
  const canEdit = !template || Boolean(template.branchId) || catalog.canManageOrganization;
  const token = template?.concurrencyToken;
  const request = { headers: { 'If-Match': token ? `"${token.replace(/^"|"$/g, '')}"` : '' } };
  const createMutation = useSeyalFeaturesNotificationsTemplatesCreateTemplateEndpoint();
  const updateMutation = useSeyalFeaturesNotificationsTemplatesUpdateTemplateEndpoint({ request });
  const deleteMutation = useSeyalFeaturesNotificationsTemplatesDeleteTemplateEndpoint({ request });
  const busy =
    createMutation.isPending || updateMutation.isPending || deleteMutation.isPending || reloading;
  const dirty =
    subjectTemplate !== (template?.subjectTemplate ?? '') ||
    bodyTemplate !== (template?.bodyTemplate ?? '') ||
    (!template && Boolean(eventType || channel || branchId));
  const valid = Boolean(
    eventType &&
    channel &&
    subjectTemplate.trim() &&
    bodyTemplate.trim() &&
    (scope === 'organization' || branchId),
  );
  const disabled = busy || conflict || unavailable || !canEdit || Boolean(template && !token);

  useEffect(() => {
    onDirtyChange(dirty);
  }, [dirty, onDirtyChange]);
  useEffect(() => {
    onBusyChange(busy);
  }, [busy, onBusyChange]);
  useEffect(() => {
    if (!dirty) return;
    const beforeUnload = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      event.returnValue = '';
    };
    window.addEventListener('beforeunload', beforeUnload);
    return () => window.removeEventListener('beforeunload', beforeUnload);
  }, [dirty]);

  const reportError = (failure: unknown) => {
    setFieldErrors(templateFieldErrors(failure));
    const status = isAxiosError(failure) ? failure.response?.status : undefined;
    if (status === 412) {
      setConflict(true);
      setError('This template changed elsewhere. Reload the latest version before saving again.');
    } else if (status === 409)
      setError(
        'A template already exists for this event, channel, and scope. Edit that template or choose a different combination.',
      );
    else if (status === 404) {
      setUnavailable(true);
      setError('This template is no longer available.');
    } else if (status === 403) {
      setUnavailable(true);
      setError('You do not have permission to change this template.');
    } else setError(getErrorMessage(failure, 'Could not save this template.'));
  };
  const invalidateList = () =>
    client.invalidateQueries({
      queryKey: getSeyalFeaturesNotificationsTemplatesGetTemplatesEndpointQueryKey(),
    });
  const save = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!check('notification_templates.manage', { branchId, global: !branchId }).allowed) return;
    if (!valid || disabled || !eventType || !channel) return;
    setError(null);
    setFieldErrors({});
    try {
      if (template?.id) {
        const updated = await updateMutation.mutateAsync({
          id: template.id,
          data: { subjectTemplate, bodyTemplate },
        });
        client.setQueryData(
          getSeyalFeaturesNotificationsTemplatesGetTemplateEndpointQueryKey(template.id),
          updated,
        );
      } else {
        await createMutation.mutateAsync({
          data: {
            eventType,
            channel,
            branchId: scope === 'organization' ? null : branchId,
            subjectTemplate,
            bodyTemplate,
          },
        });
      }
      void invalidateList();
      toast.add({ title: template ? 'Template updated' : 'Template created', type: 'success' });
      onSaved();
    } catch (failure) {
      reportError(failure);
    }
  };
  const remove = async () => {
    if (!template?.id || disabled) return;
    try {
      await deleteMutation.mutateAsync({ id: template.id });
      client.removeQueries({
        queryKey: getSeyalFeaturesNotificationsTemplatesGetTemplateEndpointQueryKey(template.id),
      });
      void invalidateList();
      toast.add({ title: 'Template deleted', type: 'success' });
      onSaved();
    } catch (failure) {
      reportError(failure);
    }
  };
  const applyDefault = () => {
    if (definition) {
      setSubject(definition.defaultSubjectTemplate);
      setBody(definition.defaultBodyTemplate);
    }
  };

  return (
    <>
      <form onSubmit={(event) => void save(event)} className="dialog-form">
        <DialogBody className="space-y-5 p-6">
          {!canEdit && (
            <p className="rounded-lg bg-muted p-3 text-sm">
              This organization-wide template is read-only. Create a branch template to override it.
            </p>
          )}
          {error && (
            <div
              role="alert"
              className="space-y-2 rounded-lg border border-destructive/30 bg-destructive/5 p-3 text-sm text-destructive"
            >
              <p>{error}</p>
              {conflict && (
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() => setConfirmation('reload')}
                >
                  Reload latest
                </Button>
              )}
            </div>
          )}
          <TemplateIdentityFields
            template={template}
            canManageOrganization={catalog.canManageOrganization}
            busy={busy}
            eventType={eventType}
            channel={channel}
            scope={scope}
            branchId={branchId}
            setEventType={setEventType}
            setChannel={setChannel}
            setScope={setScope}
            setBranchId={setBranchId}
            fieldErrors={fieldErrors}
          />
          {definition?.organizationOnly && (
            <p className="text-xs text-muted-foreground">
              This event uses organization-wide templates. Branch templates for this event are
              stored but are not used for delivery.
            </p>
          )}
          {definition && channel && !definition.deliverableChannels.includes(channel) && (
            <p className="rounded-lg bg-muted p-3 text-sm">
              {getEnumLabel('NotificationTemplates', 'channel', channel)} delivery is not available
              for this event. You can save this template for future use.
            </p>
          )}
          <DialogGrid columns={2} className="gap-6">
            <TemplateMessageFields
              definition={definition}
              disabled={disabled}
              subjectTemplate={subjectTemplate}
              bodyTemplate={bodyTemplate}
              setSubject={setSubject}
              setBody={setBody}
              fieldErrors={fieldErrors}
              onDefault={() => {
                if (subjectTemplate || bodyTemplate) setConfirmation('defaults');
                else applyDefault();
              }}
            />
            {definition && eventType && channel ? (
              <TemplatePreview
                key={eventType}
                definition={definition}
                draft={{
                  eventType,
                  channel,
                  branchId: scope === 'organization' ? null : branchId,
                  subjectTemplate,
                  bodyTemplate,
                }}
                disabled={
                  !valid || busy || (scope === 'organization' && !catalog.canManageOrganization)
                }
              />
            ) : (
              <p className="p-4 text-sm text-muted-foreground">
                Select an event and channel to preview your message.
              </p>
            )}
          </DialogGrid>
        </DialogBody>
        <DialogFooter className="justify-between gap-3">
          <div>
            {template && canEdit && (
              <Button
                type="button"
                variant="ghost"
                className="text-destructive"
                disabled={disabled}
                onClick={() => setConfirmation('delete')}
              >
                <Trash2 className="size-4" />
                Delete
              </Button>
            )}
          </div>
          <div className="flex gap-2">
            <Button type="button" variant="outline" disabled={busy} onClick={onClose}>
              Cancel
            </Button>
            <Button
              access={check('notification_templates.manage', { branchId, global: !branchId })}
              type="submit"
              disabled={!valid || disabled || (Boolean(template) && !dirty)}
            >
              {busy && <Loader2 className="size-4 animate-spin" />}Save template
            </Button>
          </div>
        </DialogFooter>
      </form>
      <ConfirmDialog
        open={confirmation !== null}
        onOpenChange={(open) => {
          if (!open) setConfirmation(null);
        }}
        title={
          confirmation === 'delete'
            ? 'Delete template?'
            : confirmation === 'reload'
              ? 'Reload latest template?'
              : 'Use built-in default?'
        }
        description={
          confirmation === 'delete'
            ? `Delete the ${getEnumLabel('NotificationTemplates', 'eventType', eventType)} template for ${getEnumLabel('NotificationTemplates', 'channel', channel)} (${template?.branchName ?? 'organization-wide'})? The organization template or built-in message will apply afterward.`
            : confirmation === 'reload'
              ? 'Your unsaved changes will be discarded and replaced with the latest saved template.'
              : 'This replaces your current subject and body. Save the template to apply the change.'
        }
        confirmLabel={
          confirmation === 'delete'
            ? 'Delete template'
            : confirmation === 'reload'
              ? 'Reload latest'
              : 'Replace message'
        }
        onConfirm={async () => {
          if (confirmation === 'delete') await remove();
          else if (confirmation === 'reload') {
            setReloading(true);
            try {
              await onReload();
            } catch (failure) {
              reportError(failure);
            } finally {
              setReloading(false);
            }
          } else applyDefault();
        }}
        isLoading={busy}
      />
    </>
  );
}
