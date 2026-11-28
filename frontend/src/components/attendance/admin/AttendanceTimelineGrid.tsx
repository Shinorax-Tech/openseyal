import { ProfileAvatar } from '@/components/ui/avatar';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { addDays, eachDayOfInterval, format, parseISO } from 'date-fns';
import { AlertTriangle } from '@/components/ui/icons';
import type { CSSProperties, ReactNode } from 'react';
import type {
  SeyalFeaturesAttendanceTimelineAttendanceTimelineResponse as TimelineResponse,
  SeyalFeaturesAttendanceTimelineEmployeeTimeline as EmployeeTimeline,
} from '@/api/models';
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip';
import { getEnumLabel } from '@/schema';
import {
  Table,
  TableHeader,
  TableBody,
  TableRow,
  TableHead,
  TableCell,
} from '@/components/ui/table';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { TimelineDaySummary } from './TimelineDaySummary';
import { dateKey, duration, midnight, timeLabel } from './timelineUtils';

function EmployeeLabel({ employee }: { employee: EmployeeTimeline }) {
  const name = `${employee.firstName ?? ''} ${employee.lastName ?? ''}`.trim();
  return (
    <div className="flex items-center gap-2">
      <ProfileAvatar fallback="user" src={employee.profileImageUrl} className="size-8" />
      <div className="min-w-0">
        <p className="truncate text-xs font-medium" title={name}>
          <EntityLink type="employee" id={employee.employeeId} label={name} />
        </p>
        <p className="truncate text-[10px] text-muted-foreground">
          <EntityLink type="employee" id={employee.employeeId} label={employee.employeeCode} />
        </p>
      </div>
    </div>
  );
}

