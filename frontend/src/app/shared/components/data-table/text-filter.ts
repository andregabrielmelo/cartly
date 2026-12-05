import { constructFilterFn, filterFn_includesString } from '@tanstack/angular-table';

/**
 * Text as search compares it: lowercase, without diacritics ("Água" is "agua"), so typing
 * "agua" finds "Água", as the API's `q` search does.
 */
export function searchText(value: unknown): string {
  return String(value)
    .normalize('NFD')
    .replace(/\p{Diacritic}/gu, '')
    .toLowerCase();
}

/**
 * The filter a client-side table searches with (`globalFilterFn: 'includesText'`): the row's
 * value contains the filter text, ignoring case and accents. After TanStack's own example.
 */
export const filterFn_includesText = constructFilterFn({
  ...filterFn_includesString,
  resolveFilterValue: searchText,
  resolveDataValue: (value: unknown) =>
    value === null || value === undefined ? undefined : searchText(value),
});
