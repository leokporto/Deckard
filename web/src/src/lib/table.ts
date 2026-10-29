import { createColumnHelper, tableFeatures, type RowData } from '@tanstack/react-table'

// Lists hold dozens of rows (constitution I): search and filters run on the array before it reaches
// the table, so the table only needs the core features to render.
export const features = tableFeatures({})
export type Features = typeof features

export function columnHelper<TData extends RowData>() {
  return createColumnHelper<Features, TData>()
}
