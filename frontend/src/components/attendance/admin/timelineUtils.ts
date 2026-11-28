import {
  addDays,
  addMonths,
  addQuarters,
  addWeeks,
  addYears,
  endOfMonth,
  endOfQuarter,
  endOfWeek,
  endOfYear,
  format,
  isValid,
  parseISO,
  startOfMonth,
  startOfQuarter,
  startOfWeek,
  startOfYear,
} from 'date-fns';

export const periods = ['Day', 'Week', 'Month', 'Quarter', 'Year', 'Custom'] as const;
export type TimelinePeriod = (typeof periods)[number];
export const dateKey = (date: Date) => format(date, 'yyyy-MM-dd');
export const validDate = (value: string | null, fallback: string) =>
  value && /^\d{4}-\d{2}-\d{2}$/.test(value) && isValid(parseISO(value)) ? value : fallback;

export function zonedDate(instant: Date, timeZone: string) {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(instant);
  const part = (type: string) => parts.find((p) => p.type === type)?.value;
  return `${part('year')}-${part('month')}-${part('day')}`;
}

// Convert local midnight to an instant without assuming a fixed UTC offset across DST.
export function midnight(date: string, timeZone: string) {
  const target = Date.parse(`${date}T00:00:00Z`);
  let instant = target;
  const formatter = new Intl.DateTimeFormat('en-US', {
    timeZone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
    hourCycle: 'h23',
  });
  for (let i = 0; i < 4; i++) {
    const parts = formatter.formatToParts(new Date(instant));
    const part = (type: string) => parts.find((p) => p.type === type)?.value;
    const wall = Date.parse(
      `${part('year')}-${part('month')}-${part('day')}T${part('hour')}:${part('minute')}:${part('second')}Z`,
    );
    const correction = target - wall;
    instant += correction;
    if (!correction) break;
  }
  return instant;
}

export function periodRange(period: TimelinePeriod, anchor: string, customTo: string) {
  const date = parseISO(anchor);
  switch (period) {
    case 'Week':
      return [
        dateKey(startOfWeek(date, { weekStartsOn: 1 })),
        dateKey(endOfWeek(date, { weekStartsOn: 1 })),
      ];
    case 'Month':
      return [dateKey(startOfMonth(date)), dateKey(endOfMonth(date))];
    case 'Quarter':
      return [dateKey(startOfQuarter(date)), dateKey(endOfQuarter(date))];
    case 'Year':
      return [dateKey(startOfYear(date)), dateKey(endOfYear(date))];
    case 'Custom':
      return [anchor, customTo];
    default:
      return [anchor, anchor];
  }
}

export function movePeriod(period: TimelinePeriod, anchor: string, amount: number) {
  const date = parseISO(anchor);
  const move = {
    Day: addDays,
    Week: addWeeks,
    Month: addMonths,
    Quarter: addQuarters,
    Year: addYears,
    Custom: addDays,
  }[period];
  return dateKey(move(date, amount));
}

export function duration(minutes = 0) {
  const value = Math.max(0, Math.floor(minutes));
  return `${Math.floor(value / 60)}h${value % 60 ? ` ${value % 60}m` : ''}`;
}

export function timeLabel(instant: string | number, timeZone: string, withDate = false) {
  return new Intl.DateTimeFormat(undefined, {
    timeZone,
    hour: 'numeric',
    minute: '2-digit',
    ...(withDate ? ({ month: 'short', day: 'numeric' } as const) : {}),
  }).format(new Date(instant));
}
