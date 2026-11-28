import type { ReactNode } from 'react';
import type { GridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { Card } from '@/components/ui/card';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { GridifyQueryBuilder } from '@/lib/gridify/GridifyQueryBuilder';
import { ConditionalOperator } from '@/lib/gridify';
import { FormError } from './EarnedFields';

export function listParams(
  url: GridifyUrlParams,
  filters: Record<string, string | null | undefined> = {},
) {
  const builder = new GridifyQueryBuilder().setPage(url.page).setPageSize(url.pageSize);
  for (const [key, value] of Object.entries(filters)) {
    if (value) builder.and(true).addCondition(key, ConditionalOperator.Equal, value);
  }
  return { ...builder.build(), orderBy: url.orderBy || undefined };
}

export function EarnedTable<T extends { id?: string }>({
  query,
  columns,
  url,
  empty,
  onOpen,
  canOpen,
  selection,
}: {
  query: { data?: { data?: T[]; count?: number }; isPending: boolean; error: unknown };
  columns: { label: string; field?: string; render: (row: T) => ReactNode }[];
  url?: GridifyUrlParams;
  empty: string;
  onOpen?: (row: T) => void;
  canOpen?: (row: T) => boolean;
  selection?: { header: ReactNode; render: (row: T) => ReactNode };
}) {
  const rows = query.data?.data ?? [];
  return (
    <Card className="gap-0 py-0">
      <Table>
        <TableHeader>
          <TableRow>
            {selection && <TableHead className="w-10">{selection.header}</TableHead>}
            {columns.map(({ label, field }) => (
              <TableHead key={label}>
                {field && url ? (
                  <SortableTableHead
                    field={field}
                    label={label}
                    sortField={url.getSortDirection(field) ? field : null}
                    sortDirection={url.getSortDirection(field)}
                    onSort={url.toggleSort}
                    className="-ml-2"
                  />
                ) : (
                  label
                )}
              </TableHead>
            ))}
          </TableRow>
        </TableHeader>
        <TableBody>
          {query.isPending || query.error || rows.length === 0 ? (
            <TableRow>
              <TableCell
                colSpan={columns.length + Number(Boolean(selection))}
                className="h-20 text-center whitespace-normal text-muted-foreground"
              >
                {query.error ? (
                  <FormError error={query.error} />
                ) : query.isPending ? (
                  'Loading…'
                ) : (
                  empty
                )}
              </TableCell>
            </TableRow>
          ) : (
            rows.map((row, index) => (
              <TableRow
                key={row.id ?? index}
                onActivate={
                  onOpen && row.id && (canOpen?.(row) ?? true) ? () => onOpen(row) : undefined
                }
              >
                {selection && <TableCell>{selection.render(row)}</TableCell>}
                {columns.map(({ label, render }) => (
                  <TableCell key={label}>{render(row)}</TableCell>
                ))}
              </TableRow>
            ))
          )}
        </TableBody>
      </Table>
      {url && query.data && (
        <GridifyPagination
          page={url.page}
          pageSize={url.pageSize}
          totalCount={query.data.count ?? 0}
          onPageChange={url.setPage}
          onPageSizeChange={url.setPageSize}
        />
      )}
    </Card>
  );
}

export function Facts({ items }: { items: [string, ReactNode][] }) {
  return (
    <dl className="grid gap-x-6 gap-y-4 sm:grid-cols-2 lg:grid-cols-3">
      {items.map(([label, value]) => (
        <div key={label} className="min-w-0">
          <dt className="text-xs text-muted-foreground">{label}</dt>
          <dd className="text-sm font-medium wrap-break-word">{value ?? '-'}</dd>
        </div>
      ))}
    </dl>
  );
}
