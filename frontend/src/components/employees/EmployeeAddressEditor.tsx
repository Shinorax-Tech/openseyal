import { NumberInput } from '@/components/common/NumberInput';
import { useOptimisticRecord } from '@/hooks/useOptimisticRecord';
import type { SeyalFeaturesCoreHRAddressesAddressDto as Address } from '@/api/models';
import { seyalFeaturesCoreHRAddressesUpdateEmployeeAddressEndpoint } from '@/api/endpoints/core-hr/core-hr';
import { BatchEditorDialog } from '@/components/common/BatchEditorDialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { ifMatch } from '@/lib/batchEditor';
import { getErrorMessage } from '@/lib/errorUtils';
import { toast } from '@/components/ui/toast';

const draft = (address?: Address | null) => ({
  addressLine: address?.addressLine ?? '',
  city: address?.city ?? '',
  state: address?.state ?? '',
  zip: address?.zip ?? '',
  country: address?.country ?? '',
  lat: address?.lat?.toString() ?? '',
  long: address?.long?.toString() ?? '',
});
export function EmployeeAddressEditor({
  employeeId,
  address,
  readAddress,
  onClose,
  onSaved,
}: {
  employeeId: string;
  address?: Address | null;
  readAddress: () => Promise<Address | null | undefined>;
  onClose: () => void;
  onSaved: () => Promise<unknown>;
}) {
  const record = useOptimisticRecord(employeeId, {
    draft: draft(address),
    token: address?.concurrencyToken,
  });
  const { draft: values, setDraft: setValues, busy, dirty, stale, error, locked } = record;
  const fields = [
    ['addressLine', 'Address', 256],
    ['city', 'City', 256],
    ['state', 'State / region', 256],
    ['zip', 'Postal code', 50],
    ['country', 'Country', 256],
  ] as const;
  return (
    <BatchEditorDialog
      title="Edit employee address"
      description="Update the employee's residential address."
      busy={busy}
      dirty={dirty}
      onClose={onClose}
      actions={
        <Button form="employee-address-form" type="submit" disabled={locked || !dirty}>
          Save address
        </Button>
      }
    >
      {error && (
        <p role="alert" className="text-sm text-destructive">
          {error}
        </p>
      )}
      {stale && (
        <Button
          variant="outline"
          disabled={busy}
          onClick={() =>
            void record.reload(async () => {
              const latest = await readAddress();
              return { draft: draft(latest), token: latest?.concurrencyToken };
            })
          }
        >
          Reload and discard changes
        </Button>
      )}
      <form
        id="employee-address-form"
        onSubmit={async (event) => {
          event.preventDefault();
          let refreshError: unknown;
          const result = await record.save(async ({ draft: values, token }) => {
            await seyalFeaturesCoreHRAddressesUpdateEmployeeAddressEndpoint(
              employeeId,
              {
                ...values,
                ifMatch: token,
                lat: values.lat ? Number(values.lat) : null,
                long: values.long ? Number(values.long) : null,
              },
              { headers: { 'If-Match': ifMatch(token ?? undefined) } },
            );
            try {
              await onSaved();
            } catch (error) {
              refreshError = error;
            }
            return { draft: values, token };
          });
          if (result.ok) {
            toast.add({ title: 'Address saved', type: 'success' });
            if (refreshError)
              toast.add({
                title: 'Could not refresh address',
                description: getErrorMessage(refreshError),
                type: 'error',
              });
            onClose();
          }
        }}
      >
        <fieldset disabled={locked} className="grid gap-4 sm:grid-cols-2">
          {fields.map(([field, label, max]) => (
            <label key={field} className="space-y-1 text-sm">
              {label}
              <Input
                maxLength={max}
                value={values[field]}
                onChange={(event) => {
                  setValues({ ...values, [field]: event.target.value });
                }}
              />
            </label>
          ))}
          {(['lat', 'long'] as const).map((field) => (
            <label key={field} className="space-y-1 text-sm">
              {field === 'lat' ? 'Latitude' : 'Longitude'}
              <NumberInput
                step="any"
                min={field === 'lat' ? -90 : -180}
                max={field === 'lat' ? 90 : 180}
                value={values[field]}
                onChange={(event) => {
                  setValues({ ...values, [field]: event.target.value });
                }}
              />
            </label>
          ))}
        </fieldset>
      </form>
    </BatchEditorDialog>
  );
}
