import type { SeyalDomainEntitiesOnboardingOfferSalarySnapshot as Snapshot } from '@/api/models';
import {
  Table,
  TableHeader,
  TableRow,
  TableHead,
  TableBody,
  TableCell,
} from '@/components/ui/table';
export function SalaryBreakdown({ value, annualCtc }: { value?: Snapshot; annualCtc?: number }) {
  const amount = (n?: number | null) =>
    n?.toLocaleString(undefined, { maximumFractionDigits: 2 }) ?? '-';
  return (
    <div className="space-y-3">
      <div className="flex flex-wrap gap-6">
        <p>Annual CTC: {amount(value?.annualCtc ?? annualCtc)}</p>
        {value?.monthlyGross != null && <p>Monthly gross: {amount(value.monthlyGross)}</p>}
      </div>
      {value?.lines?.length ? (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Component</TableHead>
              <TableHead>Monthly</TableHead>
              <TableHead>Annual</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {value?.lines?.map((line, i) => (
              <TableRow key={i}>
                <TableCell>{line.name}</TableCell>
                <TableCell>{amount(line.monthly)}</TableCell>
                <TableCell>{amount(line.annual)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      ) : (
        <p className="text-sm text-muted-foreground">No salary breakdown specified.</p>
      )}
      {value?.lines?.some((line) => line.category === 'Deduction') && (
        <p className="text-xs text-muted-foreground">Deductions are estimates.</p>
      )}
    </div>
  );
}
