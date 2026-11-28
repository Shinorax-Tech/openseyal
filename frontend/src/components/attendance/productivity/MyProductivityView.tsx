import { PageHeader } from '@/components/common/PageHeader';
import React, { useMemo } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  Activity,
  ChevronLeft,
  ChevronRight,
  Clock3,
  Coffee,
  Monitor,
} from '@/components/ui/icons';
import { addDays, format, isValid, parseISO } from 'date-fns';
import { DatePicker } from '@/components/common/DatePicker';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import { MetricStrip } from '@/components/common/MetricStrip';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { FilterBar } from '@/components/common/filters';
import { Progress } from '@/components/ui/progress';
import { useSeyalFeaturesAttendanceProductivityGetMyDailyProductivitiesEndpoint } from '@/api/endpoints/productivity-tracking/productivity-tracking';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';

const formatDuration = (seconds: number) => {
  const totalMinutes = Math.max(0, Math.floor(seconds / 60));
  const hours = Math.floor(totalMinutes / 60);
  const minutes = totalMinutes % 60;
  return hours > 0 ? `${hours}h ${minutes}m` : `${minutes}m`;
};

const formatTime = (value?: string) => {
  if (!value) return '-';
  const date = parseISO(value);
  return isValid(date) ? format(date, 'p') : value;
};

