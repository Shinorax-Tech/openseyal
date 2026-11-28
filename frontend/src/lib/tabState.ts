/** Only available tabs can be selected, including restored preferences. */
export function resolveTab<T extends string>(
  tabs: readonly T[],
  requested: string | null | undefined,
  saved: string | undefined,
  defaultTab: T,
): T {
  return tabs.find((tab) => tab === requested) ?? tabs.find((tab) => tab === saved) ?? defaultTab;
}
