import { getSchema } from '@/schema';
import type { GridifyQueryBuilder } from '@/lib/gridify';
import type { Announcement, Audience, EditorInput, Receipt } from './api';
import { Priority, Status } from './api';

export function toEditor(item?: Announcement): EditorInput {
  return {
    title: item?.title ?? '',
    content: item?.content ?? '',
    priority: item?.priority ?? Priority.Normal,
    requiresAcknowledgment: item?.requiresAcknowledgment ?? false,
    pinnedUntil: item?.pinnedUntil ?? null,
    expiresAt: item?.expiresAt ?? null,
    scheduledFor: item?.status === Status.Published ? null : (item?.scheduledFor ?? null),
    targetAllEmployees: item?.targetAllEmployees ?? false,
    audienceGroups:
      item?.audienceGroups?.map((group) => ({
        targetSubordinatesOnly: group.targetSubordinatesOnly,
        branchIds: group.branchTargets.map((target) => target.id),
        departmentIds: group.departmentTargets.map((target) => target.id),
        designationIds: group.designationTargets.map((target) => target.id),
      })) ?? [],
  };
}
export function toAudience(input: EditorInput): Audience {
  return {
    targetAllEmployees: Boolean(input.targetAllEmployees),
    audienceGroups: input.targetAllEmployees
      ? []
      : (input.audienceGroups?.map((group) => ({
          targetSubordinatesOnly: Boolean(group.targetSubordinatesOnly),
          branchIds: [...new Set(group.branchIds?.filter(Boolean))],
          departmentIds: [...new Set(group.departmentIds?.filter(Boolean))],
          designationIds: [...new Set(group.designationIds?.filter(Boolean))],
        })) ?? []),
  };
}
export function validateInput(input: EditorInput, status?: Announcement['status']): string | null {
  if (!input.title?.trim() || !input.content?.trim()) return 'Enter a title and content.';
  const audience = toAudience(input);
  if (
    !audience.targetAllEmployees &&
    (!audience.audienceGroups?.length ||
      audience.audienceGroups.some(
        (group) =>
          !group.targetSubordinatesOnly &&
          !group.branchIds?.length &&
          !group.departmentIds?.length &&
          !group.designationIds?.length,
      ))
  )
    return 'Choose at least one complete audience group.';
  if (status === Status.Scheduled && !input.scheduledFor)
    return 'Choose a future publication time.';
  if (input.scheduledFor && Date.parse(input.scheduledFor) <= Date.now())
    return 'Choose a future publication time.';
  if (
    input.expiresAt &&
    Date.parse(input.expiresAt) <=
      (input.scheduledFor ? Date.parse(input.scheduledFor) : Date.now())
  )
    return 'Expiry must be after publication.';
  return null;
}
export function applyReceipt(item: Announcement, receipt: Receipt): Announcement {
  return {
    ...item,
    readAt: receipt.readAt,
    acknowledgedAt: receipt.acknowledgedAt,
    isRead: Boolean(receipt.readAt),
    isAcknowledged: Boolean(receipt.acknowledgedAt),
    receiptConcurrencyToken: receipt.concurrencyToken,
    capabilities: item.capabilities && {
      ...item.capabilities,
      canMarkRead: !receipt.readAt && item.capabilities.canMarkRead,
      canAcknowledge: !receipt.acknowledgedAt && item.capabilities.canAcknowledge,
    },
  };
}
export function receiptToken(item: Announcement): string | undefined {
  return item.receiptConcurrencyToken || item.concurrencyToken;
}
export const timezone = Intl.DateTimeFormat().resolvedOptions().timeZone;
export function displayTime(value?: string | null) {
  return value ? new Date(value).toLocaleString(undefined, { timeZoneName: 'short' }) : '-';
}
export function localDateTime(value?: string | null) {
  if (!value) return '';
  const date = new Date(value);
  return new Date(date.getTime() - date.getTimezoneOffset() * 60_000).toISOString().slice(0, 16);
}

export function addSchemaOrder(
  builder: GridifyQueryBuilder,
  resource: 'Announcements' | 'AnnouncementRecipients',
  order: string,
) {
  for (const clause of order.split(',')) {
    const match = clause.trim().match(/^(\w+)(?:\s+(asc|desc))?$/i);
    if (match && getSchema(resource)?.fields[match[1]]?.sortable)
      builder.addOrderBy(match[1], match[2]?.toLowerCase() === 'desc');
  }
}
