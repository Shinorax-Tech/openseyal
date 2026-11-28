import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { usePermissions } from '@/hooks/usePermissions';
import { PageHeader } from '@/components/common/PageHeader';
import React from 'react';
import { useNavigate, useOutletContext } from 'react-router-dom';
import { Calendar, ShieldCheck } from '@/components/ui/icons';
import { Card } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { MetricStrip } from '@/components/common/MetricStrip';
import { QuickActionsBar } from './QuickActionsBar';
import { DashboardOutletContext } from '@/components/layout/DashboardLayout';
import {
  useSeyalFeaturesAttendanceShiftsGetShiftEndpoint,
  useSeyalFeaturesAttendancePublicHolidaysGetMyPublicHolidaysEndpoint,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { useSeyalFeaturesIdentityProfileGetMeEndpoint } from '@/api/endpoints/identity-access/identity-access';
import { format } from 'date-fns';
import { toast } from '@/components/ui/toast';
import { useAttendancePunch } from '@/hooks/useAttendancePunch';

export interface DashboardOverviewProps {
  searchQuery?: string;
  onNavigateTab?: (tabId: string) => void;
  onOpenActionModal?: (modalId: string) => void;
}

export const DashboardOverview: React.FC<DashboardOverviewProps> = ({
  onNavigateTab,
  onOpenActionModal: onOpenActionModalProp,
}) => {
  const navigate = useNavigate();
  const { screen, can } = usePermissions();
  const outletCtx = useOutletContext<DashboardOutletContext>() || {};

  const onOpenActionModal = onOpenActionModalProp || outletCtx.onOpenActionModal || (() => {});

  const { todayData, toggle, isPending, isLocating } = useAttendancePunch();
  const { data: profile } = useSeyalFeaturesIdentityProfileGetMeEndpoint();
  const { data: shift } = useSeyalFeaturesAttendanceShiftsGetShiftEndpoint(profile?.shiftId ?? '', {
    query: { enabled: Boolean(profile?.shiftId) && can('attendance.read') },
  });
  const { data: holidaysData } =
    useSeyalFeaturesAttendancePublicHolidaysGetMyPublicHolidaysEndpoint(undefined, {
      query: { enabled: Boolean(profile?.employeeId) },
    });
  const clockedIn = Boolean(todayData?.isClockedIn);
  const nextHoliday = (holidaysData ?? [])
    .filter((holiday) => holiday.date && holiday.date >= format(new Date(), 'yyyy-MM-dd'))
    .sort((a, b) => (a.date ?? '').localeCompare(b.date ?? ''))[0];

  const handleNavigate = (pathOrNav: string) => {
    onNavigateTab?.(pathOrNav);
    const target = pathOrNav.startsWith('/') ? pathOrNav : `/${pathOrNav}`;
    navigate(target);
  };

  const handleClockToggle = async () => {
    const result = await toggle();
    if (result.success) {
      toast.add({
        title: result.action === 'out' ? 'Clocked out' : 'Clocked in',
        description: result.message,
        type: 'success',
      });
    } else {
      toast.add({
        title: result.action === 'out' ? 'Could not clock out' : 'Could not clock in',
        description: result.message,
        type: 'error',
      });
    }
  };

  return (
    <div className="flex flex-1 flex-col gap-6">
      <PageHeader
        title="Workspace Hub"
        actions={
          <>
            <QuickActionsBar
              clockedIn={clockedIn}
              clockActionPending={isPending || isLocating}
              onClockToggle={handleClockToggle}
              onInviteMember={() => onOpenActionModal('invite')}
              onApplyLeave={() => onOpenActionModal('leave')}
              onManageDepts={() => handleNavigate('/organization/departments')}
            />
            <PageHeaderButton
              access={screen('/payroll')}
              variant="outline"
              onClick={() => handleNavigate('/payroll')}
            >
              Payroll ledger
            </PageHeaderButton>
          </>
        }
      />

      <MetricStrip
        items={[
          {
            label: 'Attendance today',
            value: todayData ? (clockedIn ? 'Clocked in' : 'Clocked out') : '-',
          },
          {
            label: 'Hours worked',
            value:
              todayData?.totalHoursWorked != null
                ? `${todayData.totalHoursWorked.toFixed(1)} hrs`
                : '-',
          },
          { label: 'Shift', value: shift?.name ?? profile?.shiftName ?? 'Unassigned' },
          { label: 'Next holiday', value: nextHoliday?.date ?? 'None scheduled' },
        ]}
      />

      {/* Main Grid: Left Column (Activity & Financial Summary) & Right Column (Schedules) */}
      <div className="grid flex-1 grid-cols-1 gap-6 lg:grid-cols-12">
        {/* Right Column (4 of 12): Operations & Schedules Widget */}
        <div className="flex flex-col gap-5 lg:col-span-12">
          {/* Shift & Calendar Card */}
          <Card className="flex flex-col gap-4 border border-border bg-card p-5 text-card-foreground shadow-xs">
            <div className="flex items-center justify-between">
              <div className="flex items-center gap-2">
                <Calendar className="size-4 text-primary" />
                <h3 className="text-xs font-bold tracking-wider text-foreground uppercase">
                  Operational Shifts
                </h3>
              </div>
              <Button
                variant="link"
                size="sm"
                access={screen('/attendance/policies')}
                onClick={() => handleNavigate('/attendance/policies')}
                className="h-auto cursor-pointer p-0 text-[11px] font-semibold text-primary hover:text-primary/80"
              >
                Manage
              </Button>
            </div>

            <div className="flex items-center justify-between rounded-xl border border-border/80 bg-muted/50 p-3.5">
              <div>
                <p className="text-xs font-bold text-foreground">
                  {shift?.name ?? profile?.shiftName ?? 'No shift assigned'}
                </p>
                <p className="text-[11px] text-muted-foreground">
                  {shift?.startTime && shift?.endTime
                    ? `${shift.startTime.slice(0, 5)} – ${shift.endTime.slice(0, 5)}`
                    : 'Shift hours unavailable'}
                </p>
              </div>
              <Badge
                variant="outline"
                className="rounded-full border-success/20 bg-success-soft px-2 py-0.5 text-[10px] font-bold text-success"
              >
                Active
              </Badge>
            </div>

            <div className="border-t border-border/60 pt-3">
              <p className="mb-2 text-xs font-bold text-foreground">Upcoming Public Holidays</p>
              <div className="flex items-center justify-between py-1 text-xs text-muted-foreground">
                <span>{nextHoliday?.name ?? 'No upcoming holidays'}</span>
                <span className="font-semibold text-foreground">{nextHoliday?.date ?? ''}</span>
              </div>
            </div>
          </Card>

          {/* Quick Organization Summary */}
          <Card className="flex min-h-[160px] flex-col justify-between border border-sidebar-border bg-sidebar p-5 text-sidebar-foreground shadow-lg">
            <div>
              <div className="mb-2 flex items-center justify-between">
                <span className="text-[10px] font-bold tracking-wider text-primary uppercase">
                  Enterprise Security
                </span>
                <ShieldCheck className="size-4 text-warning" />
              </div>
              <h4 className="mb-1 font-serif text-sm font-bold text-sidebar-foreground">
                Role-Based Access Control
              </h4>
              <p className="text-xs leading-relaxed text-sidebar-foreground/70">
                Fine-grained permissions are active for Super Administrators, Managers, and Staff.
              </p>
            </div>

            <Button
              variant="outline"
              size="sm"
              onClick={() => handleNavigate('/roles')}
              className="mt-3 w-full cursor-pointer rounded-xl border-sidebar-border bg-sidebar-accent px-3 py-2 text-xs font-semibold text-sidebar-accent-foreground transition-colors hover:bg-sidebar-accent/80"
            >
              Configure Access Matrix &rarr;
            </Button>
          </Card>
        </div>
      </div>
    </div>
  );
};
