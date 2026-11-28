import { LeaveRequestInspector } from './LeaveRequestInspector';
import { getSeyalFeaturesLeaveManagementRequestsGetRequestEndpointQueryOptions } from '@/api/endpoints/leave-management/leave-management';
import { LeavePolicyInspector } from './LeavePolicyInspector';
import { WorkWeekProfileInspector } from './WorkWeekProfileInspector';
import { ShiftInspector } from './ShiftInspector';
import {
  getSeyalFeaturesAttendanceShiftsGetShiftEndpointQueryOptions,
  getSeyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfileEndpointQueryOptions,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { getSeyalFeaturesLeaveManagementLeavePoliciesGetLeavePolicyEndpointQueryOptions } from '@/api/endpoints/leave-policies/leave-policies';
import { getEnumLabel } from '@/schema';
import { RoleInspector } from './RoleInspector';
import { getSeyalFeaturesIdentityRolesGetRoleEndpointQueryOptions } from '@/api/endpoints/identity-access/identity-access';
import { useEffect, useRef } from 'react';
import { DesignationInspector } from './DesignationInspector';
import { DepartmentInspector } from './DepartmentInspector';
import { BranchInspector } from './BranchInspector';
import { useQueries } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { ArrowLeft, ExternalLink, X } from '@/components/ui/icons';
import { Sheet, SheetContent, SheetBody, SheetHeader, SheetTitle } from '@/components/ui/sheet';
import { Button } from '@/components/ui/button';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import { entityKey, inspectorEntities, type InspectorEntity } from '@/lib/entityInspector';
import * as api from '@/api/endpoints/core-hr/core-hr';
import { EmployeeInspector } from './EmployeeInspector';

const inspectorViews = {
  employee: EmployeeInspector,
  leaveRequest: LeaveRequestInspector,
  branch: BranchInspector,
  department: DepartmentInspector,
  designation: DesignationInspector,
  role: RoleInspector,
  shift: ShiftInspector,
  workWeekProfile: WorkWeekProfileInspector,
  leavePolicy: LeavePolicyInspector,
};

function entityQuery(entity: InspectorEntity) {
  switch (entity.type) {
    case 'leaveRequest':
      return getSeyalFeaturesLeaveManagementRequestsGetRequestEndpointQueryOptions(entity.id, {
        query: {
          select: (data) =>
            getEnumLabel('LeaveRequests', 'type', data.type ?? '') || 'Leave request',
        },
      });
    case 'role':
      return getSeyalFeaturesIdentityRolesGetRoleEndpointQueryOptions(entity.id, {
        query: { select: (data) => data.name || 'Role' },
      });
    case 'shift':
      return getSeyalFeaturesAttendanceShiftsGetShiftEndpointQueryOptions(entity.id, {
        query: { select: (data) => data.name || 'Shift' },
      });
    case 'workWeekProfile':
      return getSeyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfileEndpointQueryOptions(
        entity.id,
        { query: { select: (data) => data.name || 'Work week profile' } },
      );
    case 'leavePolicy':
      return getSeyalFeaturesLeaveManagementLeavePoliciesGetLeavePolicyEndpointQueryOptions(
        entity.id,
        { includeDeleted: false },
        {
          query: {
            select: (data) =>
              getEnumLabel('LeavePolicies', 'type', data.type ?? '') || 'Leave policy',
          },
        },
      );
    case 'employee':
      return api.getSeyalFeaturesCoreHREmployeesGetEmployeeEndpointQueryOptions(entity.id, {
        query: { select: (data) => [data.firstName, data.lastName].filter(Boolean).join(' ') },
      });
    case 'branch':
      return api.getSeyalFeaturesCoreHRBranchesGetBranchEndpointQueryOptions(entity.id, {
        query: { select: (data) => data.name || 'Branch' },
      });
    case 'department':
      return api.getSeyalFeaturesCoreHRDepartmentsGetDepartmentEndpointQueryOptions(entity.id, {
        query: { select: (data) => data.name || 'Department' },
      });
    case 'designation':
      return api.getSeyalFeaturesCoreHRDesignationsGetDesignationEndpointQueryOptions(entity.id, {
        query: { select: (data) => data.title || 'Designation' },
      });
  }
}

export function EntityInspectorDrawer() {
  const { active, stack, permitted, close, back, goTo } = useEntityInspector();
  const labels = useQueries({
    queries: stack.map((entity) => ({
      ...entityQuery(entity),
      enabled: permitted(entity.type),
      retry: false,
    })),
  });
  const titleRef = useRef<HTMLHeadingElement>(null);
  const activeKey = active ? entityKey(active) : '';
  useEffect(() => {
    titleRef.current?.focus({ preventScroll: true });
  }, [activeKey]);
  if (!active) return null;
  const Inspector = inspectorViews[active.type];
  return (
    <Sheet
      open
      onOpenChange={(open, details) => {
        if (!open) {
          if (details.reason === 'escape-key') back();
          else close();
        }
      }}
    >
      <SheetContent showCloseButton={false} className="bg-background">
        <SheetHeader className="pr-4">
          <div className="flex items-center gap-2">
            {stack.length > 1 && (
              <Button variant="ghost" size="icon-sm" aria-label="Go back" onClick={back}>
                <ArrowLeft />
              </Button>
            )}
            <SheetTitle ref={titleRef} tabIndex={-1} className="flex-1 outline-none">
              {inspectorEntities[active.type].label}
            </SheetTitle>
            <Button
              variant="ghost"
              size="icon-sm"
              nativeButton={false}
              render={<Link to={inspectorEntities[active.type].path} />}
              aria-label="Open management page"
            >
              <ExternalLink />
            </Button>
            <Button variant="ghost" size="icon-sm" aria-label="Close inspector" onClick={close}>
              <X />
            </Button>
          </div>
          {stack.length > 1 && (
            <nav
              aria-label="Inspection history"
              className="flex flex-wrap gap-1 text-xs text-muted-foreground"
            >
              {stack.map((entity, index) => (
                <span key={entityKey(entity)} className="inline-flex items-center gap-1">
                  {index > 0 && <span aria-hidden>›</span>}
                  <button
                    type="button"
                    onClick={() => goTo(index)}
                    disabled={index === stack.length - 1}
                    aria-current={index === stack.length - 1 ? 'page' : undefined}
                    className="max-w-40 truncate rounded px-1 py-1 hover:text-foreground hover:underline disabled:text-foreground disabled:no-underline"
                  >
                    {(permitted(entity.type) && labels[index]?.data) ||
                      inspectorEntities[entity.type].label}
                  </button>
                </span>
              ))}
            </nav>
          )}
        </SheetHeader>
        <SheetBody className="flex flex-col overflow-hidden p-0">
          {!permitted(active.type) ? (
            <div className="space-y-3 p-6">
              <p>You don’t have access to this record.</p>
              <Button variant="outline" onClick={back}>
                Go back
              </Button>
            </div>
          ) : (
            <div key={entityKey(active)} className="flex min-h-0 flex-1 flex-col">
              <Inspector id={active.id} />
            </div>
          )}
        </SheetBody>
      </SheetContent>
    </Sheet>
  );
}
