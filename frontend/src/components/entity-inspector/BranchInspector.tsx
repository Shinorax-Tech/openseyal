import { PermissionButton } from '@/components/auth/PermissionButton';
import { useTabState } from '@/hooks/useTabState';
import { BranchLeavePolicies } from './BranchLeavePolicies';
import { BranchDocumentRequirements } from './BranchDocumentRequirements';
import { EntityLink } from './EntityLink';
import { useState } from 'react';
import { Building2, MapPin, Pencil } from '@/components/ui/icons';
import { useSeyalFeaturesCoreHRBranchesGetBranchEndpoint } from '@/api/endpoints/core-hr/core-hr';
import { BranchDialog } from '@/components/organization/branches/BranchDialog';
import { BranchAddressModal } from '@/components/organization/branches/BranchAddressModal';
import { Badge } from '@/components/ui/badge';
import { Tabs, TabsList, TabsTrigger, TabsContent } from '@/components/ui/tabs';
import { usePermissions } from '@/hooks/usePermissions';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import {
  DepartmentList,
  DesignationList,
  WorkforceRoster,
  useRefreshOrganization,
} from './RelationLists';
import { DetailField, InspectorSection, QueryContent } from './InspectorShared';
import { BranchHolidays, BranchNotifications, BranchWorkWeek } from './BranchExtras';

