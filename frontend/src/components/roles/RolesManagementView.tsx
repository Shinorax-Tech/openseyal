import { useEffect, useState } from 'react';
import { Check, Lock, Pencil, Plus } from '@/components/ui/icons';
import {
  useSeyalFeaturesIdentityRolesBatchDeleteRoleEndpoint,
  useSeyalFeaturesIdentityRolesGetRolesEndpoint,
  useSeyalFeaturesIdentityRolesGetRoleEndpoint,
  useSeyalFeaturesIdentityPermissionsGetPermissionsEndpoint,
} from '@/api/endpoints/identity-access/identity-access';
import type { SeyalFeaturesIdentityRolesRoleResponse as Role } from '@/api/models';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { FilterBar, FilterSearch, IncludeDeletedToggle } from '@/components/common/filters';
import { BatchOperationsBar } from '@/components/organization/batch/BatchOperationsBar';
import { Card, CardHeader, CardTitle, CardContent } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { usePermissions } from '@/hooks/usePermissions';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { getBatchConstraints } from '@/schema';
import { BatchDeleteModal } from '@/components/organization/batch/BatchDeleteModal';
import { useQueryClient } from '@tanstack/react-query';
import { invalidateRoleQueries } from './roleUtils';
import { RoleEditorDialog } from './RoleEditorDialog';
import { RoleLifecycleAction } from './RoleLifecycleAction';

