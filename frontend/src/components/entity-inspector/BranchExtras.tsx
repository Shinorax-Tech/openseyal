import {
  Table,
  TableHeader,
  TableBody,
  TableRow,
  TableHead,
  TableCell,
} from '@/components/ui/table';
import { getWorkWeekDays, getWorkWeekMatrix } from '@/lib/workWeek';
import { EntityLink } from './EntityLink';
import {
  useSeyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfileEndpoint,
  useSeyalFeaturesAttendancePublicHolidaysGetPublicHolidaysEndpoint,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { useSeyalFeaturesCoreHRBranchesOverridesGetBranchOverridesEndpoint } from '@/api/endpoints/core-hr/core-hr';
import type { SeyalFeaturesCoreHREmployeesPreferencesChannelPreferenceDto } from '@/api/models';
import { WorkWeekOccurrenceMatrix } from '@/components/attendance/admin/WorkWeekOccurrenceMatrix';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { Badge } from '@/components/ui/badge';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { getEnumLabel, getFieldOptions } from '@/schema';
import { InspectorSection, QueryContent, useInspectorPage } from './InspectorShared';

export function BranchWorkWeek({ id }: { id: string }) {
  const query = useSeyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfileEndpoint(id);
  const profile = query.data;
  return (
    <InspectorSection title="Work week">
      <QueryContent query={query}>
        <p className="mb-3 text-sm font-medium">
          <EntityLink type="workWeekProfile" id={id} label={profile?.name} />
        </p>
        {profile?.description && (
          <p className="mb-3 text-xs text-muted-foreground">{profile.description}</p>
        )}
        {profile && (
          <WorkWeekOccurrenceMatrix days={getWorkWeekDays()} matrix={getWorkWeekMatrix(profile)} />
        )}
      </QueryContent>
    </InspectorSection>
  );
}

export function BranchHolidays({ id }: { id: string }) {
  const { page, setPage } = useInspectorPage('inspectHolidaysPage');
  const today = new Date();
  const date = `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, '0')}-${String(today.getDate()).padStart(2, '0')}`;
  const query = useSeyalFeaturesAttendancePublicHolidaysGetPublicHolidaysEndpoint({
    ...createResourceQueryBuilder('PublicHolidays')
      .startGroup()
      .addResourceCondition('branchId', ConditionalOperator.Equal, id)
      .or()
      .addResourceCondition('branchId', ConditionalOperator.Equal, 'null')
      .endGroup()
      .and()
      .addResourceCondition('date', ConditionalOperator.GreaterThanOrEqual, date)
      .addResourceOrderBy('date')
      .setPage(page)
      .setPageSize(10)
      .build(),
    includeDeleted: false,
  });
  return (
    <QueryContent query={query} empty={query.data?.data?.length === 0}>
      <ul className="divide-y">
        {query.data?.data?.map((holiday) => (
          <li key={holiday.id} className="flex flex-wrap items-center justify-between gap-3 py-3">
            <div>
              <p className="font-medium">{holiday.name}</p>
              <p className="text-xs text-muted-foreground">
                {holiday.date} · {holiday.branchId ? 'Branch holiday' : 'Organization-wide holiday'}
              </p>
            </div>
            <Badge variant="secondary">
              {getEnumLabel('PublicHolidays', 'type', holiday.type ?? '')}
            </Badge>
          </li>
        ))}
      </ul>
      <GridifyPagination
        sticky
        page={page}
        pageSize={10}
        totalCount={query.data?.count ?? 0}
        onPageChange={setPage}
        compact
      />
    </QueryContent>
  );
}

export function BranchNotifications({ id }: { id: string }) {
  const query = useSeyalFeaturesCoreHRBranchesOverridesGetBranchOverridesEndpoint(id);
  const events = getFieldOptions('NotificationTemplates', 'eventType');
  const channels = getFieldOptions('NotificationTemplates', 'channel');
  return (
    <QueryContent query={query}>
      <p className="mb-3 text-xs text-muted-foreground">
        Branch delivery rules apply alongside each employee’s preferences.
      </p>
      <div className="overflow-hidden rounded-lg border">
        <Table className="w-full text-left text-xs">
          <TableHeader className="border-b">
            <TableRow>
              <TableHead className="p-3">Notification</TableHead>
              {channels.map((channel) => (
                <TableHead key={channel.value} className="p-3">
                  {channel.label}
                </TableHead>
              ))}
            </TableRow>
          </TableHeader>
          <TableBody className="divide-y">
            {events.map((event) => (
              <TableRow key={event.value}>
                <TableHead scope="row" className="p-3 font-medium">
                  {event.label}
                </TableHead>
                {channels.map((channel) => {
                  const key = (channel.value.charAt(0).toLowerCase() +
                    channel.value.slice(
                      1,
                    )) as keyof SeyalFeaturesCoreHREmployeesPreferencesChannelPreferenceDto;
                  const enabled = query.data?.overrides?.[event.value]?.[key];
                  return (
                    <TableCell key={channel.value} className="p-3">
                      {enabled === false ? 'Suppressed' : 'Allowed'}
                    </TableCell>
                  );
                })}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </div>
    </QueryContent>
  );
}
