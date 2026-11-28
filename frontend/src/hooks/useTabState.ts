import { useEffect } from 'react';
import { useLocation, useSearchParams } from 'react-router-dom';
import { useAppStore } from '@/store';
import { resolveTab } from '@/lib/tabState';

interface TabStateOptions<T extends string> {
  storageKey: string;
  tabs: readonly T[];
  defaultTab: T;
  param?: string;
  enabled?: boolean;
  /** Context in a deep link, such as an attendance date, takes precedence over a preference. */
  requestedTab?: string | null;
  urlValues?: Partial<Record<T, string>>;
}

export function useTabState<T extends string>({
  storageKey,
  tabs,
  defaultTab,
  param = 'tab',
  enabled = true,
  requestedTab,
  urlValues,
}: TabStateOptions<T>): T {
  const [params, setParams] = useSearchParams();
  const location = useLocation();
  const saved = useAppStore((state) => state.lastTabs[storageKey]);
  const setLastTab = useAppStore((state) => state.setLastTab);
  const raw = params.get(param);
  const requested = tabs.find((tab) => (urlValues?.[tab] ?? tab) === raw);
  const tab = enabled ? resolveTab(tabs, requested ?? requestedTab, saved, defaultTab) : defaultTab;
  const urlValue = urlValues?.[tab] ?? tab;

  useEffect(() => {
    if (!enabled) return;
    if (saved !== tab) setLastTab(storageKey, tab);
    if (raw !== urlValue) {
      setParams(
        (previous) => {
          const next = new URLSearchParams(previous);
          next.set(param, urlValue);
          return next;
        },
        { replace: true, preventScrollReset: true, state: location.state },
      );
    }
  }, [
    enabled,
    saved,
    tab,
    setLastTab,
    storageKey,
    raw,
    urlValue,
    setParams,
    param,
    location.state,
  ]);

  return tab;
}
