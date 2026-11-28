import { useState } from 'react';
import { useSeyalFeaturesPayrollPaySchedulesGetPaySchedulesEndpoint as useSchedules } from '@/api/endpoints/pay-schedules/pay-schedules';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { Button } from '@/components/ui/button';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { getEnumLabel } from '@/schema';

export function PayrollSchedulePicker({
  value,
  onChange,
  disabled,
}: {
  value: string | null;
  onChange: (value: string) => void;
  disabled: boolean;
}) {
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const query = useSchedules({
    includeDeleted: false,
    page,
    pageSize,
    orderBy: 'payScheduleType asc',
  });
  return (
    <section className="space-y-2">
      <h3 className="font-semibold">Pay schedule</h3>
      <div className="overflow-x-auto rounded-xl border bg-card">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Schedule</TableHead>
              <TableHead>Pay day</TableHead>
              <TableHead>Working days</TableHead>
              <TableHead>Mid-month joining</TableHead>
              <TableHead>Days included</TableHead>
              <TableHead>
                <span className="sr-only">Select</span>
              </TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {query.isPending || query.isError || !query.data?.data?.length ? (
              <TableRow>
                <TableCell colSpan={6} className="py-5 text-center text-muted-foreground">
                  {query.isPending
                    ? 'Loading schedules…'
                    : query.isError
                      ? 'Could not load schedules.'
                      : 'No pay schedules available.'}
                </TableCell>
              </TableRow>
            ) : (
              query.data.data.map((row) => (
                <TableRow key={row.id}>
                  <TableCell>
                    {getEnumLabel('PaySchedules', 'payScheduleType', row.payScheduleType ?? '')}
                  </TableCell>
                  <TableCell>
                    {getEnumLabel('PaySchedules', 'payDay', row.payDay ?? '')}
                    {row.customPayDay != null ? ` (${row.customPayDay})` : ''}
                  </TableCell>
                  <TableCell>
                    {getEnumLabel(
                      'PaySchedules',
                      'workingDaysCalculationType',
                      row.workingDaysCalculationType ?? '',
                    )}
                    {row.fixedWorkingDays != null ? ` (${row.fixedWorkingDays})` : ''}
                  </TableCell>
                  <TableCell>
                    {getEnumLabel(
                      'PaySchedules',
                      'midMonthJoinBehavior',
                      row.midMonthJoinBehavior ?? '',
                    )}
                    {row.deferralCutoffDay != null ? ` (${row.deferralCutoffDay})` : ''}
                  </TableCell>
                  <TableCell>
                    {[
                      row.includeHolidays ? 'Holidays' : null,
                      row.includeWeekends ? 'Weekends' : null,
                    ]
                      .filter(Boolean)
                      .join(', ') || '-'}
                  </TableCell>
                  <TableCell>
                    <Button
                      variant={value === row.id ? 'default' : 'outline'}
                      size="sm"
                      disabled={disabled || !row.id}
                      aria-pressed={value === row.id}
                      onClick={() => row.id && onChange(row.id)}
                    >
                      {value === row.id ? 'Selected' : 'Select'}
                    </Button>
                  </TableCell>
                </TableRow>
              ))
            )}
          </TableBody>
        </Table>
        {query.data && (
          <GridifyPagination
            page={page}
            pageSize={pageSize}
            totalCount={query.data.count ?? 0}
            onPageChange={setPage}
            onPageSizeChange={(size) => {
              setPageSize(size);
              setPage(1);
            }}
          />
        )}
      </div>
    </section>
  );
}
