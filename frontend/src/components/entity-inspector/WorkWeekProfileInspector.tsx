import { PermissionButton } from '@/components/auth/PermissionButton';
import { useTabState } from '@/hooks/useTabState';
import { useState } from 'react';
import { CalendarDays, Pencil } from '@/components/ui/icons';
import { useSeyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfileEndpoint } from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { useSeyalFeaturesCoreHRBranchesGetBranchesEndpoint } from '@/api/endpoints/core-hr/core-hr';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { getWorkWeekDays, getWorkWeekMatrix } from '@/lib/workWeek';
import { usePermissions } from '@/hooks/usePermissions';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import { WorkWeekOccurrenceMatrix } from '@/components/attendance/admin/WorkWeekOccurrenceMatrix';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { Badge } from '@/components/ui/badge';
import { Tabs, TabsList, TabsTrigger, TabsContent } from '@/components/ui/tabs';
import { InspectorSection, QueryContent, useInspectorPage } from './InspectorShared';
import { EntityBadge, EntityLink } from './EntityLink';
import { WorkforceRoster } from './RelationLists';
import { WorkWeekEditorDialog } from '@/components/attendance/admin/WorkWeekEditorDialog';

function ProfileBranches({ id }: { id: string }) {
  const { page, setPage } = useInspectorPage('inspectBranchesPage');
  const query = useSeyalFeaturesCoreHRBranchesGetBranchesEndpoint({
    ...createResourceQueryBuilder('Branches')
      .addResourceCondition('workWeekProfileId', ConditionalOperator.Equal, id)
      .addResourceOrderBy('name')
      .setPage(page)
      .setPageSize(10)
      .build(),
    includeDeleted: false,
  });
  return (
    <QueryContent query={query} empty={query.data?.data?.length === 0}>
      <ul className="divide-y">
        {query.data?.data?.map((branch) => (
          <li key={branch.id} className="flex items-center justify-between gap-3 py-3">
            <EntityLink type="branch" id={branch.id} label={branch.name} code={branch.code} />
            {branch.isHq && <Badge variant="outline">Headquarters</Badge>}
          </li>
        ))}
      </ul>
      <GridifyPagination
        sticky
        page={page}
        pageSize={10}
        totalCount={query.data?.count ?? 0}
        onPageChange={setPage}
        compact
      />
    </QueryContent>
  );
}

export function WorkWeekProfileInspector({ id }: { id: string }) {
  const query = useSeyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfileEndpoint(id);
  const profile = query.data;
  const { can } = usePermissions();
  const { setParam, permitted } = useEntityInspector();
  const tabs = [
    'overview',
    ...(can('employees.read') ? ['staff'] : []),
    ...(permitted('branch') ? ['branches'] : []),
  ];
  const tab = useTabState({
    storageKey: 'inspector-work-week-profile',
    param: 'inspectTab',
    tabs,
    defaultTab: 'overview',
  });
  const [editing, setEditing] = useState(false);
  return (
    <div className="min-h-0 flex-1 overflow-y-auto">
      <QueryContent query={query}>
        {profile && (
          <>
            <div className="flex items-start gap-4 border-b bg-card p-6">
              <div className="flex size-14 shrink-0 items-center justify-center rounded-2xl bg-primary/10 text-primary">
                <CalendarDays className="size-7" />
              </div>
              <div className="min-w-0 flex-1">
                <h2 className="text-xl font-semibold wrap-break-word">{profile.name}</h2>
                <div className="mt-2 flex flex-wrap gap-2">
                  {profile.branchId ? (
                    <EntityBadge type="branch" id={profile.branchId} label={profile.branchName} />
                  ) : (
                    <Badge variant="outline">Organization-wide</Badge>
                  )}
                  {profile.deletedAt && <Badge variant="outline">Archived</Badge>}
                </div>
              </div>
              {!profile.deletedAt && (
                <PermissionButton
                  permission="attendance.manage"
                  target={{ branchId: profile.branchId, global: !profile.branchId }}
                  variant="outline"
                  size="sm"
                  onClick={() => setEditing(true)}
                >
                  <Pencil />
                  Edit
                </PermissionButton>
              )}
            </div>
            <div className="p-6">
              <Tabs value={tab} onValueChange={(value) => setParam('inspectTab', value)}>
                <TabsList className="mb-4 flex h-auto flex-wrap">
                  <TabsTrigger value="overview">Overview</TabsTrigger>
                  {tabs.includes('staff') && (
                    <TabsTrigger value="staff">Staff assignments</TabsTrigger>
                  )}
                  {tabs.includes('branches') && (
                    <TabsTrigger value="branches">Branch defaults</TabsTrigger>
                  )}
                </TabsList>
                <TabsContent value="overview" className="space-y-4">
                  {profile.description && (
                    <InspectorSection title="About this schedule">
                      <p className="text-sm">{profile.description}</p>
                    </InspectorSection>
                  )}
                  <InspectorSection title="Working days">
                    <p className="mb-3 text-xs text-muted-foreground">
                      Working days for each weekday’s first through fifth occurrence in a month.
                    </p>
                    <WorkWeekOccurrenceMatrix
                      days={getWorkWeekDays()}
                      matrix={getWorkWeekMatrix(profile)}
                    />
                  </InspectorSection>
                </TabsContent>
                {tabs.includes('staff') && (
                  <TabsContent value="staff">
                    {tab === 'staff' && <WorkforceRoster field="workWeekProfileId" id={id} />}
                  </TabsContent>
                )}
                {tabs.includes('branches') && (
                  <TabsContent value="branches">
                    {tab === 'branches' && <ProfileBranches id={id} />}
                  </TabsContent>
                )}
              </Tabs>
            </div>
            {editing && (
              <WorkWeekEditorDialog profile={profile} onClose={() => setEditing(false)} />
            )}
          </>
        )}
      </QueryContent>
    </div>
  );
}
