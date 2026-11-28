import { Checkbox } from '@/components/ui/checkbox';
import { Input } from '@/components/ui/input';
import { Textarea } from '@/components/ui/textarea';
import { FilterSelect } from '@/components/common/filters/FilterSelect';
import { getFieldOptions } from '@/schema';
import { Status, type Announcement, type AudienceOptions, type EditorInput } from './api';
import { localDateTime, timezone } from './model';
import { AudienceEditor } from './AudienceEditor';
import { MarkdownContent } from './shared';

export function EditorFields({
  input,
  item,
  options,
  onChange: change,
  busy,
  readOnly,
  revision,
}: {
  input: EditorInput;
  item?: Announcement;
  options: AudienceOptions;
  onChange: (input: EditorInput) => void;
  busy: boolean;
  readOnly: boolean;
  revision: number;
}) {
  const published = item?.status === Status.Published;
  return (
    <fieldset
      disabled={busy}
      className="grid min-w-0 gap-6 lg:grid-cols-[minmax(0,1fr)_22rem] xl:grid-cols-[minmax(0,1fr)_26rem]"
    >
      <section aria-label="Announcement content" className="min-w-0 space-y-4">
        <label className="block space-y-2 text-sm">
          <span>Title</span>
          <Input
            className="h-12 text-lg md:text-lg"
            readOnly={readOnly}
            required
            placeholder="Give your announcement a title"
            maxLength={options.titleMaxLength}
            value={input.title ?? ''}
            onChange={(event) => change({ ...input, title: event.target.value })}
          />
        </label>
        <label className="block space-y-2 text-sm">
          <span>Message</span>
          <Textarea
            className="min-h-80 resize-y lg:min-h-[calc(100dvh-22rem)]"
            placeholder="What would you like to share?"
            readOnly={readOnly}
            required
            maxLength={options.contentMaxLength}
            value={input.content ?? ''}
            onChange={(event) => change({ ...input, content: event.target.value })}
          />
        </label>
        <details className="py-2">
          <summary className="cursor-pointer text-sm font-medium">Preview message</summary>
          <div className="mt-3 select-text">
            <MarkdownContent content={input.content} />
          </div>
        </details>
      </section>
      <fieldset
        disabled={readOnly}
        aria-label="Publishing settings"
        className="min-w-0 space-y-5 lg:border-l lg:pl-6"
      >
        <div className="space-y-2">
          <p className="text-sm font-medium">Priority</p>
          <FilterSelect
            value={input.priority ?? ''}
            onValueChange={(value) =>
              change({
                ...input,
                priority: getFieldOptions('Announcements', 'priority').some(
                  (option) => option.value === value,
                )
                  ? (value as EditorInput['priority'])
                  : input.priority,
              })
            }
            clearable={false}
            options={getFieldOptions('Announcements', 'priority')}
            aria-label="Priority"
          />
        </div>
        <fieldset disabled={published} className="space-y-4">
          <AudienceEditor
            key={revision}
            input={input}
            item={item}
            onChange={change}
            options={options}
            readOnly={readOnly || published}
          />
          <label className="flex items-center gap-2 text-sm">
            <Checkbox
              checked={Boolean(input.requiresAcknowledgment)}
              onCheckedChange={(checked) => change({ ...input, requiresAcknowledgment: checked })}
            />
            Require acknowledgment
          </label>
        </fieldset>
        <details className="border-t pt-4">
          <summary className="cursor-pointer text-sm font-medium">
            Schedule, expiry & pinning
          </summary>
          <div className="mt-4 grid gap-3 sm:grid-cols-3 lg:grid-cols-1">
            {(['scheduledFor', 'expiresAt', 'pinnedUntil'] as const).map((field) => (
              <label key={field} className="space-y-2 text-sm">
                <span>
                  {field === 'scheduledFor'
                    ? 'Publication time (optional)'
                    : field === 'expiresAt'
                      ? 'Expiry (optional)'
                      : 'Pin until (optional)'}
                </span>
                <Input
                  type="datetime-local"
                  value={localDateTime(input[field])}
                  disabled={field === 'scheduledFor' && published}
                  onChange={(event) =>
                    change({
                      ...input,
                      [field]: event.target.value
                        ? new Date(event.target.value).toISOString()
                        : null,
                    })
                  }
                />
              </label>
            ))}
          </div>
          <p className="mt-3 text-xs text-muted-foreground">Times shown in {timezone}.</p>
        </details>
      </fieldset>
    </fieldset>
  );
}
