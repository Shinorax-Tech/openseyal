import { isAxiosError } from 'axios';
import { useRef, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import * as api from '@/api/endpoints/core-hr/core-hr';
import { Button } from '@/components/ui/button';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { toast } from '@/components/ui/toast';
import { ifMatch } from '@/lib/batchEditor';
import { getErrorMessage } from '@/lib/errorUtils';

type Resource = 'organizations' | 'departments' | 'designations' | 'employees';
const remove = {
  organizations: api.seyalFeaturesCoreHRProfileImagesDeleteOrganizationImageEndpoint,
  departments: api.seyalFeaturesCoreHRProfileImagesDeleteDepartmentImageEndpoint,
  designations: api.seyalFeaturesCoreHRProfileImagesDeleteDesignationImageEndpoint,
  employees: api.seyalFeaturesCoreHRProfileImagesDeleteEmployeeImageEndpoint,
};
const upload = {
  organizations: api.seyalFeaturesCoreHRProfileImagesUpdateOrganizationImageEndpoint,
  departments: api.seyalFeaturesCoreHRProfileImagesUpdateDepartmentImageEndpoint,
  designations: api.seyalFeaturesCoreHRProfileImagesUpdateDesignationImageEndpoint,
  employees: api.seyalFeaturesCoreHRProfileImagesUpdateEmployeeImageEndpoint,
};
export function ProfileImageActions({
  resource,
  id,
  imageUrl,
  token,
  onSaved,
}: {
  resource: Resource;
  id: string;
  imageUrl?: string | null;
  token?: string | null;
  onSaved: () => Promise<unknown>;
}) {
  const input = useRef<HTMLInputElement>(null);
  const client = useQueryClient();
  const [busy, setBusy] = useState(false);
  const [targetToken, setTargetToken] = useState<string | null>(null);
  const [error, setError] = useState('');
  const [stale, setStale] = useState(false);
  const refresh = async () => {
    await Promise.all([
      client.invalidateQueries({
        predicate: (query) =>
          typeof query.queryKey[0] === 'string' &&
          query.queryKey[0].startsWith(`/api/v1/${resource}`),
      }),
      client.invalidateQueries({ queryKey: ['/api/v1/me'] }),
      onSaved(),
    ]);
  };
  return (
    <div className="space-y-2">
      <div className="flex flex-wrap gap-2">
        <input
          ref={input}
          type="file"
          accept="image/*"
          className="hidden"
          aria-label="Choose profile image"
          disabled={busy}
          onChange={async (event) => {
            const file = event.target.files?.[0];
            event.target.value = '';
            if (!file) return;
            setBusy(true);
            setError('');
            try {
              await upload[resource](id, { file });
              await refresh();
              toast.add({ title: 'Image updated', type: 'success' });
            } catch (err) {
              setError(getErrorMessage(err));
            } finally {
              setBusy(false);
            }
          }}
        />
        <Button size="sm" variant="outline" disabled={busy} onClick={() => input.current?.click()}>
          {imageUrl ? 'Change image' : 'Add image'}
        </Button>
        {token && (
          <Button
            size="sm"
            variant="outline"
            disabled={busy || stale}
            onClick={() => setTargetToken(token)}
          >
            Remove image
          </Button>
        )}
      </div>
      {error && (
        <p role="alert" className="text-sm text-destructive">
          {error}
        </p>
      )}
      {stale && (
        <Button
          size="sm"
          variant="outline"
          disabled={busy}
          onClick={async () => {
            setBusy(true);
            try {
              await refresh();
              setStale(false);
              setError('');
            } catch (err) {
              setError(getErrorMessage(err));
            } finally {
              setBusy(false);
            }
          }}
        >
          Reload image
        </Button>
      )}
      <ConfirmDialog
        open={targetToken !== null}
        onOpenChange={(open) => {
          if (!open) setTargetToken(null);
        }}
        title="Remove image?"
        description="Remove this image? You can upload another image later."
        confirmLabel="Remove image"
        isLoading={busy}
        onConfirm={async () => {
          if (!targetToken) return;
          setBusy(true);
          setError('');
          try {
            await remove[resource](id, { headers: { 'If-Match': ifMatch(targetToken) } });
            await refresh();
            toast.add({ title: 'Image removed', type: 'success' });
          } catch (err) {
            const conflict = isAxiosError(err) && err.response?.status === 412;
            setStale(conflict);
            setError(
              conflict ? 'This image changed. Reload it before removing it.' : getErrorMessage(err),
            );
          } finally {
            setBusy(false);
          }
        }}
      />
    </div>
  );
}