export const MyProductivityView: React.FC = () => {
  const [searchParams, setSearchParams] = useSearchParams();
  const dateParam = searchParams.get('date');
  const parsedDate = dateParam ? parseISO(dateParam) : null;
  const requestedDate = parsedDate && isValid(parsedDate) ? format(parsedDate, 'yyyy-MM-dd') : null;

  const latestQuery = useSeyalFeaturesAttendanceProductivityGetMyDailyProductivitiesEndpoint({
    page: 1,
    pageSize: 1,
    orderBy: 'date desc',
  });
  const latestDate = latestQuery.data?.data?.[0]?.date ?? null;
  const selectedDate = requestedDate || latestDate;
  const dateFilter = useMemo(() => {
    if (!selectedDate) return null;
    return createResourceQueryBuilder('DailyProductivityLogs')
      .addResourceCondition('date', ConditionalOperator.Equal, selectedDate)
      .build().filter;
  }, [selectedDate]);
  const dayQuery = useSeyalFeaturesAttendanceProductivityGetMyDailyProductivitiesEndpoint(
    { page: 1, pageSize: 1, filter: dateFilter ?? undefined },
    { query: { enabled: Boolean(selectedDate) } },
  );

  const log = dayQuery.data?.data?.[0];
  const trackedSeconds = log?.totalTrackedSeconds ?? 0;
  const idleSeconds = log?.totalIdleSeconds ?? 0;
  const activeSeconds = log?.activeSeconds ?? Math.max(trackedSeconds - idleSeconds, 0);
  const focusPercentage = log?.focusPercentage ?? (trackedSeconds > 0 ? 0 : 100);
  const apps = Object.entries(log?.appUsage ?? {}).sort((a, b) => b[1] - a[1]);
  const isLoading = latestQuery.isLoading || (Boolean(selectedDate) && dayQuery.isLoading);

  const setDate = (date: string | null) => {
    setSearchParams((current) => {
      const next = new URLSearchParams(current);
      if (date) next.set('date', date);
      else next.delete('date');
      return next;
    });
  };

  const shiftDate = (amount: number) => {
    if (!selectedDate) return;
    setDate(format(addDays(parseISO(selectedDate), amount), 'yyyy-MM-dd'));
  };

  if ((latestQuery.isError || dayQuery.isError) && !isLoading) {
    return (
      <NetworkUnavailable
        title="Couldn't load productivity"
        onRetry={() => {
          void latestQuery.refetch();
          void dayQuery.refetch();
        }}
      />
    );
  }

  return (
    <div className="flex animate-in flex-col gap-6 duration-200 fade-in">
      <PageHeader title="My Productivity" />

      {!isLoading && log && (
        <MetricStrip
          items={[
            { label: 'Tracked time', value: formatDuration(trackedSeconds) },
            { label: 'Active time', value: formatDuration(activeSeconds) },
            { label: 'Idle time', value: formatDuration(idleSeconds) },
            { label: 'Focus ratio', value: `${focusPercentage}%` },
          ]}
        />
      )}

      <FilterBar>
        <Button
          variant="ghost"
          size="icon"
          onClick={() => shiftDate(-1)}
          disabled={!selectedDate}
          className="h-8 w-8 cursor-pointer rounded-lg text-foreground hover:bg-card"
          aria-label="Previous day"
        >
          <ChevronLeft className="h-4 w-4" />
        </Button>
        <DatePicker
          value={selectedDate}
          onChange={setDate}
          clearable={false}
          maxDate={format(new Date(), 'yyyy-MM-dd')}
          className="w-40"
        />
        <Button
          variant="ghost"
          size="icon"
          onClick={() => shiftDate(1)}
          disabled={!selectedDate || selectedDate >= format(new Date(), 'yyyy-MM-dd')}
          className="h-8 w-8 cursor-pointer rounded-lg text-foreground hover:bg-card"
          aria-label="Next day"
        >
          <ChevronRight className="h-4 w-4" />
        </Button>
        <Button
          variant="ghost"
          size="sm"
          onClick={() => setDate(null)}
          className="h-8 rounded-lg px-2.5 text-xs font-medium"
        >
          Latest
        </Button>
      </FilterBar>

      {isLoading ? (
        <div className="rounded-xl border border-border bg-card p-8 text-center text-sm text-muted-foreground">
          Loading your productivity report…
        </div>
      ) : log ? (
        <>
          <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
            <section className="rounded-2xl border border-border bg-card p-5 shadow-xs">
              <div className="mb-4 flex items-center justify-between gap-3">
                <h3 className="flex items-center gap-2 font-serif text-sm font-semibold text-foreground">
                  <Monitor className="h-4 w-4 text-primary" />
                  Application activity
                </h3>
                <Badge variant="outline">{apps.length} apps</Badge>
              </div>
              {apps.length ? (
                <div className="space-y-4">
                  {apps.map(([name, seconds], index) => {
                    const share =
                      trackedSeconds > 0 ? Math.min((seconds / trackedSeconds) * 100, 100) : 0;
                    return (
                      <div key={name} className="space-y-1.5">
                        <div className="flex items-center justify-between gap-3 text-sm">
                          <span className="truncate font-medium text-foreground">{name}</span>
                          <span className="shrink-0 font-mono text-xs text-muted-foreground">
                            {formatDuration(seconds)}
                          </span>
                        </div>
                        <Progress
                          value={share}
                          className={
                            index % 2 === 0
                              ? 'h-2 bg-secondary'
                              : 'h-2 bg-secondary [&_[data-slot=progress-indicator]]:bg-chart-2'
                          }
                        />
                      </div>
                    );
                  })}
                </div>
              ) : (
                <p className="py-8 text-center text-sm text-muted-foreground">
                  No application activity was recorded for this day.
                </p>
              )}
            </section>

            <section className="rounded-2xl border border-border bg-card p-5 shadow-xs">
              <div className="mb-4 flex items-center justify-between gap-3">
                <h3 className="flex items-center gap-2 font-serif text-sm font-semibold text-foreground">
                  <Coffee className="h-4 w-4 text-warning" />
                  Idle periods
                </h3>
                <Badge variant="outline">{log.idlePeriods?.length ?? 0} periods</Badge>
              </div>
              {log.idlePeriods?.length ? (
                <div className="space-y-2">
                  {log.idlePeriods.map((period, index) => {
                    const start = period.start ? parseISO(period.start) : null;
                    const end = period.end ? parseISO(period.end) : null;
                    const duration =
                      start && end && isValid(start) && isValid(end)
                        ? Math.max(0, (end.getTime() - start.getTime()) / 1000)
                        : 0;
                    return (
                      <div
                        key={`${period.start}-${period.end}-${index}`}
                        className="flex items-center justify-between gap-3 rounded-xl border border-border bg-secondary/40 px-3 py-2.5"
                      >
                        <span className="flex items-center gap-2 text-sm text-foreground">
                          <Clock3 className="h-3.5 w-3.5 text-muted-foreground" />
                          {formatTime(period.start)} – {formatTime(period.end)}
                        </span>
                        <span className="shrink-0 font-mono text-xs text-muted-foreground">
                          {formatDuration(duration)}
                        </span>
                      </div>
                    );
                  })}
                </div>
              ) : (
                <p className="py-8 text-center text-sm text-muted-foreground">
                  No idle periods were recorded for this day.
                </p>
              )}
            </section>
          </div>
        </>
      ) : (
        <div className="rounded-2xl border border-dashed border-border bg-card px-6 py-12 text-center">
          <Activity className="mx-auto mb-3 h-8 w-8 text-muted-foreground" />
          <h3 className="font-serif text-base font-semibold text-foreground">
            No report available yet
          </h3>
        </div>
      )}
    </div>
  );
};
