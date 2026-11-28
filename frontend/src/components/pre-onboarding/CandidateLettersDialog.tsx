import { useState } from 'react';
import type { SeyalFeaturesCoreHRPreOnboardingCandidateDetailResponse as Candidate } from '@/api/models';
import {
  DialogBody,
  DialogGrid,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { NumberInput } from '@/components/common/NumberInput';
import { Label } from '@/components/ui/label';
import * as api from './api';
import { match, useAction } from './shared';
import { useQuery } from '@tanstack/react-query';
import { OptionSelect } from '@/components/employees/onboarding/OptionSelect';
import { getFieldOptions } from '@/schema';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { LetterPreview } from './shared';
import type {
  SeyalFeaturesCoreHRPreOnboardingLetterPreviewResponse as Preview,
  SeyalDomainEntitiesOnboardingOnboardingTemplateType as LetterType,
} from '@/api/models';
export function CandidateLettersDialog({
  candidate: c,
  onClose,
}: {
  candidate: Candidate;
  onClose: () => void;
}) {
  const id = c.id!;
  const [days, setDays] = useState(7);
  const [template, setTemplate] = useState('');
  const [type, setType] = useState<LetterType>('OfferLetter');
  const [preview, setPreview] = useState<Preview | null>(null);
  const frozen = (c.conversionStatus ?? 'None') !== 'None' || c.status === 'Onboarded';
  const templates = useQuery({
    queryKey: ['pre-onboarding', 'letter-options', c.initialAssignment?.branchId, type],
    queryFn: async () => {
      const builder = createResourceQueryBuilder('OnboardingTemplates')
        .addResourceCondition('type', ConditionalOperator.Equal, type)
        .and()
        .startGroup()
        .addResourceCondition('branchId', ConditionalOperator.Equal, '')
        .or()
        .addResourceCondition(
          'branchId',
          ConditionalOperator.Equal,
          c.initialAssignment?.branchId ?? '',
        )
        .endGroup();
      const items: NonNullable<Awaited<ReturnType<typeof api.ListLetterTemplateEndpoint>>['data']> =
        [];
      for (let page = 1; ; page++) {
        const response = await api.ListLetterTemplateEndpoint({
          ...builder.setPage(page).setPageSize(100).build(),
          includeDeleted: false,
        });
        items.push(...(response.data ?? []));
        if (page * 100 >= (response.count ?? 0)) return { data: items };
      }
    },
  });
  const action = useAction();
  const request = () => match(c.concurrencyToken);
  const run = (fn: () => Promise<unknown>) => action.mutate(fn);
  return (
    <Dialog
      open
      onOpenChange={(open) => {
        if (!open && !action.isPending) onClose();
      }}
    >
      <DialogContent layout="two-column">
        <DialogHeader>
          <DialogTitle>Prepare candidate letter</DialogTitle>
        </DialogHeader>
        <DialogBody>
          <div className="space-y-4">
            <div>
              <h3 className="font-medium">Letters</h3>
              <p className="mt-1 text-sm text-muted-foreground">
                Preview a letter before sending it to the candidate.
              </p>
            </div>
            <DialogGrid columns={2} className="gap-4">
              <OptionSelect
                disabled={action.isPending}
                label="Letter type"
                value={type}
                options={getFieldOptions('OnboardingTemplates', 'type')}
                onChange={(v) => {
                  setType(v as LetterType);
                  setTemplate('');
                  setPreview(null);
                }}
              />
              <OptionSelect
                disabled={action.isPending}
                label="Template"
                value={template}
                placeholder="Use branch or organization default"
                options={(templates.data?.data ?? []).map((t) => ({
                  value: t.id!,
                  label: t.name ?? 'Template',
                }))}
                onChange={(value) => {
                  setTemplate(value);
                  setPreview(null);
                }}
              />
            </DialogGrid>
            {c.status === 'Draft' && type === 'OfferLetter' && (
              <Label className="flex max-w-48 flex-col items-start gap-2">
                Offer validity (days)
                <NumberInput
                  disabled={action.isPending}
                  min={1}
                  max={30}
                  value={days}
                  onChange={(e) => setDays(Number(e.target.value))}
                />
              </Label>
            )}
            {type === 'JoiningLetter' && !c.mandatoryDocumentsVerified && (
              <p className="text-sm text-muted-foreground">
                Verify all required documents to prepare the joining letter.
              </p>
            )}
            <div className="flex flex-wrap gap-2">
              <Button
                variant="outline"
                disabled={
                  action.isPending || (type === 'JoiningLetter' && !c.mandatoryDocumentsVerified)
                }
                onClick={() =>
                  run(async () =>
                    setPreview(
                      await api.PreviewCandidateLetterEndpoint(
                        id,
                        { type, templateId: template || null },
                        request(),
                      ),
                    ),
                  )
                }
              >
                Preview letter
              </Button>
              {c.status === 'Draft' && type === 'OfferLetter' && (
                <Button
                  disabled={action.isPending || days < 1 || days > 30}
                  onClick={() =>
                    run(() =>
                      api.SendCandidateOfferEndpoint(
                        id,
                        { templateId: template || null, validityDays: days },
                        request(),
                      ),
                    )
                  }
                >
                  Send offer
                </Button>
              )}
              {!frozen && c.mandatoryDocumentsVerified && type === 'JoiningLetter' && (
                <Button
                  disabled={action.isPending}
                  onClick={() =>
                    run(() =>
                      api.SendCandidateJoiningLetterEndpoint(
                        id,
                        { templateId: template || null },
                        request(),
                      ),
                    )
                  }
                >
                  Send joining letter
                </Button>
              )}
            </div>
            <LetterPreview value={preview} />
          </div>
        </DialogBody>
        <DialogFooter>
          <Button variant="outline" disabled={action.isPending} onClick={onClose}>
            Close
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
