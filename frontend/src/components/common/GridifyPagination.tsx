import { Button } from '@/components/ui/button';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { cn } from 'cn';

interface GridifyPaginationProps {
  page: number;
  pageSize: number;
  totalCount: number;
  onPageChange: (page: number) => void;
  onPageSizeChange?: (pageSize: number) => void;
  pageSizeOptions?: number[];
  showPageSize?: boolean;
  showItemCount?: boolean;
  compact?: boolean;
  sticky?: boolean;
  className?: string;
}

export function GridifyPagination({
  page,
  pageSize,
  totalCount,
  onPageChange,
  onPageSizeChange,
  pageSizeOptions = [10, 20, 50, 100],
  showPageSize = Boolean(onPageSizeChange),
  showItemCount = true,
  compact = false,
  sticky = false,
  className,
}: GridifyPaginationProps) {
  const totalPages = Math.max(Math.ceil(totalCount / pageSize), 1);
  const currentPage = Math.min(Math.max(page, 1), totalPages);
  const startItem = totalCount === 0 ? 0 : (currentPage - 1) * pageSize + 1;
  const endItem = Math.min(currentPage * pageSize, totalCount);
  const pages = [...new Set([1, currentPage - 1, currentPage, currentPage + 1, totalPages])].filter(
    (pageNumber) => pageNumber >= 1 && pageNumber <= totalPages,
  );

  return (
    <div
      className={cn(
        'flex flex-wrap items-center justify-between gap-3 border-t border-border px-4 py-3 text-sm',
        compact && 'px-3 py-2',
        sticky && 'sticky bottom-0 z-10 bg-background',
        sticky &&
          (compact
            ? 'pb-[max(0.5rem,env(safe-area-inset-bottom))]'
            : 'pb-[max(0.75rem,env(safe-area-inset-bottom))]'),
        className,
      )}
    >
      <div className="flex flex-wrap items-center gap-x-4 gap-y-2 text-muted-foreground">
        {showItemCount && (
          <span>
            Showing{' '}
            <span className="font-medium text-foreground">
              {startItem}-{endItem}
            </span>{' '}
            of <span className="font-medium text-foreground">{totalCount}</span> items
          </span>
        )}
        {showPageSize && onPageSizeChange && (
          <label className="flex items-center gap-2">
            <span className="whitespace-nowrap">Rows per page</span>
            <Select
              value={String(pageSize)}
              onValueChange={(value) => {
                if (value) onPageSizeChange(Number(value));
              }}
            >
              <SelectTrigger className="h-8 w-[4.5rem]" aria-label="Rows per page">
                <SelectValue>{pageSize}</SelectValue>
              </SelectTrigger>
              <SelectContent>
                {pageSizeOptions.map((option) => (
                  <SelectItem key={option} value={String(option)}>
                    {option}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </label>
        )}
      </div>

      <nav aria-label="Pagination" className="ml-auto flex items-center gap-1">
        <Button
          variant="outline"
          size="sm"
          disabled={currentPage <= 1}
          onClick={() => onPageChange(currentPage - 1)}
          className="h-8 px-3"
        >
          Previous
        </Button>
        {pages.map((pageNumber, index) => {
          const previous = pages[index - 1];
          return (
            <span key={pageNumber} className="flex items-center gap-1">
              {previous !== undefined && pageNumber - previous > 1 && (
                <span aria-hidden="true" className="px-1 text-muted-foreground">
                  …
                </span>
              )}
              <Button
                variant={pageNumber === currentPage ? 'default' : 'outline'}
                size="icon"
                aria-current={pageNumber === currentPage ? 'page' : undefined}
                aria-label={`Page ${pageNumber}`}
                onClick={() => onPageChange(pageNumber)}
                className="size-8 rounded-full"
              >
                {pageNumber}
              </Button>
            </span>
          );
        })}
        <Button
          variant="outline"
          size="sm"
          disabled={currentPage >= totalPages}
          onClick={() => onPageChange(currentPage + 1)}
          className="h-8 px-3"
        >
          Next
        </Button>
      </nav>
    </div>
  );
}
