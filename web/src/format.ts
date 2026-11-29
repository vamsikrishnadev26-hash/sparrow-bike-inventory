const currency = new Intl.NumberFormat('en-CA', { style: 'currency', currency: 'CAD' });

export const formatPrice = (cents: number) => currency.format(cents / 100);

export const formatDateTime = (iso: string) =>
  new Date(iso).toLocaleString('en-CA', { dateStyle: 'medium', timeStyle: 'short' });

/** Converts a dollars string like "12.50" to whole cents, or NaN if it isn't a valid amount. */
export function dollarsToCents(value: string): number {
  if (!/^\d+(\.\d{1,2})?$/.test(value.trim())) return NaN;
  return Math.round(Number(value) * 100);
}
