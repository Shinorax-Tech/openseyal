import { useSeyalFeaturesIdentityPermissionsGetPermissionsEndpoint } from '@/api/endpoints/identity-access/identity-access';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import { Checkbox } from '@/components/ui/checkbox';
import { DialogGrid } from '@/components/ui/dialog';

export function PermissionPicker({
  value,
  onChange,
  disabled = false,
}: {
  value: string[];
  onChange: (value: string[]) => void;
  disabled?: boolean;
}) {
  const query = useSeyalFeaturesIdentityPermissionsGetPermissionsEndpoint();
  if (query.isError)
    return (
      <NetworkUnavailable title="Couldn't load permissions" onRetry={() => void query.refetch()} />
    );
  if (query.isPending)
    return (
      <p role="status" className="text-sm text-muted-foreground">
        Loading permissions…
      </p>
    );
  return (
    <DialogGrid columns={2}>
      {query.data?.map(
        (permission) =>
          permission.code && (
            <label key={permission.code} className="flex items-start gap-2 text-sm">
              <Checkbox
                disabled={disabled}
                checked={value.includes(permission.code)}
                onCheckedChange={(checked) => {
                  const next = new Set(value);
                  if (checked) next.add(permission.code!);
                  else next.delete(permission.code!);
                  onChange([...next]);
                }}
              />
              <span>
                {permission.displayName || permission.name || permission.code}
                {permission.description && (
                  <span className="block text-xs text-muted-foreground">
                    {permission.description}
                  </span>
                )}
              </span>
            </label>
          ),
      )}
    </DialogGrid>
  );
}
