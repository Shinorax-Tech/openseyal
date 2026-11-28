import { PermissionButton } from '@/components/auth/PermissionButton';
import { useTabState } from '@/hooks/useTabState';
import { useState } from 'react';
import { Clock, Pencil } from '@/components/ui/icons';
import { useSeyalFeaturesAttendanceShiftsGetShiftEndpoint } from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { usePermissions } from '@/hooks/usePermissions';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import { Badge } from '@/components/ui/badge';
import { Tabs, TabsList, TabsTrigger, TabsContent } from '@/components/ui/tabs';
import { DetailField, InspectorSection, QueryContent } from './InspectorShared';
import { EntityBadge } from './EntityLink';
import { WorkforceRoster } from './RelationLists';
import { ShiftEditor } from './ShiftEditor';

export function ShiftInspector({ id }: { id: string }) {
  const query = useSeyalFeaturesAttendanceShiftsGetShiftEndpoint(id);
  const shift = query.data;
  const { can } = usePermissions();
  const { setParam } = useEntityInspector();
  const tab = useTabState({
    storageKey: 'inspector-shift',
    param: 'inspectTab',
    tabs: can('employees.read') ? ['overview', 'staff'] : ['overview'],
    defaultTab: 'overview',
  });
  const [editing, setEditing] = useState(false);
  return (
    <div className="min-h-0 flex-1 overflow-y-auto">
      <QueryContent query={query}>
        {shift && (
          <>
            <div className="space-y-4 border-b bg-card p-6">
              <div className="flex items-start gap-4">
                <div className="flex size-14 shrink-0 items-center justify-center rounded-2xl bg-primary/10 text-primary">
                  <Clock className="size-7" />
                </div>
                <div className="min-w-0 flex-1">
                  <h2 className="text-xl font-semibold wrap-break-word">{shift.name}</h2>
                  <div className="mt-2 flex flex-wrap gap-2">
                    <Badge variant="secondary">
                      {shift.isFlexibleHours ? 'Flexible hours' : 'Fixed hours'}
                    </Badge>
                    {shift.branchId ? (
                      <EntityBadge type="branch" id={shift.branchId} label={shift.branchName} />
                    ) : (
                      <Badge variant="outline">Organization-wide</Badge>
                    )}
                    {shift.deletedAt && <Badge variant="outline">Archived</Badge>}
                  </div>
                </div>
                {!shift.deletedAt && (
                  <PermissionButton
                    permission="attendance.manage"
                    target={{ branchId: shift.branchId, global: !shift.branchId }}
                    variant="outline"
                    size="sm"
                    onClick={() => setEditing(true)}
                  >
                    <Pencil />
                    Edit
                  </PermissionButton>
                )}
              </div>
              <p className="text-xs text-muted-foreground">
                {shift.employeeCount ?? 0} assigned staff
              </p>
            </div>
            <div className="p-6">
              <Tabs value={tab} onValueChange={(value) => setParam('inspectTab', value)}>
                <TabsList className="mb-4">
                  <TabsTrigger value="overview">Overview</TabsTrigger>
                  {can('employees.read') && <TabsTrigger value="staff">Assigned staff</TabsTrigger>}
                </TabsList>
                <TabsContent value="overview" className="space-y-4">
                  <InspectorSection title="Schedule">
                    <dl className="grid grid-cols-2 gap-5">
                      <DetailField label="Start time">{shift.startTime}</DetailField>
                      <DetailField label="End time">{shift.endTime}</DetailField>
                      <DetailField label="Expected duration">
                        {shift.expectedMinutes != null ? `${shift.expectedMinutes} minutes` : '-'}
                      </DetailField>
                      <DetailField label="Remote check-in">
                        {shift.isRemoteAllowed ? 'Allowed' : 'Not allowed'}
                      </DetailField>
                    </dl>
                  </InspectorSection>
                  <InspectorSection title="Working periods">
                    {shift.workingPeriods?.length ? (
                      <ul className="divide-y">
                        {shift.workingPeriods.map((period, index) => (
                          <li
                            key={index}
                            className="flex flex-wrap items-center justify-between gap-2 py-3 text-sm"
                          >
                            <span>Period {index + 1}</span>
                            <span className="font-mono">
                              {period.startTime ?? '-'}
                              {period.startDayOffset
                                ? ` (+${period.startDayOffset} days)`
                                : ''} → {period.endTime ?? '-'}
                              {period.endDayOffset ? ` (+${period.endDayOffset} days)` : ''}
                            </span>
                          </li>
                        ))}
                      </ul>
                    ) : (
                      <p className="text-sm text-muted-foreground">
                        No separate working periods configured.
                      </p>
                    )}
                  </InspectorSection>
                  <InspectorSection title="Attendance rules">
                    <dl className="grid grid-cols-2 gap-5">
                      <DetailField label="Check-in grace">
                        {shift.gracePeriodMinutes != null
                          ? `${shift.gracePeriodMinutes} minutes`
                          : '-'}
                      </DetailField>
                      <DetailField label="Check-out grace">
                        {shift.checkoutGraceMinutes != null
                          ? `${shift.checkoutGraceMinutes} minutes`
                          : '-'}
                      </DetailField>
                      <DetailField label="Maximum open session">
                        {shift.maximumOpenMinutes != null
                          ? `${shift.maximumOpenMinutes} minutes`
                          : '-'}
                      </DetailField>
                    </dl>
                  </InspectorSection>
                </TabsContent>
                {can('employees.read') && (
                  <TabsContent value="staff">
                    {tab === 'staff' && <WorkforceRoster field="shiftId" id={id} />}
                  </TabsContent>
                )}
              </Tabs>
            </div>
            {editing && <ShiftEditor shift={shift} onClose={() => setEditing(false)} />}
          </>
        )}
      </QueryContent>
    </div>
  );
}
