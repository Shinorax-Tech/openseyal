import { GridifyPagination } from '@/components/common/GridifyPagination';
import type { SeyalFeaturesAttendanceTimesheetsTimeSheetResponse } from '@/api/models';
import React, { useMemo } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  ChevronLeft,
  ChevronRight,
  Calendar as CalendarIcon,
  FileEdit,
} from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import {
  Sheet,
  SheetContent,
  SheetBody,
  SheetHeader,
  SheetTitle,
  SheetFooter,
} from '@/components/ui/sheet';
import { useSeyalFeaturesAttendanceTimesheetsGetMyTimesheetsEndpoint } from '@/api/endpoints/attendance-shifts/attendance-shifts';
import {
  useSeyalFeaturesAttendanceSessionsGetMySessionsEndpoint,
  useSeyalFeaturesAttendanceShiftsGetShiftEndpoint,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { useSeyalFeaturesIdentityProfileGetMeEndpoint } from '@/api/endpoints/identity-access/identity-access';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { getEnumLabel } from '@/schema';
import {
  format,
  startOfMonth,
  endOfMonth,
  eachDayOfInterval,
  isSameDay,
  addMonths,
  subMonths,
  getDay,
  parseISO,
  isValid,
} from 'date-fns';

interface MonthlyCalendarHeatmapProps {
  onRequestRegularize: (date: string) => void;
}

export const MonthlyCalendarHeatmap: React.FC<MonthlyCalendarHeatmapProps> = ({
  onRequestRegularize,
}) => {
  const [searchParams, setSearchParams] = useSearchParams();

  // Parse month from query param ?month=YYYY-MM, fallback to current
  const monthParam = searchParams.get('month');
  const currentMonth = useMemo(() => {
    if (monthParam && /^\d{4}-\d{2}$/.test(monthParam)) {
      const parsed = parseISO(`${monthParam}-01`);
      if (isValid(parsed)) return parsed;
    }
    return new Date();
  }, [monthParam]);

  // Parse date from query param ?date=YYYY-MM-DD
  const dateParam = searchParams.get('date');
  const selectedDate = useMemo(() => {
    if (dateParam && /^\d{4}-\d{2}-\d{2}$/.test(dateParam)) {
      const parsed = parseISO(dateParam);
      if (isValid(parsed)) return parsed;
    }
    return null;
  }, [dateParam]);

  const isDrawerOpen = Boolean(selectedDate);

  const setMonth = (newDate: Date) => {
    setSearchParams((prev) => {
      const next = new URLSearchParams(prev);
      next.delete('sessionPage');
      next.set('month', format(newDate, 'yyyy-MM'));
      return next;
    });
  };

  const setSelectedDate = (day: Date | null) => {
    setSearchParams((prev) => {
      const next = new URLSearchParams(prev);
      next.delete('sessionPage');
      if (day) {
        next.set('date', format(day, 'yyyy-MM-dd'));
      } else {
        next.delete('date');
      }
      return next;
    });
  };

  // Compute start and end of month
  const monthStart = startOfMonth(currentMonth);
  const monthEnd = endOfMonth(currentMonth);
  const monthStartStr = format(monthStart, 'yyyy-MM-dd');
  const monthEndStr = format(monthEnd, 'yyyy-MM-dd');
  const filter = `date >= ${monthStartStr}, date <= ${monthEndStr}`;

  // Query timesheets for the current user scoped to the active calendar month
  const { data: timesheetsData } = useSeyalFeaturesAttendanceTimesheetsGetMyTimesheetsEndpoint({
    page: 1,
    pageSize: 35,
    filter,
    orderBy: 'date asc',
  });

  // Map timesheet responses by date string YYYY-MM-DD
  const timesheetMap = useMemo(() => {
    const map = new Map<string, SeyalFeaturesAttendanceTimesheetsTimeSheetResponse>();
    if (timesheetsData?.data) {
      timesheetsData.data.forEach((ts) => {
        if (ts.date) {
          map.set(ts.date, ts);
        }
      });
    }
    return map;
  }, [timesheetsData]);

  // Days in month
  const daysInMonth = useMemo(() => {
    return eachDayOfInterval({ start: monthStart, end: monthEnd });
  }, [monthStart, monthEnd]);

  // Padding days for Monday-first layout (0 = Mon, 6 = Sun)
  const startDayOfWeek = (getDay(monthStart) + 6) % 7;
  const paddingDays = Array.from({ length: startDayOfWeek });

  // Get calendar dot color from semantic tokens.
  const getStatusTheme = (status?: string) => {
    switch (status) {
      case 'Present':
        return {
          dotBg: 'bg-success',
        };
      case 'Late':
        return {
          dotBg: 'bg-warning',
        };
      case 'WorkFromHome':
        return {
          dotBg: 'bg-info',
        };
      case 'Absent':
        return {
          dotBg: 'bg-destructive',
        };
      case 'Holiday':
        return {
          dotBg: 'bg-primary',
        };
      case 'RestDay':
        return {
          dotBg: 'bg-muted-foreground/60',
        };
      default:
        return {
          dotBg: 'bg-muted-foreground/40',
        };
    }
  };

  const sessionPage = Math.max(1, Number(searchParams.get('sessionPage')) || 1);
  const selectedDateStr = selectedDate ? format(selectedDate, 'yyyy-MM-dd') : '';
  const selectedTimesheet = selectedDateStr ? timesheetMap.get(selectedDateStr) : null;
  const { data: profile } = useSeyalFeaturesIdentityProfileGetMeEndpoint();
  const { data: selectedShift } = useSeyalFeaturesAttendanceShiftsGetShiftEndpoint(
    profile?.shiftId ?? '',
    { query: { enabled: Boolean(profile?.shiftId) } },
  );
  const sessionFilter = selectedDateStr
    ? createResourceQueryBuilder('AttendanceSessions')
        .addResourceCondition('date', ConditionalOperator.Equal, selectedDateStr)
        .build().filter
    : undefined;
  const { data: sessionsData } = useSeyalFeaturesAttendanceSessionsGetMySessionsEndpoint(
    { page: sessionPage, pageSize: 20, filter: sessionFilter },
    { query: { enabled: Boolean(selectedDateStr) } },
  );
  const selectedSessions = sessionsData?.data ?? [];

  return (
    <div className="rounded-2xl border border-border bg-card p-6 shadow-xs">
      {/* Calendar Header with Month Navigation */}
      <div className="flex flex-col justify-between gap-4 border-b border-border pb-5 sm:flex-row sm:items-center">
        <div className="flex items-center gap-3">
          <div className="flex h-10 w-10 items-center justify-center rounded-xl border border-primary/20 bg-primary-soft text-primary">
            <CalendarIcon className="h-5 w-5" />
          </div>
          <div>
            <h3 className="font-serif text-base font-semibold text-foreground">
              Attendance calendar
            </h3>
          </div>
        </div>

        <div className="flex items-center gap-2">
          <Button
            variant="outline"
            size="icon"
            onClick={() => setMonth(subMonths(currentMonth, 1))}
            className="h-8 w-8 cursor-pointer rounded-lg border-border bg-card text-foreground hover:bg-secondary"
          >
            <ChevronLeft className="h-4 w-4" />
          </Button>

          <span className="min-w-[130px] px-3 text-center font-mono text-sm font-semibold text-foreground">
            {format(currentMonth, 'MMMM yyyy')}
          </span>

          <Button
            variant="outline"
            size="icon"
            onClick={() => setMonth(addMonths(currentMonth, 1))}
            className="h-8 w-8 cursor-pointer rounded-lg border-border bg-card text-foreground hover:bg-secondary"
          >
            <ChevronRight className="h-4 w-4" />
          </Button>
        </div>
      </div>

      {/* Status Legend */}
      <div className="flex flex-wrap items-center gap-3 py-3 text-xs text-muted-foreground">
        <span className="flex items-center gap-1.5">
          <span className="h-2.5 w-2.5 rounded-full bg-success" />
          Present
        </span>
        <span className="flex items-center gap-1.5">
          <span className="h-2.5 w-2.5 rounded-full bg-warning" />
          Late
        </span>
        <span className="flex items-center gap-1.5">
          <span className="h-2.5 w-2.5 rounded-full bg-info" />
          Work From Home
        </span>
        <span className="flex items-center gap-1.5">
          <span className="h-2.5 w-2.5 rounded-full bg-primary" />
          Holiday
        </span>
        <span className="flex items-center gap-1.5">
          <span className="h-2.5 w-2.5 rounded-full bg-muted-foreground/60" />
          Rest Day
        </span>
        <span className="flex items-center gap-1.5">
          <span className="h-2.5 w-2.5 rounded-full bg-destructive" />
          Absent
        </span>
      </div>

      {/* Weekday headers */}
      <div className="grid grid-cols-7 gap-2 border-b border-border py-2 text-center text-xs font-semibold text-muted-foreground">
        <span>Mon</span>
        <span>Tue</span>
        <span>Wed</span>
        <span>Thu</span>
        <span>Fri</span>
        <span className="font-semibold text-warning">Sat</span>
        <span className="font-semibold text-destructive">Sun</span>
      </div>

      {/* Calendar Grid */}
      <div className="grid grid-cols-7 gap-2 pt-3">
        {paddingDays.map((_, i) => (
          <div
            key={`pad-${i}`}
            className="pointer-events-none h-20 rounded-xl border border-transparent bg-secondary/30 opacity-30"
          />
        ))}

        {daysInMonth.map((day) => {
          const dateStr = format(day, 'yyyy-MM-dd');
          const ts = timesheetMap.get(dateStr);
          const isToday = isSameDay(day, new Date());
          const theme = getStatusTheme(ts?.status);
          const hours = ts?.hoursWorked ?? ts?.hoursObserved ?? 0;

          return (
            <div
              key={dateStr}
              onClick={() => setSelectedDate(day)}
              className={`flex h-20 cursor-pointer flex-col justify-between rounded-xl border p-2 transition-all duration-200 select-none ${
                isToday
                  ? 'border-primary/50 bg-secondary shadow-xs'
                  : 'border-border bg-card hover:border-primary/40 hover:bg-secondary/60'
              }`}
            >
              <div className="flex items-center justify-between">
                <span
                  className={`font-mono text-xs font-medium ${
                    isToday ? 'font-bold text-primary' : 'text-foreground'
                  }`}
                >
                  {format(day, 'd')}
                </span>

                {ts && (
                  <span
                    className={`h-2 w-2 rounded-full ${theme.dotBg}`}
                    title={getEnumLabel('TimeSheets', 'status', ts.status ?? '')}
                  />
                )}
              </div>

              <div className="flex items-end justify-between">
                {ts?.status ? (
                  <span className="max-w-[70px] truncate text-[10px] text-muted-foreground">
                    {ts.status === 'WorkFromHome'
                      ? 'WFH'
                      : ts.status === 'RestDay'
                        ? 'Off'
                        : ts.status}
                  </span>
                ) : (
                  <span className="text-[10px] text-muted-foreground/40">--</span>
                )}

                {hours > 0 && (
                  <span className="font-mono text-[10px] font-medium text-foreground">
                    {hours}h
                  </span>
                )}
              </div>
            </div>
          );
        })}
      </div>

      {/* Day Detail Drawer */}
      <Sheet open={isDrawerOpen} onOpenChange={(open) => !open && setSelectedDate(null)}>
        <SheetContent className="border-l border-border bg-card text-foreground">
          <SheetHeader className="space-y-1">
            <SheetTitle className="flex items-center gap-2 font-serif text-lg font-semibold text-foreground">
              <CalendarIcon className="h-5 w-5 text-primary" />
              {selectedDate ? format(selectedDate, 'MMMM dd, yyyy') : ''}
            </SheetTitle>
          </SheetHeader>
          <SheetBody>
            <div className="mt-6 space-y-4">
              {/* Status card */}
              <div className="space-y-3 border-b border-border pb-4">
                <div className="flex items-center justify-between">
                  <span className="text-xs text-muted-foreground">Status</span>
                  {selectedTimesheet ? (
                    <span className="text-xs font-semibold text-foreground">
                      {getEnumLabel('TimeSheets', 'status', selectedTimesheet.status ?? '')}
                    </span>
                  ) : (
                    <span className="text-xs text-muted-foreground">No record</span>
                  )}
                </div>

                <div className="border-t border-border pt-2">
                  <span className="text-xs text-muted-foreground">Hours worked</span>
                  <p className="font-mono text-lg font-semibold text-success">
                    {selectedTimesheet?.hoursWorked ?? 0} hrs
                  </p>
                </div>
              </div>

              {/* Shift & Rule info */}
              <div className="space-y-2 border-b border-border pb-4 text-xs text-muted-foreground">
                <div className="flex items-center justify-between">
                  <span>Shift</span>
                  <span className="font-medium text-foreground">
                    {selectedShift?.name ?? profile?.shiftName ?? 'No shift assigned'}
                    {selectedShift?.startTime && selectedShift?.endTime
                      ? ` (${selectedShift.startTime.slice(0, 5)} - ${selectedShift.endTime.slice(0, 5)})`
                      : ''}
                  </span>
                </div>
              </div>

              <div className="space-y-2 text-xs">
                <p className="font-semibold text-foreground">Punches</p>
                {selectedSessions.length ? (
                  selectedSessions.map((session) => (
                    <div key={session.id} className="flex justify-between text-muted-foreground">
                      <span>
                        {session.checkIn ? format(parseISO(session.checkIn), 'h:mm a') : '-'} –{' '}
                        {session.checkOut
                          ? format(parseISO(session.checkOut), 'h:mm a')
                          : 'In progress'}
                      </span>
                      <span>
                        {session.totalMinutes != null ? `${session.totalMinutes} min` : ''}
                      </span>
                    </div>
                  ))
                ) : (
                  <p className="text-muted-foreground">No punches recorded.</p>
                )}
              </div>
            </div>

            <GridifyPagination
              sticky
              className="bg-card pb-3"
              page={sessionPage}
              pageSize={20}
              totalCount={sessionsData?.count ?? 0}
              onPageChange={(value) =>
                setSearchParams((previous) => {
                  const next = new URLSearchParams(previous);
                  next.set('sessionPage', String(value));
                  return next;
                })
              }
            />
          </SheetBody>
          <SheetFooter>
            <Button
              className="flex h-11 cursor-pointer items-center justify-center gap-2 rounded-xl bg-primary font-medium text-primary-foreground hover:bg-primary-hover"
              onClick={() => {
                if (selectedDateStr) {
                  onRequestRegularize(selectedDateStr);
                }
              }}
            >
              <FileEdit className="h-4 w-4" />
              Request correction
            </Button>
            <Button
              variant="outline"
              className="cursor-pointer rounded-xl border-border bg-card text-muted-foreground hover:bg-secondary"
              onClick={() => setSelectedDate(null)}
            >
              Close
            </Button>
          </SheetFooter>
        </SheetContent>
      </Sheet>
    </div>
  );
};
