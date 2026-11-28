/**
 * Timezone & Currency Formatting Utilities
 */

export const POPULAR_TIMEZONES = [
  'America/New_York',
  'America/Chicago',
  'America/Denver',
  'America/Los_Angeles',
  'Europe/London',
  'Europe/Paris',
  'Europe/Berlin',
  'Asia/Dubai',
  'Asia/Kolkata',
  'Asia/Singapore',
  'Asia/Tokyo',
  'Australia/Sydney',
  'Pacific/Auckland',
  'UTC',
];

export const POPULAR_CURRENCIES = [
  { code: 'USD', symbol: '$', label: 'USD - US Dollar' },
  { code: 'EUR', symbol: '€', label: 'EUR - Euro' },
  { code: 'GBP', symbol: '£', label: 'GBP - British Pound' },
  { code: 'INR', symbol: '₹', label: 'INR - Indian Rupee' },
  { code: 'AED', symbol: 'د.إ', label: 'AED - UAE Dirham' },
  { code: 'SGD', symbol: 'S$', label: 'SGD - Singapore Dollar' },
  { code: 'AUD', symbol: 'A$', label: 'AUD - Australian Dollar' },
  { code: 'CAD', symbol: 'C$', label: 'CAD - Canadian Dollar' },
  { code: 'JPY', symbol: '¥', label: 'JPY - Japanese Yen' },
];

export interface TimezoneOption {
  value: string;
  label: string;
  subLabel?: string;
}

export function getTimezoneOffset(timeZone: string): string {
  try {
    const now = new Date();
    return (
      new Intl.DateTimeFormat('en-US', {
        timeZone,
        timeZoneName: 'shortOffset',
      })
        .formatToParts(now)
        .find((p) => p.type === 'timeZoneName')?.value || ''
    );
  } catch {
    return '';
  }
}

/**
 * Returns complete list of IANA timezones supported by runtime or popular fallback list.
 */
export function getAllSupportedTimezones(): TimezoneOption[] {
  let zones: string[] = [];
  if (typeof Intl !== 'undefined' && typeof Intl.supportedValuesOf === 'function') {
    try {
      zones = Intl.supportedValuesOf('timeZone');
    } catch {
      zones = POPULAR_TIMEZONES;
    }
  }
  if (!zones || zones.length === 0) {
    zones = POPULAR_TIMEZONES;
  }

  return zones.map((tz) => {
    const offset = getTimezoneOffset(tz);
    return {
      value: tz,
      label: tz,
      subLabel: offset ? `(${offset})` : undefined,
    };
  });
}

/**
 * Returns a human-friendly timezone string including short offset and current time.
 * e.g., "America/New_York (UTC-5) - 10:42 AM"
 */
export function getTimezoneDisplay(timeZone?: string | null): string {
  if (!timeZone || !timeZone.trim()) return 'UTC';
  try {
    const now = new Date();
    const timeStr = new Intl.DateTimeFormat('en-US', {
      timeZone,
      hour: 'numeric',
      minute: '2-digit',
      hour12: true,
    }).format(now);

    const offsetPart = getTimezoneOffset(timeZone);

    return `${timeZone} (${offsetPart}) - ${timeStr}`;
  } catch {
    return timeZone;
  }
}
