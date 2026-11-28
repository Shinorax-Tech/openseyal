import React, { useState, useEffect, useMemo } from 'react';
import {
  Clock,
  Fingerprint,
  LogOut,
  AlertCircle,
  Loader2,
  Calendar,
  ArrowRight,
  CheckCircle2,
} from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { useSeyalFeaturesAttendanceShiftsGetShiftEndpoint } from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { useSeyalFeaturesIdentityProfileGetMeEndpoint } from '@/api/endpoints/identity-access/identity-access';
import { format, parseISO } from 'date-fns';
import { useAttendancePunch } from '@/hooks/useAttendancePunch';

const formatShiftTime = (value: string) => {
  const [hours, minutes] = value.split(':').map(Number);
  if (!Number.isInteger(hours) || !Number.isInteger(minutes)) return value;
  const hour12 = hours % 12 || 12;
  const period = hours >= 12 ? 'PM' : 'AM';
  return `${hour12}:${String(minutes).padStart(2, '0')} ${period}`;
};

interface AttendanceHeroCardProps {
  onRequestRegularize?: () => void;
  fullDayHours?: number;
}

export const AttendanceHeroCard: React.FC<AttendanceHeroCardProps> = ({
  onRequestRegularize,
  fullDayHours = 8.0,
}) => {
  const {
    todayData,
    todayDataUpdatedAt,
    isPending,
    isLocating,
    actionError,
    actionSuccess,
    punchIn,
    punchOut,
  } = useAttendancePunch();
  const { data: profileData, isLoading: isProfileLoading } =
    useSeyalFeaturesIdentityProfileGetMeEndpoint();
  const { data: shiftData } = useSeyalFeaturesAttendanceShiftsGetShiftEndpoint(
    profileData?.shiftId || '',
    { query: { enabled: Boolean(profileData?.shiftId) } },
  );

  // Local digital clock
  const [currentTime, setCurrentTime] = useState<Date>(new Date());
  useEffect(() => {
    const timer = setInterval(() => setCurrentTime(new Date()), 1000);
    return () => clearInterval(timer);
  }, []);

  const secondsSinceResponse = todayData?.isClockedIn
    ? Math.max(0, Math.floor((currentTime.getTime() - todayDataUpdatedAt) / 1000))
    : 0;
  const elapsedSeconds =
    Math.max(0, todayData?.activeSessionElapsedSeconds ?? 0) + secondsSinceResponse;

  // Format elapsed seconds into HH:MM:SS
  const formatTimer = (totalSec: number) => {
    const hrs = Math.floor(totalSec / 3600);
    const mins = Math.floor((totalSec % 3600) / 60);
    const secs = totalSec % 60;
    return `${hrs.toString().padStart(2, '0')}:${mins
      .toString()
      .padStart(2, '0')}:${secs.toString().padStart(2, '0')}`;
  };

  // The response already includes active session time through the server snapshot.
  const totalWorked = todayData?.totalHoursWorked ?? 0;
  const combinedHours = Math.round((totalWorked + secondsSinceResponse / 3600) * 10) / 10;
  const progressRatio = Math.min(combinedHours / fullDayHours, 1.25);

  // Ring stroke color mapped to semantic CSS variable tokens
  const ringStroke = useMemo(() => {
    if (combinedHours >= fullDayHours * 1.1) return 'var(--info)'; // Overtime
    if (combinedHours >= fullDayHours) return 'var(--success)'; // Full
    if (combinedHours >= fullDayHours / 2) return 'var(--warning)'; // Half
    return 'var(--muted-foreground)'; // Default
  }, [combinedHours, fullDayHours]);

  return (
    <div>
      {/* Time and shift */}
      <div className="flex flex-col justify-between gap-4 border-b border-border pb-5 md:flex-row md:items-center">
        <div>
          <div className="flex items-center gap-2.5">
            <span className="font-mono text-3xl font-bold tracking-tight text-foreground md:text-4xl">
              {format(currentTime, 'hh:mm:ss')}
            </span>
            <span className="mb-1 self-end font-mono text-sm font-semibold text-primary md:text-base">
              {format(currentTime, 'a')}
            </span>
          </div>
          <p className="mt-0.5 flex items-center gap-1.5 text-xs text-muted-foreground">
            <Calendar className="h-3.5 w-3.5 text-muted-foreground/70" />
            {format(currentTime, 'EEEE, MMMM dd, yyyy')}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-3 text-sm text-muted-foreground">
          <span className="flex items-center gap-1.5">
            <Clock className="h-3.5 w-3.5 text-primary" />
            {isProfileLoading
              ? 'Loading shift…'
              : profileData?.shiftId
                ? `${shiftData?.name || profileData.shiftName || 'Assigned shift'}${
                    shiftData?.startTime && shiftData.endTime
                      ? ` (${formatShiftTime(shiftData.startTime)}–${formatShiftTime(shiftData.endTime)})`
                      : ''
                  }`
                : 'No shift assigned'}
          </span>
          {todayData?.isApprovedWfh && <span className="text-success">Work from home</span>}
        </div>
      </div>

      {/* Main Interactive Punch & Progress Section */}
      <div className="grid grid-cols-1 items-center gap-6 py-6 md:grid-cols-12">
        {/* Left: Punch Control Hero */}
        <div className="flex flex-col gap-4 md:col-span-7">
          <div className="flex items-center gap-3">
            {todayData?.isClockedIn ? (
              <div className="inline-flex items-center gap-2 rounded-full border border-success/30 bg-success-soft px-3 py-1.5 text-xs font-semibold text-success">
                <span className="h-2.5 w-2.5 animate-pulse rounded-full bg-success" />
                {todayData?.isApprovedWfh ? 'Working from home since ' : 'Working since '}
                {todayData.activeSessionStart
                  ? format(parseISO(todayData.activeSessionStart), 'hh:mm a')
                  : 'N/A'}
              </div>
            ) : (
              <div className="inline-flex items-center gap-2 rounded-full border border-border bg-secondary px-3 py-1.5 text-xs font-medium text-muted-foreground">
                <span className="h-2 w-2 rounded-full bg-muted-foreground/60" />
                Not clocked in
              </div>
            )}
          </div>

          {/* Active Elapsed Timer Banner */}
          {todayData?.isClockedIn && (
            <div className="flex items-center justify-between border-y border-border py-3">
              <div>
                <p className="text-xs font-medium text-muted-foreground">Time on shift</p>
                <p className="mt-0.5 font-mono text-3xl font-bold tracking-wider text-foreground">
                  {formatTimer(elapsedSeconds)}
                </p>
              </div>
              <div className="text-right">
                <p className="text-xs text-muted-foreground">Hours today</p>
                <p className="font-mono text-lg font-semibold text-success">
                  {combinedHours.toFixed(1)} hrs
                </p>
              </div>
            </div>
          )}

          {/* Action Buttons */}
          <div className="flex flex-wrap items-center gap-3 pt-1">
            {!todayData?.isClockedIn ? (
              <Button
                size="lg"
                disabled={isPending || isLocating}
                onClick={punchIn}
                className="flex h-14 cursor-pointer items-center gap-2.5 rounded-xl bg-success px-8 text-base font-semibold text-success-foreground shadow-xs transition-all hover:bg-success/90"
              >
                {isPending || isLocating ? (
                  <>
                    <Loader2 className="h-5 w-5 animate-spin" />
                    <span>Clocking in…</span>
                  </>
                ) : (
                  <>
                    <Fingerprint className="h-5 w-5" />
                    <span>Clock In Now</span>
                  </>
                )}
              </Button>
            ) : (
              <Button
                size="lg"
                disabled={isPending || isLocating}
                onClick={punchOut}
                className="flex h-14 cursor-pointer items-center gap-2.5 rounded-xl bg-destructive px-8 text-base font-semibold text-destructive-foreground shadow-xs transition-all hover:bg-destructive/90"
              >
                {isPending || isLocating ? (
                  <>
                    <Loader2 className="h-5 w-5 animate-spin" />
                    <span>Clocking out…</span>
                  </>
                ) : (
                  <>
                    <LogOut className="h-5 w-5" />
                    <span>Clock Out</span>
                  </>
                )}
              </Button>
            )}

            {onRequestRegularize && (
              <Button
                type="button"
                variant="outline"
                onClick={onRequestRegularize}
                className="flex h-14 cursor-pointer items-center gap-2 rounded-xl border-border bg-card px-5 text-sm font-medium text-foreground hover:bg-secondary"
              >
                <Clock className="h-4 w-4 text-warning" />
                <span>Missed Punch?</span>
              </Button>
            )}
          </div>

          {/* Banners & Messages */}
          {actionError && (
            <Alert className="mt-1 flex items-center gap-2 rounded-xl border-destructive/30 bg-destructive-soft px-3 py-2.5 text-xs text-destructive">
              <AlertCircle className="h-4 w-4 shrink-0" />
              <AlertDescription>{actionError}</AlertDescription>
            </Alert>
          )}

          {actionSuccess && (
            <Alert className="mt-1 flex items-center gap-2 rounded-xl border-success/30 bg-success-soft px-3 py-2.5 text-xs text-success">
              <CheckCircle2 className="h-4 w-4 shrink-0" />
              <AlertDescription>{actionSuccess}</AlertDescription>
            </Alert>
          )}
        </div>

        {/* Right: Radial Daily Progress Ring */}
        <div className="flex flex-col items-center justify-center gap-1 md:col-span-5">
          <div className="relative flex size-36 items-center justify-center">
            {/* SVG Radial Meter */}
            <svg aria-hidden="true" className="size-full -rotate-90" viewBox="0 0 100 100">
              <circle
                cx="50"
                cy="50"
                r="40"
                fill="transparent"
                stroke="var(--border)"
                strokeWidth="6"
              />
              <circle
                cx="50"
                cy="50"
                r="40"
                fill="transparent"
                stroke={ringStroke}
                strokeWidth="6"
                strokeDasharray={`${2 * Math.PI * 40}`}
                strokeDashoffset={`${2 * Math.PI * 40 * (1 - Math.min(progressRatio, 1))}`}
                strokeLinecap="round"
                className="transition-all duration-700 ease-out"
              />
            </svg>

            {/* Inner Content */}
            <div className="absolute flex flex-col items-center justify-center text-center">
              <span className="font-mono text-2xl font-bold text-foreground">
                {combinedHours.toFixed(1)}h
              </span>
              <span className="mt-0.5 text-xs font-medium text-muted-foreground">
                of {fullDayHours}h required
              </span>
            </div>
          </div>
          <span className="text-xs font-medium text-muted-foreground">
            {Math.round((combinedHours / fullDayHours) * 100)}% complete
          </span>
        </div>
      </div>

      {/* Today's Punch Feed */}
      <div className="mt-4 border-t border-border pt-4">
        <div className="mb-3 flex items-center justify-between">
          <h4 className="flex items-center gap-2 text-xs font-semibold tracking-wider text-muted-foreground uppercase">
            <Clock className="h-3.5 w-3.5 text-primary" />
            Today's Punch Log
          </h4>
          <span className="text-xs text-muted-foreground">
            {todayData?.sessions?.length ?? 0} punches
          </span>
        </div>

        {todayData?.sessions && todayData.sessions.length > 0 ? (
          <div className="divide-y divide-border">
            {todayData.sessions.map((sess, idx) => {
              const inTime = sess.checkIn ? format(parseISO(sess.checkIn), 'hh:mm a') : '--';
              const outTime = sess.checkOut ? format(parseISO(sess.checkOut), 'hh:mm a') : 'Active';
              const durationMins = sess.totalMinutes;
              const formattedDuration = durationMins
                ? `${Math.floor(durationMins / 60)}h ${durationMins % 60}m`
                : 'In Progress';

              return (
                <div
                  key={sess.id || idx}
                  className="flex items-center justify-between py-3 text-xs first:pt-0 last:pb-0"
                >
                  <div className="flex items-center gap-2.5">
                    <div className="flex h-7 w-7 items-center justify-center rounded-full bg-secondary text-xs font-bold text-muted-foreground">
                      #{idx + 1}
                    </div>
                    <div>
                      <div className="flex items-center gap-1.5 font-medium text-foreground">
                        <span>{inTime}</span>
                        <ArrowRight className="h-3 w-3 text-muted-foreground" />
                        <span
                          className={
                            sess.checkOut ? 'text-muted-foreground' : 'font-semibold text-primary'
                          }
                        >
                          {outTime}
                        </span>
                      </div>
                      <p className="mt-0.5 text-[11px] text-muted-foreground">
                        {formattedDuration}
                      </p>
                    </div>
                  </div>

                  <span
                    className={
                      !sess.checkOut ? 'text-xs text-success' : 'text-xs text-muted-foreground'
                    }
                  >
                    {!sess.checkOut ? 'In progress' : 'Complete'}
                  </span>
                </div>
              );
            })}
          </div>
        ) : (
          <div className="py-4 text-center text-xs text-muted-foreground">
            No punches yet today.
          </div>
        )}
      </div>
    </div>
  );
};
