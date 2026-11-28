import {
  SeyalDomainEnumsComponentValueType as ValueType,
  type SeyalFeaturesPayrollSalariesSalaryResponse as Salary,
} from '@/api/models';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { getEnumLabel } from '@/schema';

export function formatSalaryAmount(value?: number, currency?: string | null) {
  if (value == null) return '-';
  return currency && currency !== 'XXX'
    ? new Intl.NumberFormat(undefined, { style: 'currency', currency }).format(value)
    : value.toLocaleString();
}

export function SalaryDetails({
  salary,
  showEmployee = true,
}: {
  salary: Salary;
  showEmployee?: boolean;
}) {
  const facts = [
    ...(showEmployee
      ? [
          { label: 'Employee', value: salary.employeeName || '-' },
          { label: 'Employee code', value: salary.employeeCode || '-' },
          { label: 'Branch', value: salary.branchName || '-' },
          { label: 'Department', value: salary.departmentName || '-' },
        ]
      : []),
    { label: 'Annual CTC', value: formatSalaryAmount(salary.annualCtc, salary.currency) },
    { label: 'Effective from', value: salary.effectiveFrom || '-' },
    { label: 'Effective to', value: salary.effectiveTo || '-' },
  ];
  return (
    <div className="space-y-6">
      <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {facts.map(({ label, value }) => (
          <div key={label}>
            <dt className="text-sm text-muted-foreground">{label}</dt>
            <dd className="font-medium">{value}</dd>
          </div>
        ))}
      </dl>
      <section className="space-y-3">
        <h3 className="font-semibold">Earnings</h3>
        <div className="overflow-x-auto rounded-xl border">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Component</TableHead>
                <TableHead>Calculation</TableHead>
                <TableHead className="text-right">Value</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {!salary.earnings?.length ? (
                <TableRow>
                  <TableCell colSpan={3} className="py-6 text-center text-muted-foreground">
                    No earnings found.
                  </TableCell>
                </TableRow>
              ) : (
                salary.earnings.map((item, index) => (
                  <TableRow key={`${item.earningComponentId}-${index}`}>
                    <TableCell>
                      {item.earningComponentName || '-'}
                      {item.deletedAt && (
                        <span className="ml-2 text-muted-foreground">(Deleted)</span>
                      )}
                    </TableCell>
                    <TableCell>
                      {getEnumLabel('EarningComponents', 'valueType', item.calculationType ?? '')}
                    </TableCell>
                    <TableCell className="text-right">
                      {item.value == null
                        ? '-'
                        : item.calculationType === ValueType.Percentage
                          ? `${item.value}%`
                          : formatSalaryAmount(item.value, salary.currency)}
                    </TableCell>
                  </TableRow>
                ))
              )}
            </TableBody>
          </Table>
        </div>
      </section>
      <section className="space-y-3">
        <h3 className="font-semibold">Deductions</h3>
        <div className="overflow-x-auto rounded-xl border">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Component</TableHead>
                <TableHead className="text-right">Value</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {!salary.deductions?.length ? (
                <TableRow>
                  <TableCell colSpan={2} className="py-6 text-center text-muted-foreground">
                    No deductions found.
                  </TableCell>
                </TableRow>
              ) : (
                salary.deductions.map((item, index) => (
                  <TableRow key={`${item.deductionComponentId}-${index}`}>
                    <TableCell>
                      {item.deductionComponentName || '-'}
                      {item.deletedAt && (
                        <span className="ml-2 text-muted-foreground">(Deleted)</span>
                      )}
                    </TableCell>
                    <TableCell className="text-right">
                      {formatSalaryAmount(item.value, salary.currency)}
                    </TableCell>
                  </TableRow>
                ))
              )}
            </TableBody>
          </Table>
        </div>
      </section>
    </div>
  );
}
