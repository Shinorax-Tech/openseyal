const monthFormatter = new Intl.DateTimeFormat('en', { month: 'long', timeZone: 'UTC' });

export const MONTH_OPTIONS = Array.from({ length: 12 }, (_, index) => ({
  value: String(index + 1),
  label: monthFormatter.format(new Date(Date.UTC(2000, index, 1))),
}));
