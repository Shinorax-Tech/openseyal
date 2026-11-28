import {
  seyalFeaturesAttendancePoliciesBatchDeleteAttendancePolicyEndpoint as deletePolicies,
  seyalFeaturesAttendancePoliciesGetAttendancePolicyEndpoint as getPolicy,
  seyalFeaturesAttendanceShiftsBatchDeleteShiftEndpoint as deleteShifts,
  seyalFeaturesAttendanceShiftsGetShiftEndpoint as getShift,
  seyalFeaturesAttendancePublicHolidaysBatchCreatePublicHolidayEndpoint as createHolidays,
  seyalFeaturesAttendancePublicHolidaysBatchUpdatePublicHolidayEndpoint as updateHolidays,
  seyalFeaturesAttendancePublicHolidaysBatchDeletePublicHolidayEndpoint as deleteHolidays,
  seyalFeaturesAttendancePublicHolidaysGetPublicHolidayEndpoint as getHoliday,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import type {
  SeyalFeaturesAttendancePoliciesAttendancePolicyResponse as Policy,
  SeyalFeaturesAttendanceShiftsShiftResponse as Shift,
  SeyalFeaturesAttendancePublicHolidaysBatchCreatePublicHolidayItem as HolidayInput,
  SeyalFeaturesAttendancePublicHolidaysPublicHolidayResponse as Holiday,
} from '@/api/models';
import { ifMatch } from '@/lib/batchEditor';
import { getFieldOptions } from '@/schema';

export type AttendanceResource = 'AttendancePolicies' | 'Shifts' | 'PublicHolidays';
export type AttendanceRecord = Policy | Shift | Holiday;
export type AttendanceValues = HolidayInput;
export type AttendanceDraft = AttendanceValues & {
  key: string;
  name: string;
  id?: string;
  concurrencyToken?: string;
  branchName?: string | null;
};
export type BatchMode = 'create' | 'edit' | 'delete';

const holidayInput = (row: AttendanceValues): HolidayInput => ({
  name: row.name?.trim(),
  branchId: row.branchId || null,
  date: row.date,
  type: row.type,
});

export function recordDraft(record: AttendanceRecord): AttendanceDraft {
  return {
    ...record,
    key: record.id ?? crypto.randomUUID(),
    name: ('name' in record && record.name) || record.branchName || 'Organization policy',
  };
}

export function newDraft(): AttendanceDraft {
  const base = { key: crypto.randomUUID(), name: '', branchId: null };
  return {
    ...base,
    date: '',
    type: getFieldOptions('PublicHolidays', 'type')[0]?.value as HolidayInput['type'],
  };
}

export function reloadRecord(resource: AttendanceResource, id: string) {
  if (resource === 'AttendancePolicies') return getPolicy(id, { includeDeleted: false });
  if (resource === 'Shifts') return getShift(id);
  return getHoliday(id);
}

export function saveAttendanceBatch(
  resource: AttendanceResource,
  mode: BatchMode,
  rows: AttendanceDraft[],
) {
  const identity = (row: AttendanceDraft) => ({
    id: row.id,
    ifMatch: ifMatch(row.concurrencyToken),
  });
  if (mode === 'delete') {
    const data = { items: rows.map(identity) };
    if (resource === 'AttendancePolicies') return deletePolicies(data);
    if (resource === 'Shifts') return deleteShifts(data);
    return deleteHolidays(data);
  }
  if (resource !== 'PublicHolidays') throw new Error('This bulk operation is unavailable.');
  return mode === 'create'
    ? createHolidays({ holidays: rows.map(holidayInput) })
    : updateHolidays({ updates: rows.map((row) => ({ ...holidayInput(row), ...identity(row) })) });
}
