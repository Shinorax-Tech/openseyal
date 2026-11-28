import { useMemo, useCallback } from 'react';
import { useSearchParams } from 'react-router-dom';

const EMPTY_FILTER_KEYS: string[] = [];

export interface UseGridifyUrlParamsOptions {
  /** Default page number (defaults to 1) */
  defaultPage?: number;
  /** Default page size (defaults to 20) */
  defaultPageSize?: number;
  /** Default order by clause (e.g. 'date desc') */
  defaultOrderBy?: string;
  /** Allowed page size increments */
  allowedPageSizes?: number[];
  /** Search param key for search term (defaults to 'search') */
  searchKey?: string;
  /** Additional URL keys owned by this table's filters */
  managedFilterKeys?: string[];
}

export interface GridifyUrlParams {
  page: number;
  pageSize: number;
  orderBy: string;
  sortColumn: string | null;
  sortDirection: 'asc' | 'desc' | null;
  search: string;

  // Actions
  setPage: (page: number) => void;
  setPageSize: (pageSize: number) => void;
  setOrderBy: (orderBy: string | null) => void;
  setSearch: (search: string) => void;
  toggleSort: (column: string, multiSort?: boolean) => void;
  getSortDirection: (column: string) => 'asc' | 'desc' | null;

  setParam: (
    key: string,
    value: string | number | boolean | null | undefined,
    shouldResetPage?: boolean,
  ) => void;
  setParams: (
    updates: Record<string, string | number | boolean | null | undefined>,
    shouldResetPage?: boolean,
  ) => void;
  getParam: (key: string) => string | null;
  resetParams: (keysToKeep?: string[]) => void;

  searchParams: URLSearchParams;
}

/**
 * Standardized hook for synchronizing Gridify query parameters with URL search params.
 * Manages pagination (page, pageSize), multi-column sorting (orderBy), search, and arbitrary filter fields.
 */
