import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type { SeyalFeaturesPayrollPaySchedulesPayScheduleResponse as Schedule } from '@/api/models';
import {
  getSeyalFeaturesPayrollPaySchedulesGetPaySchedulesEndpointQueryKey as listKey,
  seyalFeaturesPayrollPaySchedulesGetPayScheduleEndpoint as getSchedule,
  seyalFeaturesPayrollPaySchedulesDeletePayScheduleEndpoint as deleteSchedule,
  seyalFeaturesPayrollPaySchedulesRestorePayScheduleEndpoint as restoreSchedule,
  useSeyalFeaturesPayrollPaySchedulesGetPaySchedulesEndpoint as useSchedules,
} from '@/api/endpoints/pay-schedules/pay-schedules';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { FilterBar, FilterSelect, IncludeDeletedToggle } from '@/components/common/filters';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { TableActionButton } from '@/components/common/TableActionButton';
import { EarnedTable } from '@/components/leaves/earned/EarnedTable';
import { Pencil, Plus, RotateCcw, Trash2 } from '@/components/ui/icons';
import { toast } from '@/components/ui/toast';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { usePermissions } from '@/hooks/usePermissions';
import { getErrorMessage } from '@/lib/errorUtils';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';
import { getEnumLabel, getFieldOptions } from '@/schema';
import { PayScheduleDialog } from './PayScheduleDialog';

export function PaySchedulesPage() {
  const url = useGridifyUrlParams({ defaultOrderBy: 'payScheduleType asc' });
  const { check } = usePermissions();
  const allowed = check('payroll.manage', { global: true }).allowed;
  const client = useQueryClient();
  const [editor, setEditor] = useState<Schedule | 'create' | null>(null);
  const [viewing, setViewing] = useState<Schedule | null>(null);
  const [target, setTarget] = useState<Schedule | null>(null);
  const [loading, setLoading] = useState<string | null>(null);
  const includeDeleted = url.getParam('deleted') === 'true';
  const type = url.getParam('scheduleType');
  const builder = createResourceQueryBuilder('PaySchedules');
  if (type) builder.addResourceCondition('payScheduleType', ConditionalOperator.Equal, type);
  const query = useSchedules({
    includeDeleted,
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy,
    filter: builder.build().filter,
  });
  const refresh = () => client.invalidateQueries({ queryKey: listKey() });
  const edit = async (row: Schedule) => {
    if (!row.id || loading) return;
    setLoading(row.id);
    try {
      const result = await getSchedule(row.id);
      if (!result.concurrencyToken) throw new Error('Schedule version is unavailable.');
      setEditor(result);
    } catch (error) {
      toast.add({
        title: 'Could not load schedule',
        description: getErrorMessage(error, 'Please try again.'),
        type: 'error',
      });
    } finally {
      setLoading(null);
    }
  };
  const remove = async () => {
    if (!target?.id || !target.concurrencyToken) return false;
    try {
      await deleteSchedule(target.id, { headers: { 'If-Match': target.concurrencyToken } });
      await refresh();
      toast.add({ title: 'Pay schedule deleted', type: 'success' });
      return true;
    } catch (error) {
      await refresh();
      toast.add({
        title: 'Could not delete schedule',
        description: getErrorMessage(error, 'Please try again.'),
        type: 'error',
      });
      return false;
    }
  };
  const restore = async (row: Schedule) => {
    if (!row.id || !row.concurrencyToken || loading) return;
    setLoading(row.id);
    try {
      await restoreSchedule(row.id, { headers: { 'If-Match': row.concurrencyToken } });
      await refresh();
      toast.add({ title: 'Pay schedule restored', type: 'success' });
    } catch (error) {
      await refresh();
      toast.add({
        title: 'Could not restore schedule',
        description: getErrorMessage(error, 'Please try again.'),
        type: 'error',
      });
    } finally {
      setLoading(null);
    }
  };
  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Pay Schedules"
        actions={
          allowed ? (
            <PageHeaderButton
              permission="payroll.manage"
              target={{ global: true }}
              onClick={() => setEditor('create')}
            >
              <Plus />
              Add schedule
            </PageHeaderButton>
          ) : undefined
        }
      />
      <FilterBar
        actions={
          <IncludeDeletedToggle
            id="pay-schedules-deleted"
            checked={includeDeleted}
            onCheckedChange={(checked) => url.setParam('deleted', checked || null)}
          />
        }
      >
        <FilterSelect
          value={type || 'all'}
          onValueChange={(value) => url.setParam('scheduleType', value)}
          options={[
            { value: 'all', label: 'All schedules' },
            ...getFieldOptions('PaySchedules', 'payScheduleType'),
          ]}
          placeholder="Schedule type"
        />
      </FilterBar>
      <EarnedTable
        query={query}
        url={url}
        empty="No pay schedules found."
        onOpen={(row) => setViewing(row)}
        columns={[
          {
            label: 'Schedule',
            field: 'payScheduleType',
            render: (row) => (
              <>
                {getEnumLabel('PaySchedules', 'payScheduleType', row.payScheduleType ?? '')}
                {row.deletedAt && <span className="ml-2 text-muted-foreground">(Deleted)</span>}
              </>
            ),
          },
          {
            label: 'Pay day',
            field: 'payDay',
            render: (row) => getEnumLabel('PaySchedules', 'payDay', row.payDay ?? ''),
          },
          {
            label: 'Working days',
            field: 'workingDaysCalculationType',
            render: (row) =>
              getEnumLabel(
                'PaySchedules',
                'workingDaysCalculationType',
                row.workingDaysCalculationType ?? '',
              ),
          },
          {
            label: 'Mid-month joining',
            field: 'midMonthJoinBehavior',
            render: (row) =>
              getEnumLabel('PaySchedules', 'midMonthJoinBehavior', row.midMonthJoinBehavior ?? ''),
          },
          ...(allowed
            ? [
                {
                  label: 'Actions',
                  render: (row: Schedule) => (
                    <div className="flex justify-end gap-1">
                      {row.deletedAt ? (
                        <TableActionButton
                          label="Restore schedule"
                          tone="success"
                          disabled={!row.id || !row.concurrencyToken || !!loading}
                          onClick={() => void restore(row)}
                        >
                          <RotateCcw />
                        </TableActionButton>
                      ) : (
                        <>
                          <TableActionButton
                            label="Edit schedule"
                            disabled={!row.id || !!loading}
                            onClick={() => void edit(row)}
                          >
                            <Pencil />
                          </TableActionButton>
                          <TableActionButton
                            label="Delete schedule"
                            tone="destructive"
                            disabled={!row.id || !row.concurrencyToken || !!loading}
                            onClick={() => setTarget(row)}
                          >
                            <Trash2 />
                          </TableActionButton>
                        </>
                      )}
                    </div>
                  ),
                },
              ]
            : []),
        ]}
      />
      <ConfirmDialog
        open={!!target}
        onOpenChange={(open) => !open && setTarget(null)}
        title="Delete pay schedule?"
        description="Delete this pay schedule?"
        confirmLabel="Delete"
        onConfirm={remove}
      />
      {editor && (
        <PayScheduleDialog
          record={editor === 'create' ? undefined : editor}
          onClose={() => setEditor(null)}
          refresh={refresh}
        />
      )}
      {viewing && (
        <PayScheduleDialog
          record={viewing}
          readOnly
          onClose={() => setViewing(null)}
          refresh={refresh}
        />
      )}
    </div>
  );
}
