import { useEffect, useMemo, useState, type SetStateAction } from 'react';

interface SelectableRow {
  id?: string | null;
}

/** Keep selection on the current page and derive batch records from current server data. */
export function usePageSelection<T extends SelectableRow>(
  rows: T[],
  isSelectable: (row: T) => boolean,
  scopeKey: string,
) {
  const [selection, setSelection] = useState({ scopeKey, ids: new Set<string>() });
  const eligibleRows = useMemo(
    () => rows.filter((row) => row.id && isSelectable(row)),
    [rows, isSelectable],
  );
  const eligibleIds = useMemo(() => new Set(eligibleRows.map((row) => row.id!)), [eligibleRows]);
  const validIds =
    selection.scopeKey === scopeKey ? [...selection.ids].filter((id) => eligibleIds.has(id)) : [];
  const selectedIds =
    selection.scopeKey === scopeKey && validIds.length === selection.ids.size
      ? selection.ids
      : new Set(validIds);

  useEffect(() => {
    setSelection((current) => {
      const ids = new Set(
        current.scopeKey === scopeKey ? [...current.ids].filter((id) => eligibleIds.has(id)) : [],
      );
      return current.scopeKey === scopeKey && ids.size === current.ids.size
        ? current
        : { scopeKey, ids };
    });
  }, [eligibleIds, scopeKey]);

  const setSelectedIds = (update: SetStateAction<Set<string>>) => {
    setSelection((current) => {
      if (current.scopeKey !== scopeKey) return current;
      const previous = new Set([...current.ids].filter((id) => eligibleIds.has(id)));
      const next = typeof update === 'function' ? update(previous) : update;
      return { scopeKey, ids: new Set([...next].filter((id) => eligibleIds.has(id))) };
    });
  };
  const toggleRow = (id: string, checked?: boolean) => {
    if (!eligibleIds.has(id)) return;
    setSelectedIds((current) => {
      const next = new Set(current);
      if (checked ?? !next.has(id)) next.add(id);
      else next.delete(id);
      return next;
    });
  };

  return {
    selectedIds,
    setSelectedIds,
    selectedRows: eligibleRows.filter((row) => selectedIds.has(row.id!)),
    allSelected: eligibleRows.length > 0 && selectedIds.size === eligibleRows.length,
    someSelected: selectedIds.size > 0 && selectedIds.size < eligibleRows.length,
    hasEligibleRows: eligibleRows.length > 0,
    toggleRow,
    selectPage: (checked: boolean) => setSelectedIds(checked ? eligibleIds : new Set()),
    clearSelection: () => setSelectedIds(new Set()),
  };
}
