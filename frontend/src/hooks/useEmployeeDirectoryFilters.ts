import { useMemo, useCallback } from 'react';
import { useSearchParams } from 'react-router-dom';
import { createResourceQueryBuilder, ConditionalOperator } from '../lib/gridify';
import { getFieldOptions, getField, getSchema, type ResourceFieldName } from '../schema';

function isEmployeeField(value: string): value is ResourceFieldName<'Employees'> {
  return Object.hasOwn(getSchema('Employees')?.fields ?? {}, value);
}

export interface EmployeeDirectoryFilters {
  q: string;
  status: string; // 'Active' | 'Inactive' | 'Separated' | 'all'
  departmentId: string | null;
  designationId: string | null;
  branchId: string | null;
  shiftId: string | null;
  joinedAfter: string | null;
  joinedBefore: string | null;
  sortField: ResourceFieldName<'Employees'> | null;
  sortDirection: 'asc' | 'desc' | null;
  page: number;
  pageSize: number;
}

export interface GridifyQueryParams {
  filter?: string;
  orderBy?: string;
  page: number;
  pageSize: number;
}

export function useEmployeeDirectoryFilters() {
  const [searchParams, setSearchParams] = useSearchParams();

  // Valid status options from schema.json
  const validStatusOptions = useMemo(() => {
    return getFieldOptions('Employees', 'status').map((opt) => opt.value);
  }, []);

  // Parse parameters from URL
  const filters: EmployeeDirectoryFilters = useMemo(() => {
    const rawQ = searchParams.get('search') || searchParams.get('q') || '';
    const rawStatus = searchParams.get('status');
    const rawDept = searchParams.get('dept');
    const rawDesig = searchParams.get('desig');
    const rawBranch = searchParams.get('branch');
    const rawShift = searchParams.get('shift');
    const rawJoinedAfter = searchParams.get('joinedAfter');
    const rawJoinedBefore = searchParams.get('joinedBefore');
    const rawSort = searchParams.get('orderBy') || searchParams.get('sort');
    const rawPage = parseInt(searchParams.get('page') || '1', 10);
    const rawPageSize = parseInt(searchParams.get('pageSize') || '20', 10);

    // Validate status: if omitted, defaults to 'Active'. 'all' is accepted to clear status filter.
    let status = 'Active';
    if (rawStatus === 'all') {
      status = 'all';
    } else if (rawStatus && validStatusOptions.includes(rawStatus)) {
      status = rawStatus;
    }

    // Validate sort format: "<field>:<direction>" or "<field> <direction>"
    let sortField: ResourceFieldName<'Employees'> | null = null;
    let sortDirection: 'asc' | 'desc' | null = null;
    if (rawSort) {
      const firstClause = rawSort.split(',')[0].trim();
      const parts = firstClause.includes(':') ? firstClause.split(':') : firstClause.split(/\s+/);
      if (parts.length === 2) {
        const fieldCandidate = parts[0].trim();
        const dirCandidate = parts[1].trim().toLowerCase();
        const schemaField = isEmployeeField(fieldCandidate)
          ? getField('Employees', fieldCandidate)
          : undefined;
        if (
          isEmployeeField(fieldCandidate) &&
          schemaField &&
          schemaField.sortable !== false &&
          (dirCandidate === 'asc' || dirCandidate === 'desc')
        ) {
          sortField = fieldCandidate;
          sortDirection = dirCandidate;
        }
      }
    }

    // Validate page & pageSize
    const page = isNaN(rawPage) || rawPage < 1 ? 1 : rawPage;
    const allowedPageSizes = [10, 20, 50, 100];
    const pageSize = allowedPageSizes.includes(rawPageSize) ? rawPageSize : 20;

    return {
      q: rawQ,
      status,
      departmentId: rawDept || null,
      designationId: rawDesig || null,
      branchId: rawBranch || null,
      shiftId: rawShift || null,
      joinedAfter: rawJoinedAfter || null,
      joinedBefore: rawJoinedBefore || null,
      sortField,
      sortDirection,
      page,
      pageSize,
    };
  }, [searchParams, validStatusOptions]);

  // Active filter count (excluding default page, pageSize, and default 'Active' status)
  const activeFilterCount = useMemo(() => {
    let count = 0;
    if (filters.q.trim()) count++;
    if (filters.status !== 'Active') count++;
    if (filters.departmentId) count++;
    if (filters.designationId) count++;
    if (filters.branchId) count++;
    if (filters.shiftId) count++;
    if (filters.joinedAfter || filters.joinedBefore) count++;
    return count;
  }, [filters]);

  // Construct Gridify Query Builder
  const gridifyQuery: GridifyQueryParams = useMemo(() => {
    const builder = createResourceQueryBuilder('Employees');
    builder.setPage(filters.page);
    builder.setPageSize(filters.pageSize);

    let hasCondition = false;

    // 1. Free-text search (q): searches firstName, lastName, email, employeeCode
    if (filters.q.trim()) {
      const term = filters.q.trim();
      builder
        .startGroup()
        .startGroup()
        .addResourceCondition('firstName', ConditionalOperator.Contains, term, false)
        .or()
        .addResourceCondition('lastName', ConditionalOperator.Contains, term, false)
        .endGroup()
        .or()
        .startGroup()
        .addResourceCondition('email', ConditionalOperator.Contains, term, false)
        .or()
        .addResourceCondition('employeeCode', ConditionalOperator.Contains, term, false)
        .endGroup()
        .endGroup();
      hasCondition = true;
    }

    // 2. Status filter
    if (filters.status && filters.status !== 'all') {
      if (hasCondition) builder.and();
      builder.addResourceCondition('status', ConditionalOperator.Equal, filters.status);
      hasCondition = true;
    }

    // 3. Department
    if (filters.departmentId) {
      if (hasCondition) builder.and();
      builder.addResourceCondition('departmentId', ConditionalOperator.Equal, filters.departmentId);
      hasCondition = true;
    }

    // 4. Designation
    if (filters.designationId) {
      if (hasCondition) builder.and();
      builder.addResourceCondition(
        'designationId',
        ConditionalOperator.Equal,
        filters.designationId,
      );
      hasCondition = true;
    }

    // 5. Branch
    if (filters.branchId) {
      if (hasCondition) builder.and();
      builder.addResourceCondition('branchId', ConditionalOperator.Equal, filters.branchId);
      hasCondition = true;
    }

    // 6. Shift
    if (filters.shiftId) {
      if (hasCondition) builder.and();
      builder.addResourceCondition('shiftId', ConditionalOperator.Equal, filters.shiftId);
      hasCondition = true;
    }

    // 7. Joined Date Range
    if (filters.joinedAfter) {
      if (hasCondition) builder.and();
      builder.addResourceCondition(
        'joinedAt',
        ConditionalOperator.GreaterThanOrEqual,
        filters.joinedAfter,
      );
      hasCondition = true;
    }

    if (filters.joinedBefore) {
      if (hasCondition) builder.and();
      builder.addResourceCondition(
        'joinedAt',
        ConditionalOperator.LessThanOrEqual,
        filters.joinedBefore,
      );
      hasCondition = true;
    }

    // 8. Sorting
    if (filters.sortField && filters.sortDirection) {
      builder.addResourceOrderBy(filters.sortField, filters.sortDirection === 'desc');
    }

    return builder.build();
  }, [filters]);

  // Parameter update helper
  const updateParams = useCallback(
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

  // Setters
  const setSearch = useCallback(
    (q: string) => {
      updateParams((params) => {
        if (q.trim()) {
          params.set('search', q.trim());
        } else {
          params.delete('search');
        }
        params.delete('q');
        params.set('page', '1');
      });
    },
    [updateParams],
  );

  const setStatus = useCallback(
    (status: string) => {
      updateParams((params) => {
        if (status === 'Active') {
          params.delete('status');
        } else {
          params.set('status', status);
        }
        params.set('page', '1');
      });
    },
    [updateParams],
  );

  const setDepartment = useCallback(
    (deptId: string | null) => {
      updateParams((params) => {
        if (deptId && deptId !== 'all') {
          params.set('dept', deptId);
        } else {
          params.delete('dept');
        }
        params.set('page', '1');
      });
    },
    [updateParams],
  );

  const setDesignation = useCallback(
    (desigId: string | null) => {
      updateParams((params) => {
        if (desigId && desigId !== 'all') {
          params.set('desig', desigId);
        } else {
          params.delete('desig');
        }
        params.set('page', '1');
      });
    },
    [updateParams],
  );

  const setBranch = useCallback(
    (branchId: string | null) => {
      updateParams((params) => {
        if (branchId && branchId !== 'all') {
          params.set('branch', branchId);
        } else {
          params.delete('branch');
        }
        params.set('page', '1');
      });
    },
    [updateParams],
  );

  const setShift = useCallback(
    (shiftId: string | null) => {
      updateParams((params) => {
        if (shiftId && shiftId !== 'all') {
          params.set('shift', shiftId);
        } else {
          params.delete('shift');
        }
        params.set('page', '1');
      });
    },
    [updateParams],
  );

  const setDateRange = useCallback(
    (joinedAfter?: string | null, joinedBefore?: string | null) => {
      updateParams((params) => {
        if (joinedAfter) {
          params.set('joinedAfter', joinedAfter);
        } else {
          params.delete('joinedAfter');
        }
        if (joinedBefore) {
          params.set('joinedBefore', joinedBefore);
        } else {
          params.delete('joinedBefore');
        }
        params.set('page', '1');
      });
    },
    [updateParams],
  );

  const setSort = useCallback(
    (field: string, direction?: 'asc' | 'desc') => {
      updateParams((params) => {
        if (direction) {
          params.set('orderBy', `${field} ${direction}`);
        } else {
          params.delete('orderBy');
        }
        params.delete('sort');
      });
    },
    [updateParams],
  );

  const toggleSort = useCallback(
    (field: string) => {
      updateParams((params) => {
        if (filters.sortField !== field) {
          params.set('orderBy', `${field} asc`);
        } else if (filters.sortDirection === 'asc') {
          params.set('orderBy', `${field} desc`);
        } else {
          params.delete('orderBy');
        }
        params.delete('sort');
      });
    },
    [updateParams, filters.sortField, filters.sortDirection],
  );

  const setPage = useCallback(
    (page: number) => {
      updateParams((params) => {
        params.set('page', Math.max(1, page).toString());
      });
    },
    [updateParams],
  );

  const setPageSize = useCallback(
    (pageSize: number) => {
      updateParams((params) => {
        params.set('pageSize', pageSize.toString());
        params.set('page', '1');
      });
    },
    [updateParams],
  );

  const resetFilters = useCallback(() => {
    updateParams((params) => {
      params.delete('search');
      params.delete('q');
      params.delete('status');
      params.delete('dept');
      params.delete('desig');
      params.delete('branch');
      params.delete('shift');
      params.delete('joinedAfter');
      params.delete('joinedBefore');
      params.delete('sort');
      params.delete('orderBy');
      params.set('page', '1');
    });
  }, [updateParams]);

  return {
    filters,
    activeFilterCount,
    gridifyQuery,
    setSearch,
    setStatus,
    setDepartment,
    setDesignation,
    setBranch,
    setShift,
    setDateRange,
    setSort,
    toggleSort,
    setPage,
    setPageSize,
    resetFilters,
  };
}
