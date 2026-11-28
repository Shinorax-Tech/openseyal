import { DialogGrid } from '@/components/ui/dialog';
import { useRef } from 'react';
import type {
  SeyalDomainEnumsNotificationEventType as EventType,
  SeyalDomainEnumsNotificationChannel as Channel,
  SeyalFeaturesNotificationsTemplatesNotificationTemplateResponse as Template,
  SeyalFeaturesNotificationsTemplatesTemplateEventDefinition as EventDefinition,
} from '@/api/models';
import { SearchSelect } from '@/components/common/SearchSelect';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { getFieldOptions } from '@/schema';
import { loadTemplateBranches } from './templateUtils';

function fieldError(errors: Record<string, string>, field: string) {
  return errors[field] ? (
    <p role="alert" className="text-xs text-destructive">
      {errors[field]}
    </p>
  ) : null;
}

export function TemplateIdentityFields({
  template,
  canManageOrganization,
  busy,
  eventType,
  channel,
  scope,
  branchId,
  setEventType,
  setChannel,
  setScope,
  setBranchId,
  fieldErrors,
}: {
  template?: Template;
  canManageOrganization: boolean;
  busy: boolean;
  eventType: EventType | '';
  channel: Channel | '';
  scope: string;
  branchId: string | null;
  setEventType: (value: EventType | '') => void;
  setChannel: (value: Channel | '') => void;
  setScope: (value: string) => void;
  setBranchId: (value: string | null) => void;
  fieldErrors: Record<string, string>;
}) {
  const eventOptions = getFieldOptions('NotificationTemplates', 'eventType');
  const channelOptions = getFieldOptions('NotificationTemplates', 'channel');
  return (
    <>
      <DialogGrid columns={3} className="gap-4">
        <div className="space-y-2">
          <Label htmlFor="template-event">Event</Label>
          <Select
            value={eventType}
            disabled={Boolean(template) || busy}
            onValueChange={(value) => setEventType((value ?? '') as EventType | '')}
          >
            <SelectTrigger id="template-event" className="w-full">
              <SelectValue placeholder="Select event">
                {eventOptions.find((option) => option.value === eventType)?.label}
              </SelectValue>
            </SelectTrigger>
            <SelectContent>
              {eventOptions.map((option) => (
                <SelectItem key={option.value} value={option.value}>
                  {option.label}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
          {fieldError(fieldErrors, 'eventType')}
        </div>
        <div className="space-y-2">
          <Label htmlFor="template-channel">Channel</Label>
          <Select
            value={channel}
            disabled={Boolean(template) || busy}
            onValueChange={(value) => setChannel((value ?? '') as Channel | '')}
          >
            <SelectTrigger id="template-channel" className="w-full">
              <SelectValue placeholder="Select channel">
                {channelOptions.find((option) => option.value === channel)?.label}
              </SelectValue>
            </SelectTrigger>
            <SelectContent>
              {channelOptions.map((option) => (
                <SelectItem key={option.value} value={option.value}>
                  {option.label}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
          {fieldError(fieldErrors, 'channel')}
        </div>
        <div className="space-y-2">
          <Label htmlFor="template-scope">Scope</Label>
          <Select
            value={scope}
            disabled={Boolean(template) || busy || !canManageOrganization}
            onValueChange={(value) => {
              if (value) setScope(value);
            }}
          >
            <SelectTrigger id="template-scope" className="w-full">
              <SelectValue>{scope === 'organization' ? 'Organization-wide' : 'Branch'}</SelectValue>
            </SelectTrigger>
            <SelectContent>
              {canManageOrganization && (
                <SelectItem value="organization">Organization-wide</SelectItem>
              )}
              <SelectItem value="branch">Branch</SelectItem>
            </SelectContent>
          </Select>
        </div>
      </DialogGrid>
      {scope === 'branch' && (
        <div className="space-y-2">
          <Label htmlFor="template-branch">Branch</Label>
          <SearchSelect
            id="template-branch"
            value={branchId}
            onValueChange={setBranchId}
            loadOptions={loadTemplateBranches}
            initialOption={
              template?.branchId
                ? { value: template.branchId, label: template.branchName ?? 'Selected branch' }
                : undefined
            }
            disabled={Boolean(template) || busy}
            placeholder="Select branch"
          />
          {fieldError(fieldErrors, 'branchId')}
        </div>
      )}
    </>
  );
}

export function TemplateMessageFields({
  definition,
  disabled,
  subjectTemplate,
  bodyTemplate,
  setSubject,
  setBody,
  onDefault,
  fieldErrors,
}: {
  definition?: EventDefinition;
  disabled: boolean;
  subjectTemplate: string;
  bodyTemplate: string;
  setSubject: (value: string) => void;
  setBody: (value: string) => void;
  onDefault: () => void;
  fieldErrors: Record<string, string>;
}) {
  const subjectRef = useRef<HTMLInputElement>(null);
  const bodyRef = useRef<HTMLTextAreaElement>(null);
  const lastField = useRef<'subject' | 'body'>('body');
  const insertVariable = (name: string) => {
    const target = lastField.current === 'subject' ? subjectRef.current : bodyRef.current;
    if (!target || disabled) return;
    const text = `{{ ${name} }}`;
    const start = target.selectionStart ?? target.value.length;
    const end = target.selectionEnd ?? start;
    const next = target.value.slice(0, start) + text + target.value.slice(end);
    if (lastField.current === 'subject') setSubject(next);
    else setBody(next);
    requestAnimationFrame(() => {
      target.focus();
      target.setSelectionRange(start + text.length, start + text.length);
    });
  };
  return (
    <section className="space-y-4">
      <div className="flex items-center justify-between gap-2">
        <h3 className="font-semibold">Message</h3>
        <Button
          type="button"
          variant="ghost"
          size="sm"
          disabled={!definition || disabled}
          onClick={onDefault}
        >
          Use built-in default
        </Button>
      </div>
      <div className="space-y-2">
        <Label htmlFor="template-subject">Subject</Label>
        <Input
          ref={subjectRef}
          id="template-subject"
          value={subjectTemplate}
          onFocus={() => {
            lastField.current = 'subject';
          }}
          onChange={(e) => setSubject(e.target.value)}
          required
          maxLength={256}
          readOnly={disabled}
          aria-invalid={Boolean(fieldErrors.subjectTemplate)}
        />
        {fieldError(fieldErrors, 'subjectTemplate')}
        <p className="text-xs text-muted-foreground">
          {subjectTemplate.length}/256 characters. Delivered subjects use up to 200.
        </p>
      </div>
      <div className="space-y-2">
        <Label htmlFor="template-body">Body</Label>
        <Textarea
          ref={bodyRef}
          id="template-body"
          value={bodyTemplate}
          onFocus={() => {
            lastField.current = 'body';
          }}
          onChange={(e) => setBody(e.target.value)}
          required
          readOnly={disabled}
          aria-invalid={Boolean(fieldErrors.bodyTemplate)}
          className="min-h-64 font-mono text-xs"
        />
        {fieldError(fieldErrors, 'bodyTemplate')}
        <p className="text-xs text-muted-foreground">
          Use Liquid variables and conditions. Email bodies support HTML.
        </p>
      </div>
      {definition && (
        <div className="space-y-2">
          <h4 className="text-sm font-medium">Available variables</h4>
          <div className="flex flex-wrap gap-1.5">
            {definition.variables.map((variable) => (
              <Button
                key={variable.name}
                type="button"
                variant="outline"
                size="sm"
                className="h-7 font-mono text-xs"
                disabled={disabled}
                onClick={() => insertVariable(variable.name)}
              >
                {variable.name}
              </Button>
            ))}
          </div>
        </div>
      )}
    </section>
  );
}
