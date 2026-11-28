import type { SeyalFeaturesAttendanceWorkWeekProfilesWorkWeekProfileResponse } from '@/api/models';
import { getSchema } from '@/schema';

export function getWorkWeekDays(): string[] {
  return Object.entries(getSchema('WorkWeekProfiles')?.fields ?? {})
    .filter(([, field]) => field.type === 'array')
    .map(([name]) => name);
}

export function getWorkWeekMatrix(
  profile: SeyalFeaturesAttendanceWorkWeekProfilesWorkWeekProfileResponse,
): Record<string, number[]> {
  return Object.fromEntries(
    getWorkWeekDays().map((day) => {
      const value = profile[day as keyof typeof profile];
      return [day, Array.isArray(value) ? [...value] : []];
    }),
  );
}

/** Default schedule for a new profile; each invocation returns independent arrays. */
export function getDefaultWorkWeekMatrix(): Record<string, number[]> {
  return Object.fromEntries(
    getWorkWeekDays().map((day) => [
      day,
      day === 'sunday' ? [] : day === 'saturday' ? [1, 3, 5] : [1, 2, 3, 4, 5],
    ]),
  );
}
