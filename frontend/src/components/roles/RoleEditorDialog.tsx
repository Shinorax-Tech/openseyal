import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useId, useState, type FormEvent } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import {
  getSeyalFeaturesIdentityRolesGetRoleEndpointQueryKey as roleKey,
  useSeyalFeaturesIdentityPermissionsGetPermissionsEndpoint,
  seyalFeaturesIdentityRolesCreateRoleEndpoint as createRole,
  seyalFeaturesIdentityRolesUpdateRoleEndpoint as updateRole,
} from '@/api/endpoints/identity-access/identity-access';
import type {
  SeyalFeaturesIdentityRolesCreateRoleRequest as RoleDraft,
  SeyalFeaturesIdentityRolesRoleResponse as Role,
} from '@/api/models';
import { PermissionButton } from '@/components/auth/PermissionButton';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import {
  Dialog,
  DialogBody,
  DialogContent,
  DialogFooter,
  DialogGrid,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { toast } from '@/components/ui/toast';
import { usePermissions } from '@/hooks/usePermissions';
import { ifMatch } from '@/lib/batchEditor';
import { getErrorMessage, getErrorStatus } from '@/lib/errorUtils';
import { PermissionPicker } from './PermissionPicker';
import { invalidateRoleQueries } from './roleUtils';

export function RoleEditorDialog({
  role,
  onClose,
  onSaved,
}: {
  role?: Role;
  onClose: () => void;
  onSaved?: (role: Role) => void;
}) {
  const nameId = useId();
  const client = useQueryClient();
  const { check, profile } = usePermissions();
  const catalog = useSeyalFeaturesIdentityPermissionsGetPermissionsEndpoint();
  const mutation = useMutation({
    mutationFn: (data: RoleDraft) => {
      if (!role) return createRole(data);
      if (!role.id || !role.concurrencyToken) throw new Error('This role is unavailable.');
      return updateRole(role.id, data, { headers: { 'If-Match': ifMatch(role.concurrencyToken) } });
    },
  });
  const [initialName] = useState(role?.name ?? '');
  const [name, setName] = useState(initialName);
  const [initialScoped] = useState(role?.isScopedAssignable ?? false);
  const [scoped, setScoped] = useState(initialScoped);
  const [initialPermissions] = useState(role?.permissions ?? []);
  const [permissions, setPermissions] = useState(initialPermissions);
  const [error, setError] = useState('');
  const [stale, setStale] = useState(false);
  const busy = mutation.isPending;
  const canManage = check('roles.manage', { global: true }).allowed;
  const editable =
    !role ||
    Boolean(
      profile?.employeeId &&
      role.id &&
      role.concurrencyToken &&
      !role.isSystemRole &&
      !role.deletedAt,
    );
  const canSave = editable && !stale && Boolean(name.trim()) && catalog.isSuccess;

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!canManage || !canSave || busy) return;

    setError('');
    try {
      const saved = await mutation.mutateAsync({
        name: name.trim(),
        permissions,
        isScopedAssignable:
          !role || scoped !== (role.isScopedAssignable ?? false) ? scoped : undefined,
      });
      if (saved.id) client.setQueryData(roleKey(saved.id), saved);
      void invalidateRoleQueries(client);
      toast.add({ title: role ? 'Role updated' : 'Role created', type: 'success' });
      onSaved?.(saved);
      onClose();
    } catch (failure) {
      const status = getErrorStatus(failure);
      if (role && (status === 404 || status === 412)) {
        setStale(true);
        void invalidateRoleQueries(client);
      }
      setError(
        status === 412
          ? 'This role changed. Reopen it to edit the latest version.'
          : getErrorMessage(failure, role ? 'Could not update role.' : 'Could not create role.'),
      );
    }
  }

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      name !== initialName ||
      scoped !== initialScoped ||
      JSON.stringify(permissions) !== JSON.stringify(initialPermissions),
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column" aria-describedby={undefined}>
        <DialogHeader>
          <DialogTitle>{role ? 'Edit role' : 'Create role'}</DialogTitle>
        </DialogHeader>
        <form className="dialog-form" onSubmit={save}>
          <DialogBody className="space-y-5">
            <DialogGrid columns={1}>
              <div className="space-y-2">
                <Label htmlFor={nameId}>Name</Label>
                <Input
                  id={nameId}
                  value={name}
                  onChange={(event) => setName(event.target.value)}
                  maxLength={256}
                  required
                  disabled={busy || stale}
                />
              </div>
              <label className="flex items-center gap-2 text-sm">
                <Checkbox checked={scoped} onCheckedChange={setScoped} disabled={busy || stale} />
                Allow branch and department scopes
              </label>
            </DialogGrid>
            <fieldset className="space-y-3">
              <legend className="mb-3 w-full border-t pt-4 text-sm font-medium">Permissions</legend>
              <PermissionPicker
                value={permissions}
                onChange={setPermissions}
                disabled={busy || stale}
              />
            </fieldset>
            {error && (
              <p role="alert" className="text-sm text-destructive">
                {error}
              </p>
            )}
          </DialogBody>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={requestClose} disabled={busy}>
              {stale ? 'Close' : 'Cancel'}
            </Button>
            <PermissionButton
              permission="roles.manage"
              target={{ global: true }}
              type="submit"
              disabled={busy || !canSave}
            >
              {busy ? 'Saving…' : role ? 'Save changes' : 'Create role'}
            </PermissionButton>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
