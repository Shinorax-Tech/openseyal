import { PermissionButton } from '@/components/auth/PermissionButton';
import { useTabState } from '@/hooks/useTabState';
import { ProfileImageActions } from '@/components/common/ProfileImageActions';
import { useState } from 'react';
import { ArrowUp, Pencil } from '@/components/ui/icons';
import { useSeyalFeaturesCoreHRDesignationsGetDesignationEndpoint } from '@/api/endpoints/core-hr/core-hr';
import { DesignationModal } from '@/components/organization/designations/DesignationModal';
import { Avatar, AvatarFallback, AvatarImage } from '@/components/ui/avatar';
import { Tabs, TabsList, TabsTrigger, TabsContent } from '@/components/ui/tabs';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import { usePermissions } from '@/hooks/usePermissions';
import { EntityBadge, EntityLink } from './EntityLink';
import { DetailField, InspectorSection, QueryContent } from './InspectorShared';
import { DesignationList, WorkforceRoster, useRefreshOrganization } from './RelationLists';

export function DesignationInspector({ id }: { id: string }) {
  const query = useSeyalFeaturesCoreHRDesignationsGetDesignationEndpoint(id);
  const designation = query.data;
  const { can } = usePermissions();
  const { setParam } = useEntityInspector();
  const [editing, setEditing] = useState(false);
  const parent = useSeyalFeaturesCoreHRDesignationsGetDesignationEndpoint(
    designation?.parentDesignationId ?? '',
    { query: { enabled: editing && Boolean(designation?.parentDesignationId) } },
  );
  const refresh = useRefreshOrganization(id, 'designations');
  const tabs = ['overview', 'hierarchy', ...(can('employees.read') ? ['staff'] : [])];
  const tab = useTabState({
    storageKey: 'inspector-designation',
    param: 'inspectTab',
    tabs,
    defaultTab: 'overview',
  });
  return (
    <div className="min-h-0 flex-1 overflow-y-auto">
      <QueryContent query={query}>
        {designation && (
          <>
            <div className="space-y-4 border-b bg-card px-6 py-6">
              <div className="flex items-start gap-4">
                <Avatar className="size-14 rounded-2xl">
                  <AvatarImage src={designation.profileImageUrl ?? undefined} alt="" />
                  <AvatarFallback className="rounded-2xl bg-primary/10 text-primary" />
                </Avatar>
                <div className="min-w-0 flex-1">
                  <h2 className="text-xl font-semibold wrap-break-word">{designation.title}</h2>
                  <div className="mt-2 flex flex-wrap gap-2">
                    <EntityBadge
                      type="department"
                      id={designation.departmentId}
                      label={designation.departmentName}
                    />
                  </div>
                </div>
                {
                  <PermissionButton
                    permission="designations.manage"
                    target={designation}
                    variant="outline"
                    size="sm"
                    onClick={() => setEditing(true)}
                  >
                    <Pencil />
                    Edit
                  </PermissionButton>
                }
              </div>
              <div className="text-xs text-muted-foreground">
                <EntityLink
                  type="branch"
                  id={designation.branchId}
                  label={designation.branchName}
                />
              </div>
            </div>
            {can('designations.manage') && !designation.deletedAt && (
              <div className="px-6 pt-4">
                <ProfileImageActions
                  resource="designations"
                  id={id}
                  imageUrl={designation.profileImageUrl}
                  token={designation.profileImageConcurrencyToken}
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
                  <TabsTrigger value="hierarchy">Reporting hierarchy</TabsTrigger>
                  {tabs.includes('staff') && <TabsTrigger value="staff">Staff</TabsTrigger>}
                </TabsList>
                <TabsContent value="overview" className="space-y-4">
                  <InspectorSection title="Designation details">
                    <dl className="grid grid-cols-2 gap-5">
                      <DetailField label="Title">{designation.title}</DetailField>
                      <DetailField label="Department">
                        <EntityLink
                          type="department"
                          id={designation.departmentId}
                          label={designation.departmentName}
                        />
                      </DetailField>
                      <DetailField label="Branch">
                        <EntityLink
                          type="branch"
                          id={designation.branchId}
                          label={designation.branchName}
                        />
                      </DetailField>
                    </dl>
                  </InspectorSection>
                  <InspectorSection title="Reports to">
                    <div className="flex items-center gap-2">
                      <ArrowUp className="size-4 text-muted-foreground" />
                      {designation.parentDesignationId ? (
                        <EntityLink
                          type="designation"
                          id={designation.parentDesignationId}
                          label={designation.parentDesignationTitle}
                        />
                      ) : (
                        <p className="text-sm text-muted-foreground">
                          No parent designation assigned.
                        </p>
                      )}
                    </div>
                  </InspectorSection>
                </TabsContent>
                <TabsContent value="hierarchy" className="space-y-4">
                  <InspectorSection title="Reports to">
                    {designation.parentDesignationId ? (
                      <EntityLink
                        type="designation"
                        id={designation.parentDesignationId}
                        label={designation.parentDesignationTitle}
                      />
                    ) : (
                      <p className="text-sm text-muted-foreground">
                        No parent designation assigned.
                      </p>
                    )}
                  </InspectorSection>
                  <InspectorSection
                    title="Direct subordinate designations"
                    className="overflow-visible"
                  >
                    {tab === 'hierarchy' && (
                      <DesignationList
                        field="parentDesignationId"
                        id={id}
                        paginationClassName="bg-card"
                      />
                    )}
                  </InspectorSection>
                </TabsContent>
                {tabs.includes('staff') && (
                  <TabsContent value="staff">
                    {tab === 'staff' && <WorkforceRoster field="designationId" id={id} />}
                  </TabsContent>
                )}
              </Tabs>
            </div>
            {editing && (
              <DesignationModal
                open
                designation={designation}
                allDesignations={[
                  designation,
                  ...(designation.subDesignations ?? []),
                  ...(parent.data ? [parent.data] : []),
                ]}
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
