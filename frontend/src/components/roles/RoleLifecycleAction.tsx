import { useState } from 'react';
import { isAxiosError } from 'axios';
import { useQueryClient } from '@tanstack/react-query';
import { RotateCcw, Trash2 } from '@/components/ui/icons';
import {
  seyalFeaturesIdentityRolesDeleteRoleEndpoint,
  seyalFeaturesIdentityRolesRestoreRoleEndpoint,
  seyalFeaturesIdentityRolesGetRoleEndpoint,
  seyalFeaturesIdentityRolesGetRolesEndpoint,
  getSeyalFeaturesIdentityRolesGetRoleEndpointQueryKey,
} from '@/api/endpoints/identity-access/identity-access';
import type { SeyalFeaturesIdentityRolesRoleResponse as Role } from '@/api/models';
import { Button } from '@/components/ui/button';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { toast } from '@/components/ui/toast';
import { usePermissions } from '@/hooks/usePermissions';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { getErrorMessage } from '@/lib/errorUtils';
import { ifMatch } from '@/lib/batchEditor';
import { invalidateRoleQueries } from './roleUtils';

export function RoleLifecycleAction({ role, onDeleted }: { role: Role; onDeleted?: () => void }) {
  const client = useQueryClient();
  const { check } = usePermissions();
  const [target, setTarget] = useState<Role | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [stale, setStale] = useState(false);
  if (
    !check('roles.manage', { global: true }).allowed ||
    !role.id ||
    (!role.deletedAt && role.isSystemRole)
  )
    return null;
  const restoring = Boolean(target?.deletedAt);
  const reload = async () => {
    if (!target?.id) return;
    setBusy(true);
    try {
      const latest = target.deletedAt
        ? (
            await seyalFeaturesIdentityRolesGetRolesEndpoint({
              includeDeleted: true,
              page: 1,
              pageSize: 1,
              filter: createResourceQueryBuilder('Roles')
                .addResourceCondition('id', ConditionalOperator.Equal, target.id)
                .build().filter,
            })
          ).data?.[0]
        : await seyalFeaturesIdentityRolesGetRoleEndpoint(target.id);
      if (!latest || Boolean(latest.deletedAt) !== restoring)
        throw new Error('This role is no longer available for this action.');
      setTarget(latest);
      setStale(false);
      setError(null);
    } catch (failure) {
      setError(getErrorMessage(failure, 'Could not reload this role.'));
    } finally {
      setBusy(false);
    }
  };
  const execute = async () => {
    if (!target?.id || !target.concurrencyToken || stale) return;
    setBusy(true);
    setError(null);
    try {
      const options = { headers: { 'If-Match': ifMatch(target.concurrencyToken) } };
      if (restoring) {
        await seyalFeaturesIdentityRolesRestoreRoleEndpoint(target.id, options);
        // Restore responses do not include the loaded permission relationship.
        void client
          .fetchQuery({
            queryKey: getSeyalFeaturesIdentityRolesGetRoleEndpointQueryKey(target.id),
            queryFn: () => seyalFeaturesIdentityRolesGetRoleEndpoint(target.id!),
            staleTime: 0,
          })
          .catch(() => undefined);
      } else {
        await seyalFeaturesIdentityRolesDeleteRoleEndpoint(target.id, options);
        client.removeQueries({
          queryKey: getSeyalFeaturesIdentityRolesGetRoleEndpointQueryKey(target.id),
        });
      }
      void invalidateRoleQueries(client);
      toast.add({ title: restoring ? 'Role restored' : 'Role deleted', type: 'success' });
      setTarget(null);
      if (!restoring) onDeleted?.();
    } catch (failure) {
      if (isAxiosError(failure) && failure.response?.status === 412) {
        setStale(true);
        setError('This role changed elsewhere. Reload it before trying again.');
      } else setError(getErrorMessage(failure, 'Could not change this role.'));
    } finally {
      setBusy(false);
    }
  };
  return (
    <>
      <Button
        variant="outline"
        size="sm"
        disabled={!role.concurrencyToken}
        onClick={() => {
          setTarget(role);
          setError(null);
          setStale(false);
        }}
      >
        {role.deletedAt ? <RotateCcw className="size-4" /> : <Trash2 className="size-4" />}
        {role.deletedAt ? 'Restore' : 'Delete'}
      </Button>
      <Dialog
        open={Boolean(target)}
        onOpenChange={(open) => {
          if (!open && !busy) setTarget(null);
        }}
      >
        <DialogContent layout="one-column">
          <DialogHeader>
            <DialogTitle>{restoring ? 'Restore role?' : 'Delete role?'}</DialogTitle>
            <DialogDescription>
              {restoring
                ? `Restore ${target?.name}? An active role with the same name will prevent restoration.`
                : `Delete ${target?.name}? Roles assigned to users or pending invitations cannot be deleted. You can restore a deleted role later.`}
            </DialogDescription>
          </DialogHeader>
          <DialogBody>
            {error && (
              <p role="alert" className="text-sm text-destructive">
                {error}
              </p>
            )}
          </DialogBody>
          <DialogFooter>
            <Button variant="outline" disabled={busy} onClick={() => setTarget(null)}>
              Cancel
            </Button>
            {stale ? (
              <Button disabled={busy} onClick={() => void reload()}>
                Reload latest
              </Button>
            ) : (
              <Button
                variant={restoring ? 'default' : 'destructive'}
                disabled={busy || !target?.concurrencyToken}
                onClick={() => void execute()}
              >
                {busy ? 'Working…' : restoring ? 'Restore role' : 'Delete role'}
              </Button>
            )}
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
