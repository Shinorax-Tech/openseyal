import { PermissionButton } from '@/components/auth/PermissionButton';
import { useTabState } from '@/hooks/useTabState';
import { usePermissions } from '@/hooks/usePermissions';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import { Tabs, TabsList, TabsTrigger, TabsContent } from '@/components/ui/tabs';
import { WorkforceRoster } from './RelationLists';
import { useState } from 'react';
import { Pencil, Shield } from '@/components/ui/icons';
import {
  useSeyalFeaturesIdentityRolesGetRoleEndpoint,
  useSeyalFeaturesIdentityPermissionsGetPermissionsEndpoint,
} from '@/api/endpoints/identity-access/identity-access';
import { Badge } from '@/components/ui/badge';
import { RoleEditorDialog } from '@/components/roles/RoleEditorDialog';
import { RoleLifecycleAction } from '@/components/roles/RoleLifecycleAction';
import { DetailField, InspectorSection, QueryContent } from './InspectorShared';

export function RoleInspector({ id }: { id: string }) {
  const { can, check, profile } = usePermissions();
  const { setParam, close } = useEntityInspector();
  const tab = useTabState({
    storageKey: 'inspector-role',
    param: 'inspectTab',
    tabs: can('employees.read') ? ['overview', 'staff'] : ['overview'],
    defaultTab: 'overview',
  });
  const query = useSeyalFeaturesIdentityRolesGetRoleEndpoint(id);
  const catalog = useSeyalFeaturesIdentityPermissionsGetPermissionsEndpoint();
  const [editing, setEditing] = useState(false);
  const role = query.data;
  const canEdit =
    profile?.employeeId &&
    check('roles.manage', { global: true }).allowed &&
    role?.concurrencyToken &&
    !role.isSystemRole &&
    !role.deletedAt;
  const permissionLabels = new Map(
    catalog.data?.map((permission) => [permission.code, permission]),
  );
  return (
    <div className="min-h-0 flex-1 overflow-y-auto">
      <QueryContent query={query}>
        {role && (
          <>
            <div className="flex items-start gap-4 border-b bg-card p-6">
              <div className="flex size-14 shrink-0 items-center justify-center rounded-2xl bg-primary/10 text-primary">
                <Shield className="size-7" />
              </div>
              <div className="min-w-0 flex-1">
                <h2 className="text-xl font-semibold wrap-break-word">{role.name}</h2>
                <div className="mt-2 flex flex-wrap gap-2">
                  <Badge variant="secondary">
                    {role.isSystemRole ? 'System role' : 'Custom role'}
                  </Badge>
                  {role.deletedAt && <Badge variant="outline">Archived</Badge>}
                </div>
              </div>
              {canEdit && (
                <PermissionButton
                  permission="roles.manage"
                  target={{ global: true }}
                  variant="outline"
                  size="sm"
                  onClick={() => setEditing(true)}
                >
                  <Pencil />
                  Edit
                </PermissionButton>
              )}
              <RoleLifecycleAction role={role} onDeleted={close} />
            </div>
            <div className="p-6">
              <Tabs value={tab} onValueChange={(value) => setParam('inspectTab', value)}>
                <TabsList className="mb-4">
                  <TabsTrigger value="overview">Overview</TabsTrigger>
                  {can('employees.read') && <TabsTrigger value="staff">Assigned staff</TabsTrigger>}
                </TabsList>
                <TabsContent value="overview" className="space-y-4">
                  <InspectorSection title="Assignment scope">
                    <dl className="grid grid-cols-2 gap-5">
                      <DetailField label="Branch and department scopes">
                        {role.isScopedAssignable
                          ? 'Branch and department scopes allowed'
                          : 'Not allowed'}
                      </DetailField>
                      <DetailField label="Role type">
                        {role.isSystemRole ? 'Protected system role' : 'Custom role'}
                      </DetailField>
                    </dl>
                  </InspectorSection>
                  <InspectorSection title="Permissions">
                    <ul className="divide-y">
                      {role.permissions?.map((code) => {
                        const permission = permissionLabels.get(code);
                        return (
                          <li key={code} className="py-3">
                            <p className="text-sm font-medium">
                              {code === '*'
                                ? 'All permissions'
                                : permission?.displayName || permission?.name || code}
                            </p>
                            {permission?.description && (
                              <p className="mt-1 text-xs text-muted-foreground">
                                {permission.description}
                              </p>
                            )}
                          </li>
                        );
                      })}
                    </ul>
                    {!role.permissions?.length && (
                      <p className="text-sm text-muted-foreground">No permissions assigned.</p>
                    )}
                  </InspectorSection>
                </TabsContent>
                {can('employees.read') && (
                  <TabsContent value="staff">
                    {tab === 'staff' && <WorkforceRoster field="roleId" id={id} />}
                  </TabsContent>
                )}
              </Tabs>
            </div>
            {editing && <RoleEditorDialog role={role} onClose={() => setEditing(false)} />}
          </>
        )}
      </QueryContent>
    </div>
  );
}