export function useGridifyUrlParams(options: UseGridifyUrlParamsOptions = {}): GridifyUrlParams {
  const {
    defaultPage = 1,
    defaultPageSize = 20,
    defaultOrderBy = '',
    allowedPageSizes = [10, 15, 20, 35, 50, 100],
    searchKey = 'search',
    managedFilterKeys = EMPTY_FILTER_KEYS,
  } = options;

  const [searchParams, setSearchParams] = useSearchParams();

  // Parse page
  const page = useMemo(() => {
    const rawPage = parseInt(searchParams.get('page') || '', 10);
    return isNaN(rawPage) || rawPage < 1 ? defaultPage : rawPage;
  }, [searchParams, defaultPage]);

  // Parse pageSize
  const pageSize = useMemo(() => {
    const rawPageSize = parseInt(searchParams.get('pageSize') || '', 10);
    if (!isNaN(rawPageSize) && allowedPageSizes.includes(rawPageSize)) {
      return rawPageSize;
    }
    return defaultPageSize;
  }, [searchParams, allowedPageSizes, defaultPageSize]);

  // Parse orderBy
  const orderBy = useMemo(() => {
    return searchParams.get('orderBy') || defaultOrderBy;
  }, [searchParams, defaultOrderBy]);

  // Parse current active sort column and direction from orderBy (e.g., "employeeName desc")
  const { sortColumn, sortDirection } = useMemo(() => {
    if (!orderBy) {
      return { sortColumn: null, sortDirection: null };
    }
    const firstClause = orderBy.split(',')[0]?.trim() || '';
    const match = firstClause.match(/^(.*?)\s+(asc|desc)$/i);
    return match
      ? { sortColumn: match[1].trim(), sortDirection: match[2].toLowerCase() as 'asc' | 'desc' }
      : { sortColumn: firstClause || null, sortDirection: firstClause ? ('asc' as const) : null };
  }, [orderBy]);

  // Parse search string
  const search = useMemo(() => {
    return searchParams.get(searchKey) || '';
  }, [searchParams, searchKey]);

  // Low-level URL update helper
  const updateUrl = useCallback(
    (updater: (params: URLSearchParams) => void) => {
      setSearchParams(
        (prev) => {
          const next = new URLSearchParams(prev);
          updater(next);
          return next;
        },
        { replace: true },
      );
    },
    [setSearchParams],
  );

  // Set single parameter
  const setParam = useCallback(
    (key: string, value: string | number | boolean | null | undefined, shouldResetPage = true) => {
      updateUrl((params) => {
        if (value === null || value === undefined || value === '' || value === 'all') {
          params.delete(key);
        } else {
          params.set(key, String(value));
        }
        if (shouldResetPage && key !== 'page') {
          params.set('page', '1');
        }
      });
    },
    [updateUrl],
  );

  // Set multiple parameters in a single batch
  const setParams = useCallback(
    (
      updates: Record<string, string | number | boolean | null | undefined>,
      shouldResetPage = true,
    ) => {
      updateUrl((params) => {
        let hasFilterChange = false;
        Object.entries(updates).forEach(([key, value]) => {
          if (value === null || value === undefined || value === '' || value === 'all') {
            params.delete(key);
          } else {
            params.set(key, String(value));
          }
          if (key !== 'page' && key !== 'pageSize') {
            hasFilterChange = true;
          }
        });

        if (shouldResetPage && hasFilterChange && !('page' in updates)) {
          params.set('page', '1');
        }
      });
    },
    [updateUrl],
  );

  // Set page
  const setPage = useCallback(
    (newPage: number) => {
      updateUrl((params) => {
        const val = Math.max(1, newPage);
        params.set('page', val.toString());
      });
    },
    [updateUrl],
  );

  // Set page size
  const setPageSize = useCallback(
    (newPageSize: number) => {
      updateUrl((params) => {
        params.set('pageSize', newPageSize.toString());
        params.set('page', '1');
      });
    },
    [updateUrl],
  );

  // Set orderBy directly
  const setOrderBy = useCallback(
    (newOrderBy: string | null) => {
      updateUrl((params) => {
        if (!newOrderBy) {
          params.delete('orderBy');
        } else {
          params.set('orderBy', newOrderBy);
        }
        params.set('page', '1');
      });
    },
    [updateUrl],
  );

  // Set search
  const setSearch = useCallback(
    (query: string) => {
      setParam(searchKey, query.trim(), true);
    },
    [setParam, searchKey],
  );

  // Toggle sort for a specific column
  const toggleSort = useCallback(
    (column: string, multiSort = false) => {
      updateUrl((params) => {
        const explicitOrder = params.get('orderBy');
        const currentOrder = explicitOrder || defaultOrderBy;
        const clauses = multiSort
          ? currentOrder
              .split(',')
              .map((clause) => clause.trim())
              .filter(Boolean)
          : [];
        const effectiveClauses = currentOrder
          .split(',')
          .map((clause) => clause.trim())
          .filter(Boolean);
        const index = effectiveClauses.findIndex(
          (clause) => clause.match(/^(.*?)\s+(asc|desc)$/i)?.[1].trim() === column,
        );
        const direction =
          index >= 0 ? effectiveClauses[index].match(/\s+(asc|desc)$/i)?.[1].toLowerCase() : null;
        const explicitContainsColumn = explicitOrder
          ?.split(',')
          .some((clause) => clause.match(/^(.*?)\s+(asc|desc)$/i)?.[1].trim() === column);
        const sortDirection =
          direction === 'desc' && !explicitContainsColumn
            ? 'asc'
            : direction === 'asc'
              ? 'desc'
              : 'asc';
        if (multiSort) {
          const multiIndex = clauses.findIndex(
            (clause) => clause.match(/^(.*?)\s+(asc|desc)$/i)?.[1].trim() === column,
          );
          if (
            multiIndex >= 0 &&
            clauses[multiIndex].match(/\s+(asc|desc)$/i)?.[1].toLowerCase() === 'asc'
          )
            clauses[multiIndex] = `${column} desc`;
          else if (multiIndex >= 0) clauses.splice(multiIndex, 1);
          else clauses.push(`${column} asc`);
        } else if (direction === 'desc' && explicitContainsColumn) {
          effectiveClauses.splice(index, 1);
          const remaining = effectiveClauses.join(', ');
          if (remaining && remaining !== defaultOrderBy) params.set('orderBy', remaining);
          else params.delete('orderBy');
        } else {
          params.set('orderBy', `${column} ${sortDirection}`);
        }
        if (multiSort) {
          const nextOrder = clauses.join(', ');
          if (nextOrder && nextOrder !== defaultOrderBy) params.set('orderBy', nextOrder);
          else params.delete('orderBy');
        }
        params.set('page', '1');
      });
    },
    [updateUrl, defaultOrderBy],
  );

  // Get current sort direction for a specific column
  const getSortDirection = useCallback(
    (column: string): 'asc' | 'desc' | null => {
      const clause = orderBy
        .split(',')
        .map((item) => item.trim())
        .find((item) => item.match(/^(.*?)\s+(asc|desc)$/i)?.[1].trim() === column);
      const direction = clause?.match(/\s+(asc|desc)$/i)?.[1].toLowerCase();
      return direction === 'asc' || direction === 'desc' ? direction : null;
    },
    [orderBy],
  );

  // Get any parameter
  const getParam = useCallback(
    (key: string): string | null => {
      return searchParams.get(key);
    },
    [searchParams],
  );

  // Reset parameters
  const resetParams = useCallback(
    (keysToKeep: string[] = ['pageSize']) => {
      updateUrl((params) => {
        const kept = new Map<string, string>();
        keysToKeep.forEach((k) => {
          const val = params.get(k);
          if (val) kept.set(k, val);
        });

        const ownedKeys = new Set(['page', 'pageSize', 'orderBy', searchKey, ...managedFilterKeys]);
        Array.from(params.keys()).forEach((key) => {
          if (ownedKeys.has(key) && !keysToKeep.includes(key)) params.delete(key);
        });

        // Restore kept keys
        kept.forEach((val, k) => {
          params.set(k, val);
        });
        params.set('page', '1');
      });
    },
    [updateUrl, searchKey, managedFilterKeys],
  );

  return {
    page,
    pageSize,
    orderBy,
    sortColumn,
    sortDirection,
    search,
    setPage,
    setPageSize,
    setOrderBy,
    setSearch,
    toggleSort,
    getSortDirection,
    setParam,
    setParams,
    getParam,
    resetParams,
    searchParams,
  };
}
