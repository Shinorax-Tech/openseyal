import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
  DialogBody,
} from '@/components/ui/dialog';
import { NumberInput } from '@/components/common/NumberInput';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Checkbox } from '@/components/ui/checkbox';
import { Label } from '@/components/ui/label';
import { LiquidEditor } from './LiquidEditor';
import { getErrorMessage } from '@/lib/errorUtils';
import { usePermissions } from '@/hooks/usePermissions';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { loadTemplateBranches } from '@/components/settings/notification-templates/templateUtils';
import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import type {
  SeyalFeaturesCoreHRPreOnboardingRequirementResponse as Requirement,
  SeyalFeaturesCoreHRPreOnboardingLetterTemplateResponse as Template,
  SeyalFeaturesCoreHRPreOnboardingLetterPreviewResponse as Preview,
} from '@/api/models';
import * as api from './api';
import { useAction, match, LetterPreview } from './shared';
import { Input } from '@/components/ui/input';
import { Button } from '@/components/ui/button';
import { Textarea } from '@/components/ui/textarea';
import { SearchSelect } from '@/components/common/SearchSelect';
import { OptionSelect } from '@/components/employees/onboarding/OptionSelect';
import { getFieldOptions } from '@/schema';
export function ConfigurationForm({
  kind,
  record,
  branchScope,
  onDone,
}: {
  kind: 'requirements' | 'templates';
  record?: Requirement & Template;
  branchScope?: string | null;
  onDone: () => void;
}) {
  const [initialValue] = useState<Requirement & Template>(
    record ?? {
      name: '',
      branchId: branchScope ?? null,
      isMandatory: true,
      allowedFileTypes: 'Pdf',
      maxFileSizeMb: 10,
      type: 'OfferLetter',
      subjectTemplate: '',
      bodyTemplate: '',
      isDefault: false,
    },
  );
  const [value, setValue] = useState<Requirement & Template>(initialValue);
  const [preview, setPreview] = useState<Preview | null>(null);
  const action = useAction();
  const catalog = useQuery({
    queryKey: ['pre-onboarding', 'catalog'],
    queryFn: () => api.GetOnboardingTemplateCatalogEndpoint(),
    enabled: kind === 'templates',
  });
  const { check } = usePermissions();
  const permission =
    kind === 'templates'
      ? ('notification_templates.manage' as const)
      : ('employees.manage' as const);
  const access = check(permission, { branchId: value.branchId, global: !value.branchId });
  const set = (patch: Partial<typeof value>) => setValue({ ...value, ...patch });
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: JSON.stringify(value) !== JSON.stringify(initialValue),
    disabled: action.isPending,
    onClose: onDone,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout={kind === 'templates' ? 'wide' : 'two-column'}>
        <DialogHeader className={kind === 'templates' ? 'shrink-0 border-b pb-4' : undefined}>
          <DialogTitle>
            {kind === 'templates'
              ? record?.id
                ? 'Edit letter template'
                : 'Letter template'
              : record?.id
                ? 'Edit document requirement'
                : 'Add document requirement'}
          </DialogTitle>
        </DialogHeader>
        <form
          className="dialog-form"
          onSubmit={(e) => {
            e.preventDefault();
            if (!access.allowed) return;
            action.mutate(async () => {
              if (kind === 'requirements') {
                if (record?.id)
                  await api.UpdateDocumentRequirementEndpoint(
                    record.id,
                    value,
                    match(record.concurrencyToken),
                  );
                else await api.CreateDocumentRequirementEndpoint(value);
              } else {
                if (record?.id)
                  await api.UpdateLetterTemplateEndpoint(
                    record.id,
                    value,
                    match(record.concurrencyToken),
                  );
                else await api.CreateLetterTemplateEndpoint(value);
              }
              onDone();
            });
          }}
        >
          <DialogBody>
            <div
              className={
                kind === 'templates'
                  ? 'grid items-start gap-6 @min-[44rem]:grid-cols-[15rem_minmax(0,1fr)]'
                  : 'space-y-4'
              }
            >
              <div className="min-w-0 space-y-4">
                {kind === 'templates' && (
                  <div className="space-y-1">
                    <h3 className="text-sm font-medium">Template settings</h3>
                    <p className="text-xs text-muted-foreground">
                      Choose when and where to use this letter.
                    </p>
                  </div>
                )}
                <Label className="flex flex-col items-start gap-1.5 text-xs">
                  Name
                  <Input
                    required
                    placeholder={kind === 'templates' ? 'e.g. Standard offer letter' : undefined}
                    value={value.name ?? ''}
                    onChange={(e) => set({ name: e.target.value })}
                  />
                </Label>
                {branchScope === undefined && (
                  <div className="space-y-1.5">
                    <Label className="text-xs">Branch</Label>
                    <SearchSelect
                      aria-label="Configuration branch"
                      initialOption={
                        value.branchId ? { value: value.branchId, label: 'Selected branch' } : null
                      }
                      placeholder="Organization defaults"
                      value={value.branchId ?? null}
                      loadOptions={
                        kind === 'templates'
                          ? loadTemplateBranches
                          : createLookupLoaders(LookupContext.OnboardingTarget).loadBranchOptions
                      }
                      onValueChange={(v) => set({ branchId: v })}
                    />
                  </div>
                )}
                {kind === 'templates' && (
                  <>
                    <OptionSelect
                      label="Letter type"
                      value={value.type ?? ''}
                      options={getFieldOptions('OnboardingTemplates', 'type')}
                      onChange={(v) => set({ type: v as Template['type'] })}
                    />
                    <div className="space-y-2 rounded-lg bg-muted/50 p-3">
                      <Label className="flex items-start gap-2 text-sm leading-5">
                        <Checkbox
                          className="mt-0.5"
                          checked={value.isDefault ?? false}
                          onCheckedChange={(checked) => set({ isDefault: checked })}
                        />
                        Default for this scope and type
                      </Label>
                      <p className="text-xs leading-relaxed text-muted-foreground">
                        Clear the current default before selecting another.
                      </p>
                    </div>
                  </>
                )}
              </div>
              {kind === 'requirements' ? (
                <>
                  <Label className="block text-sm">
                    Guidance
                    <Textarea
                      value={value.description ?? ''}
                      onChange={(e) => set({ description: e.target.value })}
                    />
                  </Label>
                  <Label className="flex gap-2">
                    <Checkbox
                      checked={value.isMandatory ?? false}
                      onCheckedChange={(checked) => set({ isMandatory: checked })}
                    />
                    Required
                  </Label>
                  <OptionSelect
                    label="Allowed format"
                    value={value.allowedFileTypes ?? ''}
                    options={[
                      ...getFieldOptions('BranchDocumentRequirements', 'allowedFileTypes'),
                      {
                        value: getFieldOptions('BranchDocumentRequirements', 'allowedFileTypes')
                          .map((o) => o.value)
                          .join(', '),
                        label: 'Images and PDF',
                      },
                    ]}
                    onChange={(v) =>
                      set({ allowedFileTypes: v as Requirement['allowedFileTypes'] })
                    }
                  />
                  <Label className="block text-sm">
                    Maximum size (MB)
                    <NumberInput
                      min={1}
                      max={20}
                      required
                      value={value.maxFileSizeMb ?? 10}
                      onChange={(e) => set({ maxFileSizeMb: Number(e.target.value) })}
                    />
                  </Label>
                </>
              ) : (
                <div className="min-w-0 space-y-4 border-t pt-5 @min-[44rem]:border-t-0 @min-[44rem]:border-l @min-[44rem]:pt-0 @min-[44rem]:pl-6">
                  <div className="space-y-1">
                    <h3 className="text-sm font-medium">Letter content</h3>
                    <p className="text-xs text-muted-foreground">
                      Write your letter and personalize it with fields.
                    </p>
                  </div>
                  <Label className="flex flex-col items-start gap-1.5 text-xs">
                    Subject
                    <Input
                      required
                      maxLength={200}
                      placeholder="Enter the letter subject"
                      value={value.subjectTemplate ?? ''}
                      onChange={(e) =>
                        set({ subjectTemplate: e.target.value.replace(/[\r\n]/g, '') })
                      }
                    />
                  </Label>
                  <LiquidEditor
                    value={value.bodyTemplate ?? ''}
                    onChange={(bodyTemplate) => set({ bodyTemplate })}
                  />
                  <section
                    aria-label="Personalization fields"
                    className="space-y-3 rounded-lg border bg-muted/30 p-3"
                  >
                    <div className="space-y-1">
                      <h4 className="text-xs font-medium">Personalization fields</h4>
                      <p className="text-xs text-muted-foreground">
                        Select a field to add it to the letter.
                      </p>
                    </div>
                    <div className="flex flex-wrap gap-1.5">
                      {catalog.data?.map((p) => (
                        <Button
                          key={p}
                          type="button"
                          variant="outline"
                          size="xs"
                          className="h-auto min-h-6 max-w-full py-1 text-left whitespace-normal"
                          onClick={() =>
                            set({ bodyTemplate: `${value.bodyTemplate ?? ''} {{ ${p} }}` })
                          }
                        >
                          <span className="min-w-0 wrap-anywhere">{p}</span>
                        </Button>
                      ))}
                    </div>
                  </section>
                  <LetterPreview value={preview} />
                </div>
              )}
            </div>
            {action.isError && (
              <Alert variant="destructive">
                <AlertDescription>
                  {getErrorMessage(action.error, 'Could not save. Check the fields above.')}
                </AlertDescription>
              </Alert>
            )}
          </DialogBody>
          <DialogFooter className="justify-end">
            <Button
              type="button"
              variant="outline"
              disabled={action.isPending}
              onClick={requestClose}
            >
              Cancel
            </Button>
            {kind === 'templates' && (
              <Button
                type="button"
                variant="outline"
                disabled={action.isPending}
                onClick={() =>
                  action.mutate(async () =>
                    setPreview(await api.PreviewOnboardingTemplateEndpoint(value)),
                  )
                }
              >
                Preview
              </Button>
            )}
            <Button access={access} type="submit" disabled={action.isPending}>
              {action.isPending ? 'Saving…' : kind === 'templates' ? 'Save template' : 'Save'}
            </Button>
            {record?.id && (
              <Button
                type="button"
                access={access}
                variant="destructive"
                className={kind === 'templates' ? 'order-first mr-auto' : undefined}
                disabled={action.isPending}
                onClick={() =>
                  action.mutate(async () => {
                    if (kind === 'requirements')
                      await api.DeleteDocumentRequirementEndpoint(
                        record.id!,
                        match(record.concurrencyToken),
                      );
                    else
                      await api.DeleteLetterTemplateEndpoint(
                        record.id!,
                        match(record.concurrencyToken),
                      );
                    onDone();
                  })
                }
              >
                Delete
              </Button>
            )}
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
