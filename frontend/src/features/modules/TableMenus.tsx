import { Eye, Filter } from 'lucide-react'
import { IconPopover } from '../../components/ui/Popover'
import type { ColumnOption } from './table-filters'
import { FINDING_STATUSES } from './types'
import type { ColumnSpec, Severity } from './types'

const SEVERITIES: Severity[] = ['critical', 'high', 'medium', 'low']
const SELECT =
  'h-8 w-full rounded-lg border border-input bg-surface px-2 text-[12px] focus:border-primary focus:outline-none'

/** "Visible columns" menu: every column except the Alert ID and the actions can be hidden and shown again. */
export function ColumnsMenu({
  columns,
  hidden,
  onToggle,
  onShowAll,
}: {
  columns: readonly ColumnSpec[]
  hidden: ReadonlySet<string>
  onToggle: (key: string) => void
  onShowAll: () => void
}) {
  return (
    <IconPopover label="Toggle columns" icon={<Eye className="size-4" aria-hidden="true" />}>
      <div className="flex items-center justify-between px-2 pb-1">
        <p className="text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
          Columns
        </p>
        {hidden.size > 0 && (
          <button
            type="button"
            onClick={onShowAll}
            className="text-[11px] font-semibold text-primary hover:underline"
          >
            Show all
          </button>
        )}
      </div>
      <div className="max-h-[60vh] overflow-y-auto">
        {columns.map((c) => (
          <label
            key={c.key}
            className="flex items-center gap-2 rounded-md px-2 py-1.5 text-[12px] hover:bg-accent"
          >
            <input
              type="checkbox"
              className="accent-primary"
              checked={!hidden.has(c.key)}
              onChange={() => onToggle(c.key)}
            />
            {c.header}
          </label>
        ))}
        {columns.length === 0 && (
          <p className="px-2 py-1.5 text-[12px] text-muted-foreground">All columns are required</p>
        )}
      </div>
    </IconPopover>
  )
}

/**
 * Filter menu: Status and Severity, then one dropdown per filterable column listing the values the table shows
 * (with how many rows show each). "Reset" clears them all.
 */
export function FiltersMenu({
  status,
  severity,
  severityHeader,
  onStatus,
  onSeverity,
  columns,
  options,
  selected,
  onColumn,
  onReset,
  active,
  showStatus,
  showSeverity,
}: {
  status: string
  severity: string
  severityHeader: string
  onStatus: (value: string) => void
  onSeverity: (value: string) => void
  columns: readonly ColumnSpec[]
  options: Record<string, ColumnOption[]> | undefined
  selected: Record<string, string>
  onColumn: (key: string, value: string) => void
  onReset: () => void
  active: number
  showStatus: boolean
  showSeverity: boolean
}) {
  if (!showStatus && !showSeverity && columns.length === 0) return null
  return (
    <IconPopover
      label="Filter table"
      badge={active || undefined}
      icon={<Filter className="size-4" aria-hidden="true" />}
    >
      <div className="w-60 space-y-2 p-1">
        <div className="flex items-center justify-between">
          <p className="text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
            Filters
          </p>
          <button
            type="button"
            className="text-[11px] font-semibold text-primary hover:underline"
            onClick={onReset}
          >
            Reset
          </button>
        </div>
        <div className="max-h-[60vh] space-y-2 overflow-y-auto pr-0.5">
          {showStatus && (
            <label className="block space-y-1 text-[12px] font-medium">
              Status
              <select
                aria-label="Filter by status"
                value={status}
                onChange={(e) => onStatus(e.target.value)}
                className={SELECT}
              >
                <option value="">All</option>
                {FINDING_STATUSES.map((s) => (
                  <option key={s} value={s}>
                    {s}
                  </option>
                ))}
              </select>
            </label>
          )}
          {showSeverity && (
            <label className="block space-y-1 text-[12px] font-medium">
              {severityHeader}
              <select
                aria-label={`Filter by ${severityHeader.toLowerCase()}`}
                value={severity}
                onChange={(e) => onSeverity(e.target.value)}
                className={`${SELECT} capitalize`}
              >
                <option value="">All</option>
                {SEVERITIES.map((s) => (
                  <option key={s} value={s}>
                    {s}
                  </option>
                ))}
              </select>
            </label>
          )}
          {columns.map((c) => {
            const values = options?.[c.key] ?? []
            const chosen = selected[c.key] ?? ''
            // A chosen value stays in the list even when the current options no longer contain it.
            const list =
              chosen && !values.some((v) => v.name === chosen)
                ? [{ name: chosen, value: 0 }, ...values]
                : values
            return (
              <label key={c.key} className="block space-y-1 text-[12px] font-medium">
                {c.header}
                <select
                  aria-label={`Filter by ${c.header.toLowerCase()}`}
                  value={chosen}
                  disabled={list.length === 0}
                  onChange={(e) => onColumn(c.key, e.target.value)}
                  className={`${SELECT} disabled:opacity-50`}
                >
                  <option value="">{list.length === 0 ? 'No values yet' : 'All'}</option>
                  {list.map((v) => (
                    <option key={v.name} value={v.name}>
                      {v.value > 0 ? `${v.name} (${v.value})` : v.name}
                    </option>
                  ))}
                </select>
              </label>
            )
          })}
        </div>
      </div>
    </IconPopover>
  )
}
