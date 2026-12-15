import type { TableState } from '../use-table-state'
import { DateRangeFilter } from './DateRangeFilter'
import { ExportMenu } from './ExportMenu'
import { dayOf, istEnd, istStart } from './date-range'

/**
 * Date range and CSV/PDF export for a server-side CPanel history table (scans, activity). The dates are stored as
 * the table's `from` / `to` filters, so paging, search and the export all use the same period.
 */
export function TableHistoryControls({
  table,
  exportUrl,
}: {
  table: TableState
  exportUrl: string
}) {
  const range = { from: dayOf(table.filters.from), to: dayOf(table.filters.to) }
  return (
    <>
      <DateRangeFilter
        value={range}
        onChange={(next) => {
          table.setFilter('from', istStart(next.from) ?? '')
          table.setFilter('to', istEnd(next.to) ?? '')
        }}
      />
      <ExportMenu url={exportUrl} params={table.params} />
    </>
  )
}
