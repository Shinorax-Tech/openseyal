import React, { useState, useMemo, useCallback, useEffect } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import {
  format,
  startOfMonth,
  endOfMonth,
  eachDayOfInterval,
  isSameDay,
  isAfter,
  startOfDay,
  addMonths,
  subMonths,
  getDay,
  parseISO,
  isValid,
} from 'date-fns';
import {
  CalendarCheck2,
  ChevronLeft,
  ChevronRight,
  Loader2,
  AlertTriangle,
  InfoIcon,
  RotateCcw,
  CalendarDays,
  ArrowLeft,
} from '@/components/ui/icons';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Checkbox } from '@/components/ui/checkbox';
import { Input } from '@/components/ui/input';
import {
  Select,
  SelectTrigger,
  SelectValue,
  SelectContent,
  SelectItem,
} from '@/components/ui/select';
import { SearchSelect, type SearchSelectOption } from '@/components/common/SearchSelect';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import {
  useSeyalFeaturesAttendanceTimesheetsBackfillAttendanceEndpoint,
  useSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpoint,
  getSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpointQueryKey,
  getSeyalFeaturesAttendanceTimelineGetAttendanceTimelineEndpointQueryKey,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import {
  SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus,
  SeyalFeaturesAttendanceTimesheetsBackfillConflictBehavior,
  SeyalDomainEnumsLeaveType,
  type SeyalFeaturesAttendanceTimesheetsBackfillDayInput,
  type SeyalFeaturesAttendanceTimesheetsBackfillAttendanceResponse,
  type SeyalFeaturesAttendanceTimesheetsTimeSheetResponse,
} from '@/api/models';
import { getFieldOptions, getEnumLabel } from '@/schema';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { getErrorMessage } from '@/lib/errorUtils';
import { toast } from '@/components/ui/toast';
import { useQueryClient } from '@tanstack/react-query';
import { usePermissions } from '@/hooks/usePermissions';
import {
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';

interface DayBackfillState {
  status: SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus;
  leaveType?: SeyalDomainEnumsLeaveType | null;
  isHalfDay?: boolean;
  reason?: string | null;
}

const BACKFILL_STATUSES: Array<{
  value: SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus;
  label: string;
}> = [
  {
    value: SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus.Present,
    label: getEnumLabel('TimeSheets', 'status', 'Present'),
  },
  {
    value: SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus.Late,
    label: getEnumLabel('TimeSheets', 'status', 'Late'),
  },
  {
    value: SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus.WorkFromHome,
    label: getEnumLabel('TimeSheets', 'status', 'WorkFromHome'),
  },
  {
    value: SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus.Absent,
    label: getEnumLabel('TimeSheets', 'status', 'Absent'),
  },
  {
    value: SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus.Holiday,
    label: getEnumLabel('TimeSheets', 'status', 'Holiday'),
  },
  {
    value: SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus.RestDay,
    label: getEnumLabel('TimeSheets', 'status', 'RestDay'),
  },
  {
    value: SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus.Leave,
    label: 'Leave',
  },
];

export const AttendanceBackfillView: React.FC = () => {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { check } = usePermissions();
  const [searchParams, setSearchParams] = useSearchParams();

  // Read URL params
  const employeeParam = searchParams.get('employee');
  const employeeNameParam = searchParams.get('employeeName');
  const monthParam = searchParams.get('month');
  const conflictParam = searchParams.get('conflict');

  // Employee Selection
  const [employeeId, setEmployeeId] = useState<string | null>(employeeParam);
  const [employeeOption, setEmployeeOption] = useState<SearchSelectOption | null>(
    employeeParam && employeeNameParam
      ? { value: employeeParam, label: decodeURIComponent(employeeNameParam) }
      : null,
  );

  // Month state (defaults to current month)
  const currentMonth = useMemo(() => {
    if (monthParam && /^\d{4}-\d{2}$/.test(monthParam)) {
      const parsed = parseISO(`${monthParam}-01`);
      if (isValid(parsed)) return startOfMonth(parsed);
    }
    return startOfMonth(new Date());
  }, [monthParam]);

  // Conflict behavior
  const onConflict: SeyalFeaturesAttendanceTimesheetsBackfillConflictBehavior =
    conflictParam === 'Override'
      ? SeyalFeaturesAttendanceTimesheetsBackfillConflictBehavior.Override
      : SeyalFeaturesAttendanceTimesheetsBackfillConflictBehavior.Skip;

  // Sync state helpers to URL
  const setMonth = (newDate: Date) => {
    setSearchParams((prev) => {
      const next = new URLSearchParams(prev);
      next.set('month', format(newDate, 'yyyy-MM'));
      return next;
    });
  };

  const handleSelectEmployee = (val: string | null, option?: SearchSelectOption | null) => {
    setEmployeeId(val);
    setEmployeeOption(option ?? null);
    setSubmissionResult(null);
    setErrorMessage(null);
    setSearchParams((prev) => {
      const next = new URLSearchParams(prev);
      if (val) {
        next.set('employee', val);
        if (option?.label) {
          next.set('employeeName', option.label);
        }
      } else {
        next.delete('employee');
        next.delete('employeeName');
      }
      return next;
    });
  };

  const handleSelectConflict = (val: SeyalFeaturesAttendanceTimesheetsBackfillConflictBehavior) => {
    setSearchParams((prev) => {
      const next = new URLSearchParams(prev);
      next.set('conflict', val);
      return next;
    });
  };

  // Default note / reason & weekday preset
  const [defaultReason, setDefaultReason] = useState<string>('');
  const [isSubmitDialogOpen, setIsSubmitDialogOpen] = useState(false);
  const [weekdayPresetStatus, setWeekdayPresetStatus] =
    useState<SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus>(
      SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus.Present,
    );

  // Map of YYYY-MM-DD -> backfill config
  const [dayConfigs, setDayConfigs] = useState<Record<string, DayBackfillState>>({});

  // Submission state
  const [submissionResult, setSubmissionResult] =
    useState<SeyalFeaturesAttendanceTimesheetsBackfillAttendanceResponse | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  // Load employee options
  const { loadEmployeeOptions } = useMemo(
    () => createLookupLoaders(LookupContext.TimesheetTarget),
    [],
  );

  // Month date computations
  const monthStart = useMemo(() => startOfMonth(currentMonth), [currentMonth]);
  const monthEnd = useMemo(() => endOfMonth(currentMonth), [currentMonth]);
  const monthStartStr = useMemo(() => format(monthStart, 'yyyy-MM-dd'), [monthStart]);
  const monthEndStr = useMemo(() => format(monthEnd, 'yyyy-MM-dd'), [monthEnd]);

  // Days in active month
  const daysInMonth = useMemo(
    () => eachDayOfInterval({ start: monthStart, end: monthEnd }),
    [monthStart, monthEnd],
  );

  // Monday-first padding days (0 = Monday, 6 = Sunday)
  const startDayOfWeek = (getDay(monthStart) + 6) % 7;
  const paddingDays = useMemo(() => Array.from({ length: startDayOfWeek }), [startDayOfWeek]);

  // Query existing timesheets for the selected employee in this month
  const timesheetFilter = useMemo(() => {
    if (!employeeId) return undefined;
    return createResourceQueryBuilder('TimeSheets')
      .addResourceCondition('employeeId', ConditionalOperator.Equal, employeeId)
      .and()
      .addResourceCondition('date', ConditionalOperator.GreaterThanOrEqual, monthStartStr)
      .and()
      .addResourceCondition('date', ConditionalOperator.LessThanOrEqual, monthEndStr)
      .build().filter;
  }, [employeeId, monthStartStr, monthEndStr]);

  const { data: existingTimesheetsData, isLoading: isLoadingExisting } =
    useSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpoint(
      {
        page: 1,
        pageSize: 35,
        filter: timesheetFilter,
        orderBy: 'date asc',
        includeDeleted: false,
      },
      {
        query: {
          enabled: Boolean(employeeId),
        },
      },
    );

  const existingMap = useMemo(() => {
    const map = new Map<string, SeyalFeaturesAttendanceTimesheetsTimeSheetResponse>();
    if (existingTimesheetsData?.data) {
      for (const ts of existingTimesheetsData.data) {
        if (ts.date) map.set(ts.date, ts);
      }
    }
    return map;
  }, [existingTimesheetsData]);

  // If initial employee is passed via URL but has no label, resolve from timesheet rows
  useEffect(() => {
    if (employeeId && !employeeOption && existingTimesheetsData?.data?.[0]?.employeeName) {
      setEmployeeOption({
        value: employeeId,
        label: existingTimesheetsData.data[0].employeeName,
      });
    }
  }, [employeeId, employeeOption, existingTimesheetsData]);

  // Leave types from schema
  const leaveTypeOptions = useMemo(() => {
    return getFieldOptions('LeaveBalances', 'leaveType');
  }, []);

  // Backfill mutation
  const backfillMutation = useSeyalFeaturesAttendanceTimesheetsBackfillAttendanceEndpoint();

  // Handlers for individual day configuration
  const handleSetDayStatus = useCallback((dateStr: string, statusValue: string | null) => {
    setDayConfigs((prev) => {
      const next = { ...prev };
      if (!statusValue || statusValue === 'none') {
        delete next[dateStr];
      } else {
        const status = statusValue as SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus;
        next[dateStr] = {
          ...(next[dateStr] ?? {}),
          status,
          leaveType:
            status === SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus.Leave
              ? (next[dateStr]?.leaveType ?? SeyalDomainEnumsLeaveType.Casual)
              : null,
          isHalfDay:
            status === SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus.Leave
              ? (next[dateStr]?.isHalfDay ?? false)
              : false,
        };
      }
      return next;
    });
  }, []);

  const handleSetDayLeaveType = useCallback(
    (dateStr: string, leaveType: SeyalDomainEnumsLeaveType) => {
      setDayConfigs((prev) => {
        if (!prev[dateStr]) return prev;
        return {
          ...prev,
          [dateStr]: {
            ...prev[dateStr],
            leaveType,
          },
        };
      });
    },
    [],
  );

  const handleSetDayHalfDay = useCallback((dateStr: string, isHalfDay: boolean) => {
    setDayConfigs((prev) => {
      if (!prev[dateStr]) return prev;
      return {
        ...prev,
        [dateStr]: {
          ...prev[dateStr],
          isHalfDay,
        },
      };
    });
  }, []);

  // Bulk quick presets
  const handleFillWeekdays = useCallback(() => {
    setDayConfigs((prev) => {
      const next = { ...prev };
      for (const day of daysInMonth) {
        const dayOfWeek = getDay(day);
        // 1 = Mon, 2 = Tue, 3 = Wed, 4 = Thu, 5 = Fri
        if (dayOfWeek >= 1 && dayOfWeek <= 5) {
          const dateStr = format(day, 'yyyy-MM-dd');
          next[dateStr] = {
            status: weekdayPresetStatus,
            leaveType:
              weekdayPresetStatus ===
              SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus.Leave
                ? SeyalDomainEnumsLeaveType.Casual
                : null,
            isHalfDay: false,
            reason: prev[dateStr]?.reason ?? null,
          };
        }
      }
      return next;
    });
  }, [daysInMonth, weekdayPresetStatus]);

  const handleFillWeekends = useCallback(() => {
    setDayConfigs((prev) => {
      const next = { ...prev };
      for (const day of daysInMonth) {
        const dayOfWeek = getDay(day);
        // 0 = Sun, 6 = Sat
        if (dayOfWeek === 0 || dayOfWeek === 6) {
          const dateStr = format(day, 'yyyy-MM-dd');
          next[dateStr] = {
            status: SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus.RestDay,
            leaveType: null,
            isHalfDay: false,
            reason: prev[dateStr]?.reason ?? null,
          };
        }
      }
      return next;
    });
  }, [daysInMonth]);

  const handleClearAll = useCallback(() => {
    setDayConfigs({});
  }, []);

  // Summary counts
  const configuredDayEntries = useMemo(() => {
    return Object.entries(dayConfigs).filter(([, cfg]) => Boolean(cfg.status));
  }, [dayConfigs]);

  const totalConfiguredDays = configuredDayEntries.length;

  const overlappingDays = useMemo(() => {
    return configuredDayEntries.filter(([date]) => existingMap.has(date));
  }, [configuredDayEntries, existingMap]);

  // Submit backfill
  const handleSubmit = async () => {
    if (!employeeId || totalConfiguredDays === 0) return;
    setErrorMessage(null);
    setSubmissionResult(null);

    const days: SeyalFeaturesAttendanceTimesheetsBackfillDayInput[] = configuredDayEntries.map(
      ([date, cfg]) => ({
        date,
        status: cfg.status,
        leaveType:
          cfg.status === SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus.Leave
            ? (cfg.leaveType ?? SeyalDomainEnumsLeaveType.Casual)
            : null,
        isHalfDay:
          cfg.status === SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus.Leave
            ? Boolean(cfg.isHalfDay)
            : false,
        reason: cfg.reason?.trim() || defaultReason.trim() || null,
      }),
    );

    try {
      const response = await backfillMutation.mutateAsync({
        data: {
          employeeId,
          onConflict,
          days,
        },
      });

      setSubmissionResult(response);
      setIsSubmitDialogOpen(false);

      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceTimesheetsGetTimesheetsEndpointQueryKey(),
      });
      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceTimelineGetAttendanceTimelineEndpointQueryKey(),
      });

      const successCount = response.successful?.length ?? 0;
      const skippedCount = response.skipped?.length ?? 0;
      const failedCount = response.failed?.length ?? 0;

      if (failedCount === 0) {
        toast.add({
          title: 'Attendance backfilled',
          description: `Successfully processed ${successCount} day${successCount === 1 ? '' : 's'}${skippedCount > 0 ? ` (${skippedCount} skipped)` : ''}.`,
          type: 'success',
        });
      } else {
        toast.add({
          title: 'Backfill completed with issues',
          description: `${successCount} succeeded, ${failedCount} failed, ${skippedCount} skipped.`,
          type: 'warning',
        });
      }
    } catch (err: unknown) {
      const msg = getErrorMessage(err, 'Failed to backfill attendance.');
      setErrorMessage(msg);
      toast.add({
        title: 'Backfill failed',
        description: msg,
        type: 'error',
      });
    }
  };

  // Color tokens per status
  const getCellStatusClasses = (
    status?: SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus,
  ) => {
    switch (status) {
      case 'Present':
        return 'border-success/40 bg-success-soft/20 text-success';
      case 'Late':
        return 'border-warning/40 bg-warning-soft/20 text-warning';
      case 'WorkFromHome':
        return 'border-info/40 bg-info-soft/20 text-info';
      case 'Absent':
        return 'border-destructive/40 bg-destructive-soft/20 text-destructive';
      case 'Holiday':
        return 'border-primary/40 bg-primary-soft/20 text-primary';
      case 'RestDay':
        return 'border-border bg-secondary/50 text-muted-foreground';
      case 'Leave':
        return 'border-accent/60 bg-accent/30 text-accent-foreground';
      default:
        return 'border-border bg-card';
    }
  };

  const getExistingBadgeClasses = (status?: string) => {
    switch (status) {
      case 'Present':
        return 'border-success/30 bg-success-soft text-success';
      case 'Late':
        return 'border-warning/30 bg-warning-soft text-warning';
      case 'WorkFromHome':
        return 'border-info/30 bg-info-soft text-info';
      case 'Absent':
        return 'border-destructive/30 bg-destructive-soft text-destructive';
      case 'Holiday':
        return 'border-primary/30 bg-primary-soft text-primary';
      case 'RestDay':
        return 'border-border bg-secondary text-muted-foreground';
      default:
        return 'border-border bg-muted text-muted-foreground';
    }
  };

  return (
    <div className="flex animate-in flex-col gap-6 duration-200 fade-in">
      {/* Top Header */}
      <PageHeader
        title="Backfill Attendance"
        actions={
          <>
            <PageHeaderButton variant="outline" onClick={() => navigate('/attendance/timesheets')}>
              <ArrowLeft />
              Timesheets
            </PageHeaderButton>
            <PageHeaderButton
              access={check('attendance.manage')}
              disabled={!employeeId || totalConfiguredDays === 0 || backfillMutation.isPending}
              onClick={() => setIsSubmitDialogOpen(true)}
            >
              {backfillMutation.isPending ? (
                <Loader2 className="animate-spin" />
              ) : (
                <CalendarCheck2 />
              )}
              Submit Backfill {totalConfiguredDays > 0 ? `(${totalConfiguredDays} Days)` : ''}
            </PageHeaderButton>
          </>
        }
      />

      {/* Configuration Strip Card */}
      <div className="rounded-2xl border border-border bg-card p-5 shadow-xs">
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {/* Employee Selector */}
          <div className="space-y-1.5">
            <label className="text-xs font-medium text-foreground">Employee *</label>
            <SearchSelect
              value={employeeId}
              onValueChange={(val) => {
                handleSelectEmployee(val, null);
              }}
              loadOptions={loadEmployeeOptions}
              initialOption={employeeOption}
              placeholder="Search employee..."
              triggerClassName="w-full text-xs h-9"
            />
          </div>

          {/* Month Navigator */}
          <div className="space-y-1.5">
            <label className="text-xs font-medium text-foreground">Target Month</label>
            <div className="flex h-9 items-center justify-between rounded-lg border border-input bg-card px-2">
              <Button
                type="button"
                variant="ghost"
                size="icon"
                className="h-7 w-7 text-muted-foreground hover:text-foreground"
                onClick={() => setMonth(subMonths(currentMonth, 1))}
                aria-label="Previous month"
              >
                <ChevronLeft className="h-4 w-4" />
              </Button>
              <span className="text-xs font-semibold text-foreground">
                {format(currentMonth, 'MMMM yyyy')}
              </span>
              <Button
                type="button"
                variant="ghost"
                size="icon"
                className="h-7 w-7 text-muted-foreground hover:text-foreground"
                onClick={() => setMonth(addMonths(currentMonth, 1))}
                aria-label="Next month"
              >
                <ChevronRight className="h-4 w-4" />
              </Button>
            </div>
          </div>

          {/* Conflict Strategy */}
          <div className="space-y-1.5">
            <label className="text-xs font-medium text-foreground">On Conflict</label>
            <Select
              value={onConflict}
              onValueChange={(val) =>
                handleSelectConflict(
                  val as SeyalFeaturesAttendanceTimesheetsBackfillConflictBehavior,
                )
              }
            >
              <SelectTrigger className="h-9 w-full text-xs">
                <SelectValue>
                  {onConflict === 'Skip' ? 'Skip Existing Records' : 'Override Existing Records'}
                </SelectValue>
              </SelectTrigger>
              <SelectContent>
                <SelectItem value="Skip">Skip Existing Records</SelectItem>
                <SelectItem value="Override">Override Existing Records</SelectItem>
              </SelectContent>
            </Select>
          </div>
        </div>

        {/* Quick Presets Toolbar */}
        <div className="mt-4 flex flex-wrap items-center justify-between gap-3 border-t border-border pt-4">
          <div className="flex flex-wrap items-center gap-2.5">
            <span className="text-xs font-medium text-muted-foreground">Quick Presets:</span>
            <div className="flex items-center gap-1.5">
              <Select
                value={weekdayPresetStatus}
                onValueChange={(val) =>
                  setWeekdayPresetStatus(
                    val as SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus,
                  )
                }
              >
                <SelectTrigger className="h-7 w-36 text-xs" size="sm">
                  <SelectValue>
                    {BACKFILL_STATUSES.find((s) => s.value === weekdayPresetStatus)?.label ??
                      weekdayPresetStatus}
                  </SelectValue>
                </SelectTrigger>
                <SelectContent>
                  {BACKFILL_STATUSES.map((status) => (
                    <SelectItem key={status.value} value={status.value}>
                      {status.label}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
              <Button
                type="button"
                variant="outline"
                size="sm"
                className="h-7 text-xs"
                onClick={handleFillWeekdays}
              >
                Fill Weekdays (Mon-Fri)
              </Button>
            </div>

            <Button
              type="button"
              variant="outline"
              size="sm"
              className="h-7 text-xs"
              onClick={handleFillWeekends}
            >
              Mark Weekends as Rest Day
            </Button>
          </div>

          <Button
            type="button"
            variant="ghost"
            size="sm"
            className="h-7 text-xs text-muted-foreground hover:text-foreground"
            onClick={handleClearAll}
          >
            <RotateCcw className="mr-1 h-3.5 w-3.5" />
            Clear All
          </Button>
        </div>
      </div>

      {/* Notice if employee not chosen yet */}
      {!employeeId && (
        <div className="flex items-center gap-2 rounded-xl border border-warning/30 bg-warning-soft p-4 text-xs text-warning">
          <InfoIcon className="h-4 w-4 shrink-0" />
          <span>
            Please select an employee above to preview existing records and configure attendance.
          </span>
        </div>
      )}

      {/* Error Message */}
      {errorMessage && (
        <div className="flex items-center gap-2 rounded-xl border border-destructive/30 bg-destructive-soft p-4 text-xs text-destructive">
          <AlertTriangle className="h-4 w-4 shrink-0" />
          <span>{errorMessage}</span>
        </div>
      )}

      {/* Overlapping warning banner */}
      {employeeId && overlappingDays.length > 0 && (
        <div
          className={`flex items-center gap-2 rounded-xl border p-4 text-xs ${
            onConflict === 'Skip'
              ? 'border-info/30 bg-info-soft text-info'
              : 'border-warning/30 bg-warning-soft text-warning'
          }`}
        >
          {onConflict === 'Skip' ? (
            <>
              <InfoIcon className="h-4 w-4 shrink-0" />
              <span>
                <strong>{overlappingDays.length}</strong> configured day
                {overlappingDays.length === 1 ? '' : 's'} already have attendance and will be{' '}
                <strong>skipped</strong> because conflict policy is set to Skip.
              </span>
            </>
          ) : (
            <>
              <AlertTriangle className="h-4 w-4 shrink-0" />
              <span>
                <strong>{overlappingDays.length}</strong> configured day
                {overlappingDays.length === 1 ? '' : 's'} already have attendance and will be{' '}
                <strong>overwritten</strong>.
              </span>
            </>
          )}
        </div>
      )}

      {/* Post-submission result feedback */}
      {submissionResult && (
        <div className="space-y-3 rounded-2xl border border-border bg-card p-5">
          <div className="flex items-center justify-between border-b border-border pb-3">
            <span className="text-sm font-semibold text-foreground">
              Backfill Execution Summary
            </span>
            <span className="font-mono text-xs text-muted-foreground">
              Total Processed: {submissionResult.totalProcessed ?? 0}
            </span>
          </div>
          <div className="grid grid-cols-3 gap-3 text-center text-xs">
            <div className="rounded-xl border border-success/30 bg-success-soft/30 p-3 text-success">
              <span className="block text-xl font-bold">
                {submissionResult.successful?.length ?? 0}
              </span>
              <span>Succeeded</span>
            </div>
            <div className="rounded-xl border border-warning/30 bg-warning-soft/30 p-3 text-warning">
              <span className="block text-xl font-bold">
                {submissionResult.skipped?.length ?? 0}
              </span>
              <span>Skipped</span>
            </div>
            <div className="rounded-xl border border-destructive/30 bg-destructive-soft/30 p-3 text-destructive">
              <span className="block text-xl font-bold">
                {submissionResult.failed?.length ?? 0}
              </span>
              <span>Failed</span>
            </div>
          </div>

          {/* Failures detail */}
          {(submissionResult.failed?.length ?? 0) > 0 && (
            <div className="max-h-48 space-y-1.5 overflow-y-auto pt-2 text-xs">
              <p className="font-medium text-destructive">Failure details:</p>
              {submissionResult.failed?.map((item, idx) => (
                <div
                  key={idx}
                  className="rounded-lg border border-destructive/20 bg-destructive-soft/10 p-2 text-destructive"
                >
                  <span className="font-mono font-medium">{item.date}: </span>
                  <span>
                    {Object.values(item.errors ?? {})
                      .flat()
                      .join(', ') || 'Validation error'}
                  </span>
                </div>
              ))}
            </div>
          )}

          {/* Skipped detail */}
          {(submissionResult.skipped?.length ?? 0) > 0 && (
            <div className="max-h-36 space-y-1 overflow-y-auto pt-1 text-xs text-muted-foreground">
              <p className="font-medium">Skipped details:</p>
              {submissionResult.skipped?.map((item, idx) => (
                <div key={idx} className="font-mono text-[11px]">
                  {item.date}: {item.reason || 'Conflict skip'}
                </div>
              ))}
            </div>
          )}
        </div>
      )}

      {/* Calendar Grid Container */}
      <div className="rounded-2xl border border-border bg-card p-5 shadow-xs">
        {/* Weekday headers */}
        <div className="grid grid-cols-7 gap-2 border-b border-border pb-3 text-center text-xs font-semibold text-muted-foreground">
          <span>Mon</span>
          <span>Tue</span>
          <span>Wed</span>
          <span>Thu</span>
          <span>Fri</span>
          <span className="text-warning">Sat</span>
          <span className="text-destructive">Sun</span>
        </div>

        {/* Days grid */}
        <div className="grid grid-cols-7 gap-2 pt-3">
          {/* Padding for Monday-first */}
          {paddingDays.map((_, i) => (
            <div
              key={`pad-${i}`}
              className="pointer-events-none min-h-27.5 rounded-xl border border-transparent bg-secondary/20 opacity-30"
            />
          ))}

          {daysInMonth.map((day) => {
            const dateStr = format(day, 'yyyy-MM-dd');
            const isToday = isSameDay(day, new Date());
            const isFuture = isAfter(startOfDay(day), startOfDay(new Date()));
            const existing = existingMap.get(dateStr);
            const config = dayConfigs[dateStr];
            const activeStatus = config?.status;
            const activeLeaveType = config?.leaveType;
            const activeHalfDay = config?.isHalfDay ?? false;

            const dayNumber = format(day, 'd');
            const dayOfWeek = getDay(day);
            const isWeekend = dayOfWeek === 0 || dayOfWeek === 6;

            return (
              <div
                key={dateStr}
                className={`flex min-h-28.75 flex-col justify-between rounded-xl border p-2.5 transition-colors ${getCellStatusClasses(activeStatus)}`}
              >
                {/* Day Cell Header */}
                <div className="flex items-center justify-between gap-1">
                  <div className="flex items-center gap-1.5">
                    <span
                      className={`font-mono text-xs font-semibold ${
                        isToday
                          ? 'text-primary'
                          : isWeekend
                            ? 'text-muted-foreground'
                            : 'text-foreground'
                      }`}
                    >
                      {dayNumber}
                    </span>
                    {isToday && (
                      <Badge className="h-4 bg-primary px-1.5 text-[10px] leading-none text-primary-foreground">
                        Today
                      </Badge>
                    )}
                    {!isToday && isFuture && (
                      <span className="text-[10px] text-muted-foreground/60">Future</span>
                    )}
                  </div>

                  {/* Existing Timesheet Tag */}
                  {isLoadingExisting ? (
                    <Loader2 className="h-3.5 w-3.5 animate-spin text-muted-foreground" />
                  ) : existing ? (
                    <Badge
                      variant="outline"
                      title={`Existing: ${getEnumLabel('TimeSheets', 'status', existing.status ?? '')}`}
                      className={`h-4.5 max-w-20 truncate px-1.5 text-[10px] ${getExistingBadgeClasses(existing.status)}`}
                    >
                      {existing.status === 'WorkFromHome'
                        ? 'WFH'
                        : existing.status === 'RestDay'
                          ? 'Off'
                          : existing.status}
                    </Badge>
                  ) : null}
                </div>

                {/* Status Dropdown */}
                <div className="mt-2 space-y-1.5">
                  <Select
                    value={activeStatus ?? 'none'}
                    onValueChange={(val) => handleSetDayStatus(dateStr, val)}
                  >
                    <SelectTrigger className="h-7 w-full px-2 text-xs" size="sm" showChevron>
                      <SelectValue placeholder="-- (Skip)">
                        {activeStatus
                          ? (BACKFILL_STATUSES.find((s) => s.value === activeStatus)?.label ??
                            activeStatus)
                          : '-- (Skip)'}
                      </SelectValue>
                    </SelectTrigger>
                    <SelectContent align="center" className="min-w-36">
                      <SelectItem value="none">-- (Skip)</SelectItem>
                      {BACKFILL_STATUSES.map((status) => (
                        <SelectItem key={status.value} value={status.value}>
                          {status.label}
                        </SelectItem>
                      ))}
                    </SelectContent>
                  </Select>

                  {/* If Leave status is selected: show leave type selector & half-day checkbox */}
                  {activeStatus ===
                    SeyalFeaturesAttendanceTimesheetsBackfillAttendanceStatus.Leave && (
                    <div className="space-y-1.5 pt-1">
                      <Select
                        value={activeLeaveType ?? SeyalDomainEnumsLeaveType.Casual}
                        onValueChange={(val) =>
                          handleSetDayLeaveType(dateStr, val as SeyalDomainEnumsLeaveType)
                        }
                      >
                        <SelectTrigger className="h-6 w-full px-1.5 text-[11px]" size="sm">
                          <SelectValue placeholder="Leave type">
                            {leaveTypeOptions.find(
                              (opt) =>
                                opt.value === (activeLeaveType ?? SeyalDomainEnumsLeaveType.Casual),
                            )?.label ??
                              activeLeaveType ??
                              'Casual'}
                          </SelectValue>
                        </SelectTrigger>
                        <SelectContent align="center" className="min-w-40">
                          {leaveTypeOptions.map((opt) => (
                            <SelectItem key={opt.value} value={opt.value}>
                              {opt.label}
                            </SelectItem>
                          ))}
                        </SelectContent>
                      </Select>

                      <label className="flex cursor-pointer items-center gap-1.5 text-[11px] text-muted-foreground">
                        <Checkbox
                          checked={activeHalfDay}
                          onCheckedChange={(checked) =>
                            handleSetDayHalfDay(dateStr, checked === true)
                          }
                          className="size-3.5"
                        />
                        <span>Half Day</span>
                      </label>
                    </div>
                  )}
                </div>
              </div>
            );
          })}
        </div>
      </div>

      {/* Bottom Sticky Action Bar */}
      <div className="sticky bottom-4 z-20 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-border bg-card/95 p-4 shadow-lg backdrop-blur-sm">
        <div className="flex items-center gap-2 text-xs text-muted-foreground">
          <CalendarDays className="h-4 w-4" />
          <span>
            <strong>{totalConfiguredDays}</strong> day
            {totalConfiguredDays === 1 ? '' : 's'} configured for backfill
          </span>
        </div>

        <div className="flex items-center gap-2">
          <Button
            type="button"
            variant="outline"
            onClick={() => navigate('/attendance/timesheets')}
          >
            Cancel
          </Button>

          <Button
            type="button"
            disabled={!employeeId || totalConfiguredDays === 0 || backfillMutation.isPending}
            onClick={() => setIsSubmitDialogOpen(true)}
            className="gap-1.5"
          >
            {backfillMutation.isPending && <Loader2 className="h-4 w-4 animate-spin" />}
            <span>
              Submit Backfill {totalConfiguredDays > 0 ? `(${totalConfiguredDays} Days)` : ''}
            </span>
          </Button>
        </div>
      </div>
      <Dialog open={isSubmitDialogOpen} onOpenChange={setIsSubmitDialogOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Submit attendance backfill</DialogTitle>
          </DialogHeader>
          <div className="space-y-1.5 p-4 pt-0">
            <label htmlFor="backfill-reason" className="text-xs font-medium text-foreground">
              Reason
            </label>
            <Input
              id="backfill-reason"
              value={defaultReason}
              onChange={(e) => setDefaultReason(e.target.value)}
              className="text-xs"
            />
          </div>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => setIsSubmitDialogOpen(false)}>
              Cancel
            </Button>
            <Button type="button" disabled={backfillMutation.isPending} onClick={handleSubmit}>
              {backfillMutation.isPending && <Loader2 className="animate-spin" />}
              Submit Backfill
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
};
