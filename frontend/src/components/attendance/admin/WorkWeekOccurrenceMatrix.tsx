import {
  Table,
  TableHeader,
  TableBody,
  TableRow,
  TableHead,
  TableCell,
} from '@/components/ui/table';
import { Checkbox } from '@/components/ui/checkbox';
import { getFieldLabel } from '@/schema';

interface WorkWeekOccurrenceMatrixProps {
  days: string[];
  matrix: Record<string, number[]>;
  onToggle?: (day: string, occurrence: number) => void;
}

export function WorkWeekOccurrenceMatrix({
  days,
  matrix,
  onToggle,
}: WorkWeekOccurrenceMatrixProps) {
  return (
    <div className="overflow-hidden rounded-xl border border-border bg-card">
      <Table className="w-full min-w-[680px] text-left text-xs">
        <TableHeader className="border-b border-border text-muted-foreground">
          <TableRow>
            <TableHead className="w-36 p-3 font-semibold">Day of Week</TableHead>
            {[1, 2, 3, 4, 5].map((occurrence) => (
              <TableHead key={occurrence} className="p-3 text-center font-semibold">
                {occurrence}{' '}
                {occurrence === 1 ? 'st' : occurrence === 2 ? 'nd' : occurrence === 3 ? 'rd' : 'th'}{' '}
                Week
              </TableHead>
            ))}
            <TableHead className="p-3 text-right font-semibold">Summary</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody className="divide-y divide-border">
          {days.map((day) => {
            const occurrences = matrix[day] || [];
            const summary =
              occurrences.length === 5
                ? 'All working'
                : occurrences.length === 0
                  ? 'Full off day'
                  : `Weeks ${occurrences.join(', ')}`;

            return (
              <TableRow key={day}>
                <TableCell className="p-3 font-medium text-foreground">
                  {getFieldLabel('WorkWeekProfiles', day as never)}
                </TableCell>
                {[1, 2, 3, 4, 5].map((occurrence) => (
                  <TableCell key={occurrence} className="p-3 text-center">
                    <Checkbox
                      checked={occurrences.includes(occurrence)}
                      disabled={!onToggle}
                      onCheckedChange={() => onToggle?.(day, occurrence)}
                    />
                  </TableCell>
                ))}
                <TableCell className="p-3 text-right text-muted-foreground">{summary}</TableCell>
              </TableRow>
            );
          })}
        </TableBody>
      </Table>
    </div>
  );
}