export function BranchInspector({ id }: { id: string }) {
  const query = useSeyalFeaturesCoreHRBranchesGetBranchEndpoint(id);
  const branch = query.data;
  const { can } = usePermissions();
  const { setParam, permitted } = useEntityInspector();
  const [action, setAction] = useState<'edit' | 'address' | null>(null);
  const refresh = useRefreshOrganization(id, 'branches');
  const tabs = [
    'overview',
    ...(permitted('department') ? ['departments'] : []),
    ...(permitted('designation') ? ['designations'] : []),
    ...(permitted('leavePolicy') ? ['leavePolicies'] : []),
    ...(can('employees.read') ? ['staff'] : []),
    ...(can('employees.manage') ? ['documents'] : []),
    ...(can('attendance.read') || can('public_holidays.manage') ? ['holidays'] : []),
    ...(can('branch_notifications.manage') ? ['notifications'] : []),
  ];
  const tab = useTabState({
    storageKey: 'inspector-branch',
    param: 'inspectTab',
    tabs,
    defaultTab: 'overview',
  });
  return (
    <div className="min-h-0 flex-1 overflow-y-auto">
      <QueryContent query={query}>
        {branch && (
          <>
            <div className="space-y-4 border-b bg-card px-6 py-6">
              <div className="flex items-start gap-4">
                <div className="flex size-14 shrink-0 items-center justify-center rounded-2xl bg-primary/10 text-primary">
                  <Building2 className="size-7" />
                </div>
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <h2 className="text-xl font-semibold wrap-break-word">{branch.name}</h2>
                    {branch.isHq && <Badge variant="secondary">Headquarters</Badge>}
                  </div>
                  <p className="mt-1 text-sm text-muted-foreground">{branch.code}</p>
                </div>
                {
                  <PermissionButton
                    permission="organization.manage"
                    target={{ branchId: branch.id }}
                    variant="outline"
                    size="sm"
                    onClick={() => setAction('edit')}
                  >
                    <Pencil />
                    Edit
                  </PermissionButton>
                }
              </div>
              <div className="flex flex-wrap gap-x-5 gap-y-1 text-xs text-muted-foreground">
                <span>{branch.timezone || 'Timezone not set'}</span>
                <span>{branch.currency || 'Currency not set'}</span>
                <span>{branch.address?.city || 'Location not set'}</span>
              </div>
            </div>
            <div className="p-6">
              <Tabs value={tab} onValueChange={(value) => setParam('inspectTab', value)}>
                <TabsList className="mb-4 flex h-auto w-full flex-wrap justify-start">
                  <TabsTrigger value="overview">Overview</TabsTrigger>
                  {tabs.includes('departments') && (
                    <TabsTrigger value="departments">Departments</TabsTrigger>
                  )}
                  {tabs.includes('designations') && (
                    <TabsTrigger value="designations">Designations</TabsTrigger>
                  )}
                  {tabs.includes('staff') && <TabsTrigger value="staff">Staff</TabsTrigger>}
                  {tabs.includes('documents') && (
                    <TabsTrigger value="documents">Documents</TabsTrigger>
                  )}
                  {tabs.includes('holidays') && (
                    <TabsTrigger value="holidays">Holidays</TabsTrigger>
                  )}
                  {tabs.includes('notifications') && (
                    <TabsTrigger value="notifications">Notifications</TabsTrigger>
                  )}
                  {tabs.includes('leavePolicies') && (
                    <TabsTrigger value="leavePolicies">Leave policies</TabsTrigger>
                  )}
                </TabsList>
                <TabsContent value="overview" className="space-y-4">
                  <InspectorSection title="Branch details">
                    <dl className="grid grid-cols-2 gap-5">
                      <DetailField label="Code">{branch.code}</DetailField>
                      <DetailField label="Headquarters">{branch.isHq ? 'Yes' : 'No'}</DetailField>
                      <DetailField label="Timezone">{branch.timezone}</DetailField>
                      <DetailField label="Currency">{branch.currency}</DetailField>
                      <DetailField label="Employee ID pattern">
                        <code className="text-xs">{branch.employeeCodePattern}</code>
                      </DetailField>
                      <DetailField label="Work week">
                        <EntityLink
                          type="workWeekProfile"
                          id={branch.workWeekProfileId}
                          label={branch.workWeekProfileName}
                        />
                      </DetailField>
                    </dl>
                  </InspectorSection>
                  <InspectorSection title="Location">
                    <div className="flex items-start justify-between gap-3">
                      <div className="space-y-3">
                        <p className="text-sm">
                          {branch.address
                            ? [
                                branch.address.addressLine,
                                branch.address.city,
                                branch.address.state,
                                branch.address.zip,
                                branch.address.country,
                              ]
                                .filter(Boolean)
                                .join(', ') || 'Address not set.'
                            : 'Address not set.'}
                        </p>
                        {branch.address?.lat != null && branch.address.long != null && (
                          <a
                            className="inline-flex items-center gap-1 text-xs text-primary underline-offset-4 hover:underline"
                            href={`https://www.openstreetmap.org/?mlat=${branch.address.lat}&mlon=${branch.address.long}#map=16/${branch.address.lat}/${branch.address.long}`}
                            target="_blank"
                            rel="noreferrer"
                          >
                            <MapPin className="size-3" />
                            {branch.address.lat}, {branch.address.long}
                          </a>
                        )}
                      </div>
                      {
                        <PermissionButton
                          permission="organization.manage"
                          target={{ branchId: branch.id }}
                          variant="ghost"
                          size="sm"
                          onClick={() => setAction('address')}
                        >
                          Edit address
                        </PermissionButton>
                      }
                    </div>
                  </InspectorSection>
                  {tab === 'overview' &&
                    branch.workWeekProfileId &&
                    (can('attendance.read') || can('attendance.manage')) && (
                      <BranchWorkWeek id={branch.workWeekProfileId} />
                    )}
                </TabsContent>
                <TabsContent value="departments">
                  {tabs.includes('departments') && tab === 'departments' && (
                    <DepartmentList branchId={id} />
                  )}
                </TabsContent>
                <TabsContent value="designations">
                  {tabs.includes('designations') && tab === 'designations' && (
                    <DesignationList field="branchId" id={id} />
                  )}
                </TabsContent>
                {tabs.includes('staff') && (
                  <TabsContent value="staff">
                    {tab === 'staff' && <WorkforceRoster field="branchId" id={id} />}
                  </TabsContent>
                )}
                {tabs.includes('documents') && (
                  <TabsContent value="documents">
                    {tab === 'documents' && <BranchDocumentRequirements id={id} />}
                  </TabsContent>
                )}
                {tabs.includes('holidays') && (
                  <TabsContent value="holidays">
                    {tab === 'holidays' && <BranchHolidays id={id} />}
                  </TabsContent>
                )}
                {tabs.includes('notifications') && (
                  <TabsContent value="notifications">
                    {tab === 'notifications' && <BranchNotifications id={id} />}
                  </TabsContent>
                )}
                {tabs.includes('leavePolicies') && (
                  <TabsContent value="leavePolicies">
                    {tab === 'leavePolicies' && <BranchLeavePolicies id={id} />}
                  </TabsContent>
                )}
              </Tabs>
            </div>
            {action === 'edit' && (
              <BranchDialog
                open
                branch={branch}
                onOpenChange={(open) => {
                  if (!open) setAction(null);
                }}
                onSuccess={refresh}
              />
            )}
            {action === 'address' && (
              <BranchAddressModal
                open
                branch={branch}
                onOpenChange={(open) => {
                  if (!open) setAction(null);
                }}
                onSuccess={refresh}
              />
            )}
          </>
        )}
      </QueryContent>
    </div>
  );
}
