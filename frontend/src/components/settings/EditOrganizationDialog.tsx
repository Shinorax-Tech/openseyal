import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { useOptimisticRecord } from '@/hooks/useOptimisticRecord';
import {
  getSeyalFeaturesCoreHROrganizationsGetOrganizationEndpointQueryKey,
  seyalFeaturesCoreHROrganizationsUpdateOrganizationEndpoint,
} from '@/api/endpoints/core-hr/core-hr';
import type {
  SeyalFeaturesCoreHROrganizationsOrganizationResponse,
  SeyalFeaturesCoreHROrganizationsUpdateOrganizationRequest,
} from '@/api/models';
import { Button } from '@/components/ui/button';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { toast } from '@/components/ui/toast';
import { ifMatch } from '@/lib/batchEditor';
import { getFieldLabel, getFieldOptions } from '@/schema';

const textFields = [
  { key: 'organizationName', label: 'Organization name', maxLength: 100, required: true },
  { key: 'legalName', label: getFieldLabel('Organizations', 'legalName'), maxLength: 200 },
  {
    key: 'registrationNumber',
    label: getFieldLabel('Organizations', 'registrationNumber'),
    maxLength: 100,
  },
  { key: 'emailDomain', label: getFieldLabel('Organizations', 'emailDomain'), maxLength: 255 },
  { key: 'industryType', label: getFieldLabel('Organizations', 'industryType') },
  { key: 'gstNumber', label: getFieldLabel('Organizations', 'gstNumber') },
  {
    key: 'panNumber',
    label: getFieldLabel('Organizations', 'panNumber'),
    pattern: '[A-Z]{5}[0-9]{4}[A-Z]',
  },
  { key: 'website', label: getFieldLabel('Organizations', 'website'), maxLength: 1024 },
] as const;

function organizationDraft(
  organization: SeyalFeaturesCoreHROrganizationsOrganizationResponse,
): SeyalFeaturesCoreHROrganizationsUpdateOrganizationRequest {
  return {
    organizationName: organization.name ?? '',
    legalName: organization.legalName ?? '',
    registrationNumber: organization.registrationNumber ?? '',
    emailDomain: organization.emailDomain ?? '',
    type: organization.type,
    industryType: organization.industryType ?? '',
    gstNumber: organization.gstNumber ?? '',
    panNumber: organization.panNumber ?? '',
    website: organization.website ?? '',
  };
}

export function EditOrganizationDialog({
  organization,
  onClose,
  onReload,
}: {
  organization: SeyalFeaturesCoreHROrganizationsOrganizationResponse;
  onClose: () => void;
  onReload: () => Promise<SeyalFeaturesCoreHROrganizationsOrganizationResponse>;
}) {
  const client = useQueryClient();
  const record = useOptimisticRecord<SeyalFeaturesCoreHROrganizationsUpdateOrganizationRequest>(
    organization.id ?? '',
    {
      token: organization.concurrencyToken,
      draft: organizationDraft(organization),
    },
  );
  const { draft, setDraft, busy, stale, locked, dirty } = record;
  const [error, setError] = useState('');
  const types = getFieldOptions('Organizations', 'type');

  const save = async () => {
    if (!organization.id || !record.token || locked || !dirty) return;
    if (!draft.organizationName.trim()) {
      setError('Enter a organization name.');
      return;
    }
    setError('');
    const organizationId = organization.id;
    const result = await record.save(async ({ draft, token }) => {
      const data = { ...draft, organizationName: draft.organizationName.trim() };
      for (const { key } of textFields) {
        if (key !== 'organizationName') data[key] = draft[key]?.trim() || null;
      }
      const updated = await seyalFeaturesCoreHROrganizationsUpdateOrganizationEndpoint(
        organizationId,
        data,
        {
          headers: { 'If-Match': ifMatch(token ?? undefined) },
        },
      );
      client.setQueryData(
        getSeyalFeaturesCoreHROrganizationsGetOrganizationEndpointQueryKey(organizationId),
        updated,
      );
      return { draft: organizationDraft(updated), token: updated.concurrencyToken };
    });
    if (result.ok) {
      toast.add({ title: 'Organization updated', type: 'success' });
      onClose();
      void client.invalidateQueries({
        queryKey:
          getSeyalFeaturesCoreHROrganizationsGetOrganizationEndpointQueryKey(organizationId),
      });
      void client.invalidateQueries({ queryKey: ['/api/v1/me'] });
    }
  };
  const message =
    error ||
    (stale
      ? `This organization changed. Reload it and review the latest details before editing again. ${record.error}`
      : record.error);

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: dirty,
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column" showCloseButton={!busy}>
        <DialogHeader>
          <DialogTitle>Edit organization</DialogTitle>
        </DialogHeader>
        <form
          className="dialog-form"
          onSubmit={(event) => {
            event.preventDefault();
            void save();
          }}
        >
          <DialogBody>
            <fieldset data-columns="2" disabled={busy || stale} className="dialog-grid gap-4">
              {textFields.map(({ key, label, ...props }) => (
                <label key={key} className="space-y-2 text-sm">
                  {label}
                  <Input
                    {...props}
                    value={draft[key] ?? ''}
                    onChange={(event) =>
                      setDraft((current) => ({ ...current, [key]: event.target.value }))
                    }
                  />
                </label>
              ))}
              <div className="space-y-2 text-sm">
                <label htmlFor="organization-type">Organization type</label>
                <Select
                  value={draft.type ?? null}
                  disabled={busy || stale}
                  onValueChange={(value) =>
                    setDraft((current) => ({
                      ...current,
                      type: value as SeyalFeaturesCoreHROrganizationsUpdateOrganizationRequest['type'],
                    }))
                  }
                >
                  <SelectTrigger id="organization-type" className="w-full">
                    <SelectValue placeholder="Select organization type">
                      {types.find((option) => option.value === draft.type)?.label}
                    </SelectValue>
                  </SelectTrigger>
                  <SelectContent>
                    {types.map((option) => (
                      <SelectItem key={option.value} value={option.value}>
                        {option.label}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              </div>
            </fieldset>
            {message && (
              <p role="alert" className="text-sm text-destructive">
                {message}
              </p>
            )}
            {stale && (
              <Button
                type="button"
                variant="outline"
                disabled={busy}
                onClick={async () => {
                  const result = await record.reload(async () => {
                    const latest = await onReload();
                    return { draft: organizationDraft(latest), token: latest.concurrencyToken };
                  });
                  if (result.ok) onClose();
                }}
              >
                Reload organization and review changes
              </Button>
            )}
          </DialogBody>
          <DialogFooter>
            <Button type="button" variant="outline" disabled={busy} onClick={requestClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={locked || !dirty || !draft.organizationName.trim()}>
              {busy ? 'Saving…' : 'Save changes'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
