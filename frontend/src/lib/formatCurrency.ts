export function formatCurrency(amount?: number | null, currency?: string): string {
  if (amount == null || !currency) return '-';
  try {
    return new Intl.NumberFormat(undefined, { style: 'currency', currency }).format(amount);
  } catch {
    return '-';
  }
}
