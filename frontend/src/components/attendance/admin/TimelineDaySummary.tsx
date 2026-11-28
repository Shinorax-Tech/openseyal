import type { SeyalFeaturesAttendanceTimelineAttendanceTimelineDay as TimelineDay } from '@/api/models';
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip';
import { getEnumLabel } from '@/schema';
import { duration, timeLabel } from './timelineUtils';

export function TimelineDaySummary({ day, onClick }: { day: TimelineDay; onClick?: () => void }) {
  const summary = day.summary;
  const completed = summary?.completedMinutes ?? 0;
  const active = summary?.activeMinutes ?? 0;
  const expected = day.schedule?.expectedMinutes;
  const scale = Math.max(expected ?? 0, completed + active, 1);
  const color = summary?.hasErrors ? 'bg-destructive' : 'bg-success';
  const outside = summary?.completedOutsideScheduleMinutes;
  return (
    <Tooltip>
      <TooltipTrigger
        render={
          <button
            type="button"
            onClick={onClick}
            className="relative w-full overflow-hidden rounded-md border border-border px-2 pt-2 pb-3 text-left text-xs focus-visible:ring-2 focus-visible:ring-ring"
            aria-label={`${day.date}: ${duration(completed)} completed, ${expected == null ? 'expected hours unavailable' : `${duration(expected)} expected`}`}
          >
            <span
              className={`absolute bottom-0 left-0 h-1.5 opacity-25 ${color}`}
              style={{ width: `${Math.min(100, ((completed + active) / scale) * 100)}%` }}
            />
            <span
              className={`absolute bottom-0 left-0 h-1.5 ${color}`}
              style={{ width: `${(completed / scale) * 100}%` }}
            />
            <span className="relative block font-medium whitespace-nowrap tabular-nums">
              {duration(completed)} / {expected == null ? '-' : duration(expected)}
            </span>
            <span className="relative mt-1 block truncate text-[10px] text-muted-foreground">
              {summary?.hasErrors
                ? 'Needs attention'
                : summary?.hasActiveSession
                  ? 'Signed in'
                  : getEnumLabel('AttendanceTimelineSchedules', 'kind', day.schedule?.kind ?? '')}
            </span>
          </button>
        }
      />
      <TooltipContent className="block space-y-1">
        <p className="font-semibold">
          {day.date} ·{' '}
          {day.schedule?.shiftName ||
            getEnumLabel('AttendanceTimelineSchedules', 'kind', day.schedule?.kind ?? '')}
        </p>
        <p>
          Completed: {duration(completed)} /{' '}
          {expected == null ? 'Expected hours unavailable' : duration(expected)}
        </p>
        {summary?.hasActiveSession && (
          <p>In progress: {duration(active)} (excluded from completed hours)</p>
        )}
        {outside != null && <p>Completed outside working hours: {duration(outside)}</p>}
        {summary?.activeOutsideScheduleMinutes != null && summary.hasActiveSession && (
          <p>In progress outside working hours: {duration(summary.activeOutsideScheduleMinutes)}</p>
        )}
        {day.schedule?.workingPeriods?.map((period) => (
          <p key={period.startAt}>
            {timeLabel(period.startAt, day.timezone || 'UTC', true)} –{' '}
            {timeLabel(period.endAt, day.timezone || 'UTC', true)}
          </p>
        ))}
        <p>
          {[day.branchName, day.departmentName].filter(Boolean).join(' · ')} · {day.timezone}
        </p>
        {day.attendanceStatus && (
          <p>{getEnumLabel('TimeSheets', 'status', day.attendanceStatus)}</p>
        )}
        {day.hoursObserved != null && <p>Observed: {day.hoursObserved}h</p>}
      </TooltipContent>
    </Tooltip>
  );
}
