import {
  useSeyalFeaturesPayrollPayslipsGetMyPayslipEndpoint as useMyPayslip,
  useSeyalFeaturesPayrollPayslipsGetMyPayslipsEndpoint as useMyPayslips,
} from '@/api/endpoints/payslips/payslips';
import { SeyalDomainEnumsPayslipStatus as Status } from '@/api/models';
import { FilterBar, FilterDateRange, FilterSelect } from '@/components/common/filters';
import { PageHeader } from '@/components/common/PageHeader';
import { EarnedTable, Facts } from '@/components/leaves/earned/EarnedTable';
import { formatSalaryAmount } from '@/components/salaries/SalaryDetails';
import { Sheet, SheetBody, SheetContent, SheetHeader, SheetTitle } from '@/components/ui/sheet';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { getErrorMessage } from '@/lib/errorUtils';
import { ConditionalOperator as Operator, createResourceQueryBuilder } from '@/lib/gridify';
import { getEnumLabel, getFieldOptions } from '@/schema';

const statuses = [
  { value: 'all', label: 'All statuses' },
  ...getFieldOptions('PaySlips', 'status').filter(
    ({ value }) => value === Status.Generated || value === Status.Paid,
  ),
];

export function MyPayslipsPage() {
  const url = useGridifyUrlParams({ defaultOrderBy: 'payPeriodEnd desc, id asc' });
  const status = url.getParam('status');
  const from = url.getParam('from');
  const to = url.getParam('to');
  const id = url.getParam('payslip');
  const builder = createResourceQueryBuilder('PaySlips');
  if (status && status !== 'all')
    builder.and(true).addResourceCondition('status', Operator.Equal, status);
  if (from)
    builder.and(true).addResourceCondition('payPeriodEnd', Operator.GreaterThanOrEqual, from);
  if (to) builder.and(true).addResourceCondition('payPeriodStart', Operator.LessThanOrEqual, to);
  const query = useMyPayslips({
    page: url.page,
    pageSize: url.pageSize,
    orderBy: url.orderBy,
    filter: builder.build().filter,
  });

  return (
    <div className="flex flex-col gap-6">
      <PageHeader title="My Payslips" />
      <FilterBar>
        <FilterSelect
          value={status || 'all'}
          options={statuses}
          aria-label="Payslip status"
          placeholder="All statuses"
          onValueChange={(value) => url.setParam('status', value)}
        />
        <FilterDateRange
          dateFrom={from}
          dateTo={to}
          placeholder="Pay period"
          onChange={(start, end) => url.setParams({ from: start, to: end })}
        />
      </FilterBar>
      <EarnedTable
        query={query}
        url={url}
        empty="No payslips found."
        onOpen={(row) => url.setParam('payslip', row.id, false)}
        columns={[
          {
            label: 'Period start',
            field: 'payPeriodStart',
            render: (row) => row.payPeriodStart || '—',
          },
          { label: 'Period end', field: 'payPeriodEnd', render: (row) => row.payPeriodEnd || '—' },
          {
            label: 'Status',
            field: 'status',
            render: (row) => getEnumLabel('PaySlips', 'status', row.status ?? '') || '—',
          },
          {
            label: 'Gross pay',
            field: 'grossPay',
            render: (row) => formatSalaryAmount(row.grossPay, row.currency),
          },
          {
            label: 'Deductions',
            field: 'totalDeductions',
            render: (row) => formatSalaryAmount(row.totalDeductions, row.currency),
          },
          {
            label: 'Net pay',
            field: 'netPay',
            render: (row) => formatSalaryAmount(row.netPay, row.currency),
          },
        ]}
      />
      {id && (
        <MyPayslipSheet key={id} id={id} onClose={() => url.setParam('payslip', null, false)} />
      )}
    </div>
  );
}

function MyPayslipSheet({ id, onClose }: { id: string; onClose: () => void }) {
  const query = useMyPayslip(id, { query: { retry: false } });
  const slip = query.data;

  return (
    <Sheet
      open
      onOpenChange={(open) => {
        if (!open) onClose();
      }}
    >
      <SheetContent aria-describedby={undefined}>
        <SheetHeader>
          <SheetTitle>Payslip details</SheetTitle>
        </SheetHeader>
        <SheetBody className="space-y-6">
          {query.isPending ? (
            <p className="text-sm text-muted-foreground">Loading payslip…</p>
          ) : query.isError ? (
            <p role="alert" className="text-sm text-destructive">
              {getErrorMessage(query.error, 'Could not load payslip.')}
            </p>
          ) : (
            slip && (
              <>
                <Facts
                  items={[
                    ['Period start', slip.payPeriodStart],
                    ['Period end', slip.payPeriodEnd],
                    ['Status', getEnumLabel('PaySlips', 'status', slip.status ?? '') || '—'],
                    ['Gross pay', formatSalaryAmount(slip.grossPay, slip.currency)],
                    ['Deductions', formatSalaryAmount(slip.totalDeductions, slip.currency)],
                    ['Net pay', formatSalaryAmount(slip.netPay, slip.currency)],
                    ['Branch', slip.branchName],
                    ['Department', slip.departmentName],
                    ['Bank', slip.bankName],
                    ['Loss of pay days', slip.totalLopDays],
                  ]}
                />
                <section className="space-y-3">
                  <h3 className="font-semibold">Earnings and deductions</h3>
                  <EarnedTable
                    query={{
                      isPending: false,
                      error: null,
                      data: { data: slip.lineItems ?? [] },
                    }}
                    empty="No payslip line items."
                    columns={[
                      { label: 'Component', render: (item) => item.componentName || '—' },
                      {
                        label: 'Type',
                        render: (item) =>
                          getEnumLabel(
                            'PayrollAdjustments',
                            'adjustmentType',
                            item.componentType ?? '',
                          ) || '—',
                      },
                      {
                        label: 'Amount',
                        render: (item) => formatSalaryAmount(item.amount, slip.currency),
                      },
                      {
                        label: 'Year to date',
                        render: (item) => formatSalaryAmount(item.ytdAmount, slip.currency),
                      },
                    ]}
                  />
                </section>
              </>
            )
          )}
        </SheetBody>
      </SheetContent>
    </Sheet>
  );
}
