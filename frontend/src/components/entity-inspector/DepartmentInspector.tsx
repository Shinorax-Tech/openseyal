import { PermissionButton } from '@/components/auth/PermissionButton';
import { useTabState } from '@/hooks/useTabState';
import { ProfileImageActions } from '@/components/common/ProfileImageActions';
import { useState } from 'react';
import { Pencil, Users } from '@/components/ui/icons';
import { useSeyalFeaturesCoreHRDepartmentsGetDepartmentEndpoint } from '@/api/endpoints/core-hr/core-hr';
import { DepartmentModal } from '@/components/organization/departments/DepartmentModal';
import { Avatar, AvatarFallback, AvatarImage } from '@/components/ui/avatar';
import { Badge } from '@/components/ui/badge';
import { Tabs, TabsList, TabsTrigger, TabsContent } from '@/components/ui/tabs';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import { usePermissions } from '@/hooks/usePermissions';
import { EntityBadge } from './EntityLink';
import { DetailField, InspectorSection, QueryContent } from './InspectorShared';
import { DesignationList, WorkforceRoster, useRefreshOrganization } from './RelationLists';

export function DepartmentInspector({ id }: { id: string }) {
  const query = useSeyalFeaturesCoreHRDepartmentsGetDepartmentEndpoint(id);
  const department = query.data;
  const { can } = usePermissions();
  const { setParam, permitted } = useEntityInspector();
  const [editing, setEditing] = useState(false);
  const refresh = useRefreshOrganization(id, 'departments');
  const tabs = [
    'overview',
    ...(permitted('designation') ? ['designations'] : []),
    ...(can('employees.read') ? ['staff'] : []),
  ];
  const tab = useTabState({
    storageKey: 'inspector-department',
    param: 'inspectTab',
    tabs,
    defaultTab: 'overview',
  });
  return (
    <div className="min-h-0 flex-1 overflow-y-auto">
      <QueryContent query={query}>
        {department && (
          <>
            <div className="space-y-4 border-b bg-card px-6 py-6">
              <div className="flex items-start gap-4">
                <Avatar className="size-14 rounded-2xl">
                  <AvatarImage src={department.profileImageUrl ?? undefined} alt="" />
                  <AvatarFallback className="rounded-2xl bg-primary/10 text-primary" />
                </Avatar>
                <div className="min-w-0 flex-1">
                  <h2 className="text-xl font-semibold wrap-break-word">{department.name}</h2>
                  <div className="mt-2">
                    <EntityBadge
                      type="branch"
                      id={department.branchId}
                      label={department.branchName}
                    />
                  </div>
                </div>
                {
                  <PermissionButton
                    permission="departments.manage"
                    target={{ branchId: department.branchId, departmentId: department.id }}
                    variant="outline"
                    size="sm"
                    onClick={() => setEditing(true)}
                  >
                    <Pencil />
                    Edit
                  </PermissionButton>
                }
              </div>
              <Badge variant="outline" className="gap-2">
                <Users className="size-3" />
                {department.employeeCount ?? 0} staff
              </Badge>
            </div>
            {can('departments.manage') && !department.deletedAt && (
              <div className="px-6 pt-4">
                <ProfileImageActions
                  resource="departments"
                  id={id}
                  imageUrl={department.profileImageUrl}
                  token={department.profileImageConcurrencyToken}
                  onSaved={async () => {
                    await refresh();
                  }}
                />
              </div>
            )}
            <div className="p-6">
              <Tabs value={tab} onValueChange={(value) => setParam('inspectTab', value)}>
                <TabsList className="mb-4 flex h-auto w-full flex-wrap justify-start">
                  <TabsTrigger value="overview">Overview</TabsTrigger>
                  {tabs.includes('designations') && (
                    <TabsTrigger value="designations">Designations</TabsTrigger>
                  )}
                  {tabs.includes('staff') && <TabsTrigger value="staff">Staff</TabsTrigger>}
                </TabsList>
                <TabsContent value="overview" className="space-y-4">
                  <InspectorSection title="Department details">
                    <dl className="grid grid-cols-2 gap-5">
                      <DetailField label="Name">{department.name}</DetailField>
                      <DetailField label="Branch">
                        <EntityBadge
                          type="branch"
                          id={department.branchId}
                          label={department.branchName}
                        />
                      </DetailField>
                      <DetailField label="Staff">{department.employeeCount ?? 0}</DetailField>
                    </dl>
                  </InspectorSection>
                </TabsContent>
                <TabsContent value="designations">
                  {tabs.includes('designations') && tab === 'designations' && (
                    <DesignationList field="departmentId" id={id} />
                  )}
                </TabsContent>
                {tabs.includes('staff') && (
                  <TabsContent value="staff">
                    {tab === 'staff' && <WorkforceRoster field="departmentId" id={id} />}
                  </TabsContent>
                )}
              </Tabs>
            </div>
            {editing && (
              <DepartmentModal
                open
                department={department}
                onOpenChange={setEditing}
                onSuccess={refresh}
              />
            )}
          </>
        )}
      </QueryContent>
    </div>
  );
}