export function AttendanceTimelineGrid({
  data,
  from,
  to,
  sessions,
  onOpenDay,
  sortField,
  sortDirection,
  onSort,
  status,
  pagination,
}: {
  data: TimelineResponse;
  from: string;
  to: string;
  sessions: boolean;
  onOpenDay: (date: string) => void;
  sortField: string | null;
  sortDirection: 'asc' | 'desc' | null;
  onSort: (field: string, multiSort?: boolean) => void;
  status?: ReactNode;
  pagination: ReactNode;
}) {
  const dates = eachDayOfInterval({ start: parseISO(from), end: parseISO(to) });
  const zone = data.displayTimezone || 'UTC';
  const start = midnight(from, zone);
  const end = midnight(dateKey(addDays(parseISO(to), 1)), zone);
  const span = end - start;
  const dayWidth = dates.length === 1 ? 1344 : 480;
  const width = dates.length * (sessions ? dayWidth : 124);
  const position = (a: number, b: number): CSSProperties => ({
    left: `${Math.max(0, ((a - start) / span) * 100)}%`,
    width: `${Math.max(0, ((Math.min(end, b) - Math.max(start, a)) / span) * 100)}%`,
  });
  const tickStep = (dates.length === 1 ? 1 : 4) * 3600000;
  const ticks = Array.from({ length: Math.ceil(span / tickStep) }, (_, i) => start + i * tickStep);
  const now = Date.parse(data.generatedAt || '');
  return (
    <div className="isolate overflow-hidden rounded-xl border border-border bg-card shadow-xs">
      <Table
        className="w-full table-fixed border-collapse text-left"
        style={{ minWidth: status ? 640 : width + 224 }}
      >
        <TableHeader>
          <TableRow>
            <TableHead className="sticky left-0 z-20 w-56 border-r border-b border-border bg-card p-3 text-xs">
              <SortableTableHead
                field="firstName"
                label="Employee"
                sortField={sortField}
                sortDirection={sortDirection}
                onSort={onSort}
                className="h-7 px-0 text-xs"
              />
              <div className="flex gap-2">
                <SortableTableHead
                  field="lastName"
                  label="Last name"
                  sortField={sortField}
                  sortDirection={sortDirection}
                  onSort={onSort}
                  className="h-6 px-0 text-[10px]"
                />
                <SortableTableHead
                  field="employeeCode"
                  label="Code"
                  sortField={sortField}
                  sortDirection={sortDirection}
                  onSort={onSort}
                  className="h-6 px-0 text-[10px]"
                />
              </div>
            </TableHead>
            <TableHead
              className="relative isolate z-0 border-b border-border p-0"
              style={{ width: status ? undefined : width }}
            >
              {status ? (
                <span className="px-3 text-xs">Attendance</span>
              ) : sessions ? (
                <div className="relative h-16">
                  {dates.map((date) => (
                    <button
                      type="button"
                      key={dateKey(date)}
                      onClick={() => onOpenDay(dateKey(date))}
                      className="absolute top-0 h-8 border-r border-border px-2 text-xs font-medium hover:bg-muted"
                      style={position(
                        midnight(dateKey(date), zone),
                        midnight(dateKey(addDays(date, 1)), zone),
                      )}
                    >
                      {format(date, 'EEE, d MMM')}
                    </button>
                  ))}
                  {ticks.map((tick) => (
                    <span
                      key={tick}
                      className="absolute bottom-0 h-8 border-l border-border px-1 pt-2 text-[10px] font-normal text-muted-foreground"
                      style={{ left: `${((tick - start) / span) * 100}%` }}
                    >
                      {timeLabel(tick, zone)}
                    </span>
                  ))}
                </div>
              ) : (
                <div className="flex">
                  {dates.map((date) => (
                    <button
                      type="button"
                      key={dateKey(date)}
                      onClick={() => onOpenDay(dateKey(date))}
                      className="w-[124px] shrink-0 border-r border-border px-2 py-3 text-xs hover:bg-muted"
                    >
                      {format(date, 'EEE')}
                      <span className="block font-normal text-muted-foreground">
                        {format(date, 'd MMM')}
                      </span>
                    </button>
                  ))}
                </div>
              )}
            </TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {status && (
            <TableRow>
              <TableCell colSpan={2} className="whitespace-normal">
                {status}
              </TableCell>
            </TableRow>
          )}
          {!status &&
            data.data?.map((employee) => {
              const allSessions = [
                ...new Map(
                  employee.days
                    ?.flatMap((day) => day.sessions ?? [])
                    .map((session) => [session.id, session]),
                ).values(),
              ];
              // Keep overlapping/error entries on separate tracks so each remains visible.
              const tracks: number[] = [];
              const entries = allSessions.map((session) => {
                const a = Date.parse(session.checkIn || '');
                const b = session.checkOut ? Date.parse(session.checkOut) : now;
                if (!Number.isFinite(a) || !Number.isFinite(b) || a >= end || b < start)
                  return null;
                const drawEnd = Math.max(a + 60000, b);
                let track = tracks.findIndex((lastEnd) => lastEnd <= a);
                if (track === -1) track = tracks.length;
                tracks[track] = drawEnd;
                return { session, a, b: drawEnd, track };
              });
              return (
                <TableRow key={employee.employeeId}>
                  <TableCell className="sticky left-0 z-10 border-r border-b border-border bg-card p-3 align-top">
                    <EmployeeLabel employee={employee} />
                    {dates.length === 1 && employee.days?.[0] && (
                      <div className="mt-2">
                        <TimelineDaySummary day={employee.days[0]} />
                      </div>
                    )}
                  </TableCell>
                  <TableCell className="relative isolate z-0 border-b border-border p-0 align-top">
                    {sessions ? (
                      <div>
                        <div
                          className="relative overflow-hidden bg-muted"
                          style={{
                            height: Math.max(
                              dates.length === 1 ? 100 : 64,
                              tracks.length * 30 + 24,
                            ),
                          }}
                        >
                          {employee.days
                            ?.flatMap((day) => day.schedule?.workingPeriods ?? [])
                            .map((period) => (
                              <div
                                key={period.startAt}
                                className="absolute inset-y-0 bg-background"
                                style={position(
                                  Date.parse(period.startAt),
                                  Date.parse(period.endAt),
                                )}
                              />
                            ))}
                          {ticks.map((tick) => (
                            <div
                              key={tick}
                              className="pointer-events-none absolute inset-y-0 border-l border-border/60"
                              style={{ left: `${((tick - start) / span) * 100}%` }}
                            />
                          ))}
                          {now >= start && now < end && (
                            <div
                              className="pointer-events-none absolute inset-y-0 z-10 border-l border-primary"
                              style={{ left: `${((now - start) / span) * 100}%` }}
                            />
                          )}
                          {entries.map((entry) => {
                            if (!entry) return null;
                            const { session, a, b, track } = entry;
                            const error = session.state === 'Error';
                            const active = !session.checkOut;
                            const label = active
                              ? `From ${timeLabel(a, zone)}`
                              : `${duration(session.completedMinutes)} (${timeLabel(a, zone)} – ${timeLabel(session.checkOut!, zone)})`;
                            return (
                              <Tooltip key={session.id}>
                                <TooltipTrigger
                                  render={
                                    <button
                                      type="button"
                                      className={`absolute z-10 flex h-6 min-w-1 items-center gap-1 overflow-hidden rounded px-1.5 text-left text-[11px] font-medium focus-visible:ring-2 focus-visible:ring-ring ${error ? 'bg-destructive text-destructive-foreground' : active ? 'bg-success/65 text-foreground' : 'bg-muted text-foreground'}`}
                                      style={{ ...position(a, b), top: track * 30 + 12 }}
                                      aria-label={label}
                                    >
                                      {error && <AlertTriangle className="size-3 shrink-0" />}
                                      <span className="truncate">{label}</span>
                                    </button>
                                  }
                                />
                                <TooltipContent className="block space-y-1">
                                  <p className="font-semibold">
                                    {getEnumLabel(
                                      'AttendanceTimelineSessions',
                                      'state',
                                      session.state ?? '',
                                    )}
                                  </p>
                                  <p>In: {timeLabel(a, zone, true)}</p>
                                  <p>
                                    Out:{' '}
                                    {session.checkOut
                                      ? timeLabel(session.checkOut, zone, true)
                                      : 'Still signed in'}
                                  </p>
                                  <p>
                                    {duration(
                                      active ? session.activeMinutes : session.completedMinutes,
                                    )}{' '}
                                    {active ? 'in progress' : 'completed'}
                                  </p>
                                  <p>
                                    Work date: {session.workDate} · {session.timezone}
                                  </p>
                                  {session.issues?.map((issue) => (
                                    <p key={issue.code}>{issue.message}</p>
                                  ))}
                                </TooltipContent>
                              </Tooltip>
                            );
                          })}
                        </div>
                        {dates.length > 1 && (
                          <div className="relative h-20 border-t border-border">
                            {dates.map((date) => {
                              const key = dateKey(date);
                              const day = employee.days?.find((item) => item.date === key);
                              return (
                                <div
                                  key={key}
                                  className="absolute px-2 py-2"
                                  style={position(
                                    midnight(key, zone),
                                    midnight(dateKey(addDays(date, 1)), zone),
                                  )}
                                >
                                  {day && (
                                    <TimelineDaySummary day={day} onClick={() => onOpenDay(key)} />
                                  )}
                                </div>
                              );
                            })}
                          </div>
                        )}
                      </div>
                    ) : (
                      <div className="flex">
                        {dates.map((date) => {
                          const key = dateKey(date);
                          const day = employee.days?.find((item) => item.date === key);
                          return (
                            <div
                              key={key}
                              className="w-[124px] shrink-0 border-r border-border p-2"
                            >
                              {day ? (
                                <TimelineDaySummary day={day} onClick={() => onOpenDay(key)} />
                              ) : (
                                <span className="block py-3 text-center text-xs text-muted-foreground">
                                  -
                                </span>
                              )}
                            </div>
                          );
                        })}
                      </div>
                    )}
                  </TableCell>
                </TableRow>
              );
            })}
        </TableBody>
      </Table>
      {pagination}
    </div>
  );
}
