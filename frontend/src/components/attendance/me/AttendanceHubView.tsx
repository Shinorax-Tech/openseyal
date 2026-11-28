import { useTabState } from '@/hooks/useTabState';
import React, { useMemo } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { AttendanceHeroCard } from './AttendanceHeroCard';
import { MonthlyCalendarHeatmap } from './MonthlyCalendarHeatmap';
import { useSeyalFeaturesAttendanceTimesheetsGetMyTimesheetsEndpoint } from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { format, startOfMonth, endOfMonth, parseISO, isValid } from 'date-fns';
import { MyWfhRequestsCard } from './MyWfhRequestsCard';
import { MetricStrip } from '@/components/common/MetricStrip';
import { PageTabs } from '@/components/common/PageTabs';
import { ConditionalOperator, GridifyQueryBuilder } from '@/lib/gridify';
import { PageHeader } from '@/components/common/PageHeader';

export const AttendanceHubView: React.FC = () => {
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const activeSection = useTabState({
    storageKey: 'my-attendance',
    tabs: ['today', 'calendar', 'wfh'],
    defaultTab: 'today',
    requestedTab:
      searchParams.get('section') ??
      (searchParams.has('date') || searchParams.has('month') ? 'calendar' : null),
  });

  // Read month from query param ?month=YYYY-MM, fallback to current
  const monthParam = searchParams.get('month');
  const currentMonth = useMemo(() => {
    if (monthParam && /^\d{4}-\d{2}$/.test(monthParam)) {
      const parsed = parseISO(`${monthParam}-01`);
      if (isValid(parsed)) return parsed;
    }
    return new Date();
  }, [monthParam]);

  const monthStartStr = format(startOfMonth(currentMonth), 'yyyy-MM-dd');
  const monthEndStr = format(endOfMonth(currentMonth), 'yyyy-MM-dd');
  const filter = new GridifyQueryBuilder()
    .addCondition('date', ConditionalOperator.GreaterThanOrEqual, monthStartStr)
    .and()
    .addCondition('date', ConditionalOperator.LessThanOrEqual, monthEndStr)
    .build().filter;

  // Fetch monthly timesheets to calculate KPI statistics for the selected month
  const { data: timesheetsData } = useSeyalFeaturesAttendanceTimesheetsGetMyTimesheetsEndpoint(
    {
      page: 1,
      pageSize: 35,
      filter,
      orderBy: 'date asc',
    },
    { query: { enabled: activeSection === 'calendar' } },
  );

  const stats = React.useMemo(() => {
    let presentCount = 0;
    let lateCount = 0;
    let totalHours = 0;
    let absentCount = 0;

    if (timesheetsData?.data) {
      timesheetsData.data.forEach((ts) => {
        if (ts.status === 'Present' || ts.status === 'WorkFromHome') {
          presentCount++;
        } else if (ts.status === 'Late') {
          presentCount++;
          lateCount++;
        } else if (ts.status === 'Absent') {
          absentCount++;
        }
        totalHours += ts.hoursWorked ?? ts.hoursObserved ?? 0;
      });
    }

    return {
      presentCount,
      lateCount,
      absentCount,
      totalHours: Math.round(totalHours * 10) / 10,
    };
  }, [timesheetsData]);

  const handleOpenRegularize = (date?: string) => {
    navigate(`/attendance/regularizations${date ? `?date=${date}` : ''}`);
  };

  return (
    <div className="flex animate-in flex-col gap-6 duration-200 fade-in">
      <PageHeader title="My Attendance" />
      <PageTabs
        value={activeSection}
        tabs={[
          { value: 'today', label: 'Today' },
          { value: 'calendar', label: 'Calendar' },
          { value: 'wfh', label: 'WFH requests' },
        ]}
        onValueChange={(value) =>
          setSearchParams((previous) => {
            const next = new URLSearchParams(previous);
            next.set('tab', value);
            return next;
          })
        }
      />
      {activeSection === 'calendar' && (
        <MetricStrip
          items={[
            { label: 'Present', value: `${stats.presentCount} days` },
            { label: 'Hours worked', value: `${stats.totalHours} hrs` },
            { label: 'Late arrivals', value: `${stats.lateCount} days` },
            { label: 'Absences', value: `${stats.absentCount} days` },
          ]}
        />
      )}

      {activeSection === 'today' && (
        <AttendanceHeroCard onRequestRegularize={() => handleOpenRegularize()} />
      )}
      {activeSection === 'calendar' && (
        <MonthlyCalendarHeatmap onRequestRegularize={(dt) => handleOpenRegularize(dt)} />
      )}
      {activeSection === 'wfh' && <MyWfhRequestsCard />}
    </div>
  );
};
