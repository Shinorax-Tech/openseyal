import type { ReactNode } from 'react';
import { ArrowDown, ArrowUp, ArrowUpDown } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';

interface SortableTableHeadProps {
  field: string;
  label: ReactNode;
  sortField: string | null;
  sortDirection: 'asc' | 'desc' | null;
  onSort: (field: string, multiSort?: boolean) => void;
  className?: string;
}

export function SortableTableHead({
  field,
  label,
  sortField,
  sortDirection,
  onSort,
  className,
}: SortableTableHeadProps) {
  const active = sortField === field;
  const Icon = !active ? ArrowUpDown : sortDirection === 'asc' ? ArrowUp : ArrowDown;
  return (
    <Button
      type="button"
      variant="ghost"
      size="sm"
      className={className}
      onClick={(event) => onSort(field, event.shiftKey)}
    >
      {label}
      <Icon className={`ml-1 size-3.5 ${active ? 'text-primary' : 'text-muted-foreground'}`} />
    </Button>
  );
}