export const RolesManagementView = () => {
  const url = useGridifyUrlParams({
    defaultPageSize: 20,
    defaultOrderBy: 'name',
    managedFilterKeys: ['includeDeleted'],
  });
  const { check, profile } = usePermissions();
  const canManage = check('roles.manage', { global: true }).allowed;
  const [selectedIds, setSelectedIds] = useState<Set<string>>(new Set());
  const [batchDeleteOpen, setBatchDeleteOpen] = useState(false);
  const [editor, setEditor] = useState<Role | 'create' | null>(null);
  const remove = useSeyalFeaturesIdentityRolesBatchDeleteRoleEndpoint();
  const client = useQueryClient();
  const includeDeleted = url.getParam('includeDeleted') === 'true';
  const roleId = url.getParam('role');
  const filter = url.search.trim()
    ? createResourceQueryBuilder('Roles')
        .addResourceCondition('name', ConditionalOperator.Contains, url.search.trim(), false)
        .build().filter
    : undefined;
  const query = useSeyalFeaturesIdentityRolesGetRolesEndpoint({
    page: url.page,
    pageSize: url.pageSize,
    includeDeleted,
    filter,
    orderBy: url.orderBy,
  });
  const roles = query.data?.data ?? [];
  const listedRole = roles.find((role) => role.id === roleId);
  const detail = useSeyalFeaturesIdentityRolesGetRoleEndpoint(roleId ?? '', {
    query: { enabled: Boolean(roleId && !listedRole && !query.isPending), retry: false },
  });
  const selectedRole = roleId ? (listedRole ?? detail.data) : roles[0];
  const permissions = useSeyalFeaturesIdentityPermissionsGetPermissionsEndpoint();
  const selectable = roles.filter(
    (role) => role.id && role.concurrencyToken && !role.deletedAt && !role.isSystemRole,
  );
  const selected = selectable.filter((role) => selectedIds.has(role.id!));
  const limits = getBatchConstraints('Roles');
  useEffect(
    () => setSelectedIds(new Set()),
    [url.page, url.pageSize, url.orderBy, filter, includeDeleted],
  );

  return (
    <div className="flex flex-1 flex-col gap-6">
      <PageHeader
        title="Roles & Permissions"
        actions={
          canManage && (
            <PageHeaderButton onClick={() => setEditor('create')}>
              <Plus /> Create role
            </PageHeaderButton>
          )
        }
      />
      <FilterBar>
        <FilterSearch value={url.search} onValueChange={url.setSearch} placeholder="Search roles" />
        <IncludeDeletedToggle
          id="roles-include-deleted"
          checked={includeDeleted}
          onCheckedChange={(checked) => url.setParam('includeDeleted', checked ? true : null)}
        />
      </FilterBar>
      {query.isError ? (
        <NetworkUnavailable title="Couldn't load roles" onRetry={() => void query.refetch()} />
      ) : (
        <div className="grid items-start gap-6 lg:grid-cols-12">
          <Card className="lg:col-span-4">
            <CardHeader>
              <CardTitle>Roles ({query.data?.count ?? 0})</CardTitle>
            </CardHeader>
            <CardContent className="space-y-3">
              {canManage && selectable.length > 0 && (
                <label className="flex items-center gap-2 text-xs">
                  <Checkbox
                    checked={selected.length === selectable.length}
                    indeterminate={selected.length > 0 && selected.length < selectable.length}
                    onCheckedChange={(checked) =>
                      setSelectedIds(
                        checked ? new Set(selectable.map((role) => role.id!)) : new Set(),
                      )
                    }
                  />
                  Select roles on this page
                </label>
              )}
              {query.isPending ? (
                <p role="status" className="py-8 text-sm text-muted-foreground">
                  Loading roles…
                </p>
              ) : !roles.length ? (
                <p className="py-8 text-sm text-muted-foreground">No roles found.</p>
              ) : (
                roles.map((role) => (
                  <div
                    key={role.id}
                    className={`flex items-start gap-3 rounded-xl border p-3 ${selectedRole?.id === role.id ? 'border-primary/40 bg-primary/10' : ''}`}
                  >
                    {canManage && (
                      <Checkbox
                        className="mt-1"
                        disabled={
                          role.isSystemRole ||
                          Boolean(role.deletedAt) ||
                          !role.id ||
                          !role.concurrencyToken
                        }
                        checked={Boolean(role.id && selectedIds.has(role.id))}
                        aria-label={`Select ${role.name}`}
                        onCheckedChange={(checked) =>
                          setSelectedIds((current) => {
                            const next = new Set(current);
                            if (checked && role.id) next.add(role.id);
                            else if (role.id) next.delete(role.id);
                            return next;
                          })
                        }
                      />
                    )}
                    <button
                      type="button"
                      className="min-w-0 flex-1 text-left"
                      onClick={() => url.setParam('role', role.id, false)}
                      aria-pressed={selectedRole?.id === role.id}
                    >
                      <span className="block text-sm font-semibold wrap-break-word">
                        {role.name}
                      </span>
                      <span className="mt-1 flex flex-wrap gap-1">
                        {role.isSystemRole && (
                          <Badge variant="secondary">
                            <Lock className="size-3" />
                            System
                          </Badge>
                        )}
                        {role.deletedAt && <Badge variant="outline">Deleted</Badge>}
                      </span>
                      {role.isScopedAssignable && (
                        <span className="mt-1 block text-xs text-muted-foreground">
                          Branch and department scopes allowed
                        </span>
                      )}
                    </button>
                  </div>
                ))
              )}
            </CardContent>
            <GridifyPagination
              page={url.page}
              pageSize={url.pageSize}
              totalCount={query.data?.count ?? 0}
              onPageChange={url.setPage}
              onPageSizeChange={url.setPageSize}
              compact
            />
          </Card>
          <Card className="lg:col-span-8">
            <CardHeader className="border-b">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <CardTitle>
                  {selectedRole ? (
                    selectedRole.deletedAt ? (
                      selectedRole.name
                    ) : (
                      <EntityLink type="role" id={selectedRole.id} label={selectedRole.name} />
                    )
                  ) : (
                    'Select a role'
                  )}
                </CardTitle>
                {selectedRole && canManage && (
                  <div className="flex flex-wrap gap-2">
                    {profile?.employeeId &&
                      selectedRole.id &&
                      selectedRole.concurrencyToken &&
                      !selectedRole.isSystemRole &&
                      !selectedRole.deletedAt && (
                        <Button variant="outline" size="sm" onClick={() => setEditor(selectedRole)}>
                          <Pencil /> Edit
                        </Button>
                      )}
                    <RoleLifecycleAction
                      key={selectedRole.id}
                      role={selectedRole}
                      onDeleted={() => {
                        url.setParam('role', null, false);
                        setSelectedIds(new Set());
                      }}
                    />
                  </div>
                )}
              </div>
            </CardHeader>
            <CardContent className="space-y-3 pt-6">
              {detail.isError && !listedRole && roleId ? (
                <NetworkUnavailable
                  title="This role is unavailable"
                  onRetry={() => void detail.refetch()}
                />
              ) : permissions.isError ? (
                <NetworkUnavailable
                  title="Couldn't load permissions"
                  onRetry={() => void permissions.refetch()}
                />
              ) : permissions.isPending || (detail.isPending && roleId && !listedRole) ? (
                <p role="status">Loading permissions…</p>
              ) : selectedRole ? (
                <>
                  <p className="text-sm text-muted-foreground">
                    {selectedRole.deletedAt ? 'Permissions before deletion' : 'Granted permissions'}
                  </p>
                  <div className="grid gap-2 sm:grid-cols-2">
                    {permissions.data?.map((permission) => {
                      const granted = Boolean(
                        permission.code && selectedRole.permissions?.includes(permission.code),
                      );
                      return (
                        <div
                          key={permission.code}
                          className={`flex items-start justify-between gap-2 rounded-xl border p-3 text-sm ${granted ? 'border-success/30 bg-success-soft text-success' : 'text-muted-foreground'}`}
                        >
                          <span>
                            {permission.displayName || permission.name || permission.code}
                            {permission.description && (
                              <span className="mt-1 block text-xs">{permission.description}</span>
                            )}
                          </span>
                          {granted ? (
                            <Check className="size-4 shrink-0" />
                          ) : (
                            <span className="shrink-0 text-xs">No access</span>
                          )}
                        </div>
                      );
                    })}
                  </div>
                </>
              ) : (
                <p className="text-sm text-muted-foreground">
                  Select a role to view its permissions.
                </p>
              )}
            </CardContent>
          </Card>
        </div>
      )}
      {canManage && (
        <BatchOperationsBar
          selectedCount={selected.length}
          entityNamePlural="roles"
          customActions={
            <Button
              size="sm"
              variant="destructive"
              disabled={!limits?.MaxDelete || selected.length > limits.MaxDelete}
              onClick={() => setBatchDeleteOpen(true)}
            >
              Delete selected
            </Button>
          }
          onClearSelection={() => setSelectedIds(new Set())}
        />
      )}
      {editor && (
        <RoleEditorDialog
          role={editor === 'create' ? undefined : editor}
          onClose={() => setEditor(null)}
          onSaved={(role) => {
            if (role.id) url.setParam('role', role.id, false);
          }}
        />
      )}
      <BatchDeleteModal
        open={batchDeleteOpen}
        onOpenChange={setBatchDeleteOpen}
        entityTypeLabel="Roles"
        items={selected.map((role) => ({
          id: role.id!,
          name: role.name ?? '',
          concurrencyToken: role.concurrencyToken,
        }))}
        onExecuteBatchDelete={(items) => remove.mutateAsync({ data: { items } })}
        onSuccess={async () => {
          await invalidateRoleQueries(client);
          setSelectedIds(new Set());
        }}
      />
    </div>
  );
};
