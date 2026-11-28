/** Shared by dialogs and alert dialogs. Numeric sizing lives in src/index.css. */
export type DialogLayout = 'one-column' | 'two-column' | 'three-column' | 'wide';

export const dialogLayoutAttributes = {
  'one-column': { 'data-layout': 'one-column' },
  'two-column': { 'data-layout': 'two-column' },
  'three-column': { 'data-layout': 'three-column' },
  wide: { 'data-layout': 'wide' },
} as const satisfies Record<DialogLayout, { 'data-layout': DialogLayout }>;
