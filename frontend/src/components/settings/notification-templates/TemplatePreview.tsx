import { useState } from 'react';
import { Loader2 } from '@/components/ui/icons';
import { useSeyalFeaturesNotificationsTemplatesPreviewTemplateEndpoint } from '@/api/endpoints/notifications-templating/notifications-templating';
import type {
  SeyalFeaturesNotificationsTemplatesPreviewTemplateRequest as PreviewRequest,
  SeyalFeaturesNotificationsTemplatesTemplateEventDefinition as EventDefinition,
} from '@/api/models';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { getErrorMessage } from '@/lib/errorUtils';
import { previewDocument, templateFieldErrors } from './templateUtils';

interface TemplatePreviewProps {
  definition: EventDefinition;
  draft: Omit<PreviewRequest, 'sampleData'>;
  disabled: boolean;
}

export function TemplatePreview({ definition, draft, disabled }: TemplatePreviewProps) {
  const [samples, setSamples] = useState<Record<string, string>>(() =>
    Object.fromEntries(
      (definition.variables ?? []).map((v) => [v.name ?? '', v.sampleValue ?? '']),
    ),
  );
  const mutation = useSeyalFeaturesNotificationsTemplatesPreviewTemplateEndpoint();
  const [renderedRequest, setRenderedRequest] = useState('');
  const request = { ...draft, sampleData: samples };
  const signature = JSON.stringify(request);
  const outdated = Boolean(mutation.data && signature !== renderedRequest);
  const errors = templateFieldErrors(mutation.error);

  const preview = async () => {
    try {
      await mutation.mutateAsync({ data: request });
      setRenderedRequest(signature);
    } catch {
      // Keep the editable draft and show the server's validation message below.
    }
  };

  return (
    <section className="space-y-4 rounded-xl border border-border p-4">
      <div>
        <h3 className="font-semibold">Preview</h3>
      </div>
      <details>
        <summary className="cursor-pointer text-sm font-medium">Sample values</summary>
        <div className="mt-3 grid gap-3 sm:grid-cols-2">
          {(definition.variables ?? []).map((variable) => (
            <div key={variable.name} className="space-y-1">
              <Label htmlFor={`sample-${variable.name}`} className="text-xs">
                {variable.name}
              </Label>
              <Input
                id={`sample-${variable.name}`}
                value={samples[variable.name ?? ''] ?? ''}
                inputMode={variable.type === 'number' ? 'decimal' : 'text'}
                maxLength={2000}
                onChange={(e) =>
                  setSamples((current) => ({ ...current, [variable.name ?? '']: e.target.value }))
                }
              />
            </div>
          ))}
        </div>
      </details>
      <Button
        type="button"
        variant="outline"
        size="sm"
        onClick={() => void preview()}
        disabled={disabled || mutation.isPending}
      >
        {mutation.isPending && <Loader2 className="size-4 animate-spin" />} Preview message
      </Button>
      {mutation.isError && (
        <p role="alert" className="text-sm text-destructive">
          {Object.values(errors).join(' ') ||
            getErrorMessage(mutation.error, 'Could not preview this message.')}
        </p>
      )}
      {mutation.data && (
        <div className="space-y-3" aria-live="polite">
          {outdated && (
            <p className="text-xs text-warning">
              Preview is out of date. Preview again to see your changes.
            </p>
          )}
          <p className="font-semibold wrap-break-word">{mutation.data.subject}</p>
          {draft.channel === 'Email' ? (
            <iframe
              title="Email preview"
              sandbox=""
              referrerPolicy="no-referrer"
              srcDoc={previewDocument(mutation.data.body ?? '')}
              className="h-72 w-full rounded-lg border bg-white text-black"
            />
          ) : (
            <p className="rounded-lg bg-muted p-4 text-sm wrap-break-word whitespace-pre-wrap">
              {mutation.data.body}
            </p>
          )}
        </div>
      )}
    </section>
  );
}
