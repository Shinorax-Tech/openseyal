import React from 'react';
import { Loader2, CalendarCheck2 } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import {
  Sheet,
  SheetContent,
  SheetBody,
  SheetDescription,
  SheetHeader,
  SheetTitle,
  SheetFooter,
} from '@/components/ui/sheet';
import { Badge } from '@/components/ui/badge';
import { getEnumLabel } from '@/schema';
import { useSeyalFeaturesAttendanceTimesheetsGetTimesheetEndpoint } from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';

interface TimesheetDetailSheetProps {
  timesheetId: string | null;
  onOpenChange: (open: boolean) => void;
  onBackfill?: (employeeId: string, employeeName: string, date?: string) => void;
}

const hours = (value: number | null | undefined) => (value == null ? '-' : `${value}h`);

export const TimesheetDetailSheet: React.FC<TimesheetDetailSheetProps> = ({
  timesheetId,
  onOpenChange,
  onBackfill,
}) => {
  const { data, isLoading, isError, refetch } =
    useSeyalFeaturesAttendanceTimesheetsGetTimesheetEndpoint(timesheetId || '', {
      query: { enabled: Boolean(timesheetId) },
    });

  return (
    <Sheet open={Boolean(timesheetId)} onOpenChange={onOpenChange}>
      <SheetContent className="border-l border-border bg-card text-foreground">
        <SheetHeader className="space-y-1">
          <SheetTitle className="font-serif text-lg font-semibold">Timesheet details</SheetTitle>
          <SheetDescription>{data?.date || 'Loading attendance record'}</SheetDescription>
        </SheetHeader>
        <SheetBody>
          {isLoading && (
            <div className="flex justify-center py-12">
              <Loader2 className="size-5 animate-spin text-primary" />
            </div>
          )}
          {isError && (
            <NetworkUnavailable title="Couldn't load timesheet" onRetry={() => refetch()} />
          )}
          {data && (
            <dl className="mt-6 divide-y divide-border rounded-xl border border-border text-sm">
              <div className="grid grid-cols-2 gap-4 p-3">
                <dt className="text-muted-foreground">Employee</dt>
                <dd className="text-right font-medium">{data.employeeName || '-'}</dd>
              </div>
              <div className="grid grid-cols-2 gap-4 p-3">
                <dt className="text-muted-foreground">Employee code</dt>
                <dd className="text-right font-mono">{data.employeeCode || '-'}</dd>
              </div>
              <div className="grid grid-cols-2 gap-4 p-3">
                <dt className="text-muted-foreground">Branch</dt>
                <dd className="text-right">{data.branchName || '-'}</dd>
              </div>
              <div className="grid grid-cols-2 gap-4 p-3">
                <dt className="text-muted-foreground">Department</dt>
                <dd className="text-right">{data.departmentName || '-'}</dd>
              </div>
              <div className="grid grid-cols-2 gap-4 p-3">
                <dt className="text-muted-foreground">Hours worked</dt>
                <dd className="text-right font-medium text-success">{hours(data.hoursWorked)}</dd>
              </div>
              <div className="grid grid-cols-2 gap-4 p-3">
                <dt className="text-muted-foreground">Hours observed</dt>
                <dd className="text-right">{hours(data.hoursObserved)}</dd>
              </div>
              <div className="grid grid-cols-2 gap-4 p-3">
                <dt className="text-muted-foreground">Status</dt>
                <dd className="text-right">
                  <Badge variant="outline">
                    {getEnumLabel('TimeSheets', 'status', data.status || '')}
                  </Badge>
                </dd>
              </div>
            </dl>
          )}
        </SheetBody>
        {data?.employeeId && onBackfill && (
          <SheetFooter className="border-t border-border p-4">
            <Button
              variant="outline"
              className="w-full text-xs"
              onClick={() => onBackfill(data.employeeId!, data.employeeName || '', data.date)}
            >
              <CalendarCheck2 className="mr-1.5 h-3.5 w-3.5" />
              Backfill for this employee
            </Button>
          </SheetFooter>
        )}
      </SheetContent>
    </Sheet>
  );
};
