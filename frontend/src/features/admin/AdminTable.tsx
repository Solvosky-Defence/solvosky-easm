import { ChevronLeft, ChevronRight, Eye, Filter, Search } from 'lucide-react'
import { Fragment, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { createPortal } from 'react-dom'
import { SelectAllCell, SelectRowCell } from '../../components/data-table/selection/SelectCells'
import type { RowSelection } from '../../components/data-table/selection/use-row-selection'
import { EmptyState, ErrorState } from '../../components/feedback/States'
import { SkeletonRows, SkeletonStatusRow } from '../../components/ui/Skeleton'
import { IconPopover } from '../../components/ui/Popover'
import { cn } from '../../lib/cn'
import { IconButton } from './ui'
import type { TableState } from './use-table-state'

export interface AdminColumn<T> {
  key: string
  header: string
  render: (row: T, index: number) => ReactNode
  /** The user can hide it from the columns menu (default true; identity and action columns set false). */
  hideable?: boolean
  className?: string
}

export type FilterOption = string | { value: string; label: string }

export interface AdminFilter<T> {
  key: string
  label: string
  options: readonly FilterOption[]
  /** Client-side mode only: the row's value for this filter. */
  value?: (row: T) => string
}

const PAGE_SIZES = [10, 25, 50, 100] as const

const optionValue = (o: FilterOption) => (typeof o === 'string' ? o : o.value)
const optionLabel = (o: FilterOption) => (typeof o === 'string' ? o : o.label)

/**
 * List table for the CPanel (reference: Solvosky ASM Control Center): search, visible-columns and filter menus,
 * optional "Sr no" column, footer with "Page x of y · Total n entries" and page size.
 *
 * Server mode (pass `table` + `total`): the API pages, searches and filters; this component shows one page.
 * Client mode (small embedded lists): it filters and pages the rows it is given.
 */
export function AdminTable<T>({
  rows,
  columns,
  rowKey,
  table,
  total,
  isLoading = false,
  error,
  onRetry,
  searchText,
  searchPlaceholder,
  filters = [],
  serial = false,
  title,
  subtitle,
  headerActions,
  emptyTitle = 'No records yet',
  emptyDescription,
  toolbar = true,
  minWidth = 960,
  expandedRow,
  tabs,
  toolbarInPanel = false,
  toolbarTarget,
  selection,
  bulkActions,
}: {
  rows: T[] | undefined
  columns: AdminColumn<T>[]
  rowKey: (row: T) => string
  table?: TableState
  total?: number
  isLoading?: boolean
  error?: unknown
  onRetry?: () => void
  /** Client mode: text the search box matches against. */
  searchText?: (row: T) => string
  searchPlaceholder?: string
  filters?: AdminFilter<T>[]
  serial?: boolean
  title?: ReactNode
  subtitle?: ReactNode
  headerActions?: ReactNode
  emptyTitle?: string
  emptyDescription?: string
  toolbar?: boolean
  minWidth?: number
  /** Inline details under a row (e.g. the row the user opened); return null for rows that are closed. */
  expandedRow?: (row: T) => ReactNode | null
  /** Tabs shown inside the panel, under its title. */
  tabs?: ReactNode
  /** Shows search, columns and filters inside the panel, on the same row as the tabs, instead of above it. */
  toolbarInPanel?: boolean
  /**
   * Element (e.g. in the page header, next to Export) where search, columns and filters are shown instead. Until it
   * exists (first render) the controls are not shown anywhere.
   */
  toolbarTarget?: HTMLElement | null
  /** Tick boxes before every row (by `rowKey`) for bulk actions. */
  selection?: RowSelection
  /** Shown before the search box while rows are ticked (e.g. "Bulk actions (3)"). */
  bulkActions?: ReactNode
}) {
  const server = table !== undefined
  const [localQuery, setLocalQuery] = useState('')
  const [localFilters, setLocalFilters] = useState<Record<string, string>>({})
  const [localPage, setLocalPage] = useState(1)
  const [localSize, setLocalSize] = useState(25)
  const [hidden, setHidden] = useState<Set<string>>(() => new Set())

  const query = table ? table.search : localQuery
  const active = table ? table.filters : localFilters
  const page = table ? table.page : localPage
  const size = table ? table.pageSize : localSize

  const filtered = useMemo(() => {
    const all = rows ?? []
    if (server) return all
    const q = localQuery.trim().toLowerCase()
    return all.filter(
      (row) =>
        (!q || !searchText || searchText(row).toLowerCase().includes(q)) &&
        filters.every(
          (f) => !localFilters[f.key] || !f.value || f.value(row) === localFilters[f.key],
        ),
    )
  }, [rows, server, localQuery, localFilters, filters, searchText])

  const count = server ? (total ?? 0) : filtered.length
  const pages = Math.max(1, Math.ceil(count / size))
  const current = Math.min(page, pages)
  const start = (current - 1) * size
  const pageRows = server ? filtered : filtered.slice(start, start + size)
  const visible = columns.filter((c) => !hidden.has(c.key))
  const span = visible.length + (serial ? 1 : 0) + (selection ? 1 : 0)
  const activeFilters = Object.values(active).filter(Boolean).length

  function setQuery(value: string) {
    if (table) return table.setSearch(value)
    setLocalQuery(value)
    setLocalPage(1)
  }

  function setFilter(key: string, value: string) {
    if (table) return table.setFilter(key, value)
    setLocalFilters((a) => ({ ...a, [key]: value }))
    setLocalPage(1)
  }

  function clearFilters() {
    if (table) return table.clearFilters()
    setLocalFilters({})
    setLocalPage(1)
  }

  function goTo(p: number) {
    if (table) table.setPage(p)
    else setLocalPage(p)
  }

  function setSize(n: number) {
    if (table) return table.setPageSize(n)
    setLocalSize(n)
    setLocalPage(1)
  }

  const hasData = (rows?.length ?? 0) > 0
  // First load: placeholder rows under the real header. Refetching keeps the old rows (dimmed) instead.
  const firstLoad = isLoading && !hasData
  const filtering = query.trim().length > 0 || activeFilters > 0

  const toolbarControls = (
    <>
      {bulkActions}
      <label
        className={cn(
          'relative w-full max-w-[290px]',
          (toolbarInPanel || toolbarTarget !== undefined) && 'sm:w-64',
        )}
      >
        <span className="sr-only">{searchPlaceholder ?? 'Search'}</span>
        <Search
          className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
          aria-hidden="true"
        />
        <input
          type="search"
          value={query}
          maxLength={100}
          placeholder={searchPlaceholder ?? 'Search…'}
          onChange={(e) => setQuery(e.target.value)}
          className="h-10 w-full rounded-full border border-input bg-surface pl-10 pr-4 text-[13px] shadow-xs transition-[border-color,box-shadow] duration-150 placeholder:text-muted-foreground hover:border-primary/40 focus:border-primary focus:outline-none focus:ring-4 focus:ring-primary/10"
        />
      </label>

      <IconPopover label="Visible columns" icon={<Eye className="size-4" aria-hidden="true" />}>
        <p className="px-2 pb-1 text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
          Columns
        </p>
        {columns
          .filter((c) => c.hideable !== false)
          .map((c) => (
            <label
              key={c.key}
              className="flex items-center gap-2 rounded-md px-2 py-1.5 text-[12.5px] hover:bg-accent"
            >
              <input
                type="checkbox"
                className="accent-primary"
                checked={!hidden.has(c.key)}
                onChange={() =>
                  setHidden((h) => {
                    const next = new Set(h)
                    if (next.has(c.key)) next.delete(c.key)
                    else next.add(c.key)
                    return next
                  })
                }
              />
              {c.header}
            </label>
          ))}
      </IconPopover>

      {filters.length > 0 && (
        <IconPopover
          label="Filters"
          badge={activeFilters || undefined}
          icon={<Filter className="size-4" aria-hidden="true" />}
        >
          <div className="space-y-2 p-1">
            {filters.map((f) => (
              <label key={f.key} className="block space-y-1 text-[12px] font-medium">
                {f.label}
                <select
                  value={active[f.key] ?? ''}
                  onChange={(e) => setFilter(f.key, e.target.value)}
                  className="h-9 w-full rounded-lg border border-input bg-surface px-2 text-[13px]"
                >
                  <option value="">All</option>
                  {f.options.map((o) => (
                    <option key={optionValue(o)} value={optionValue(o)}>
                      {optionLabel(o)}
                    </option>
                  ))}
                </select>
              </label>
            ))}
            <button
              type="button"
              className="w-full rounded-lg border border-border py-1.5 text-[12px] font-semibold hover:border-primary/40 hover:text-primary"
              onClick={clearFilters}
            >
              Clear filters
            </button>
          </div>
        </IconPopover>
      )}
    </>
  )

  const elsewhere = toolbarTarget !== undefined
  const inPanel = toolbarInPanel && !elsewhere

  return (
    <div>
      {toolbar && elsewhere && toolbarTarget && createPortal(toolbarControls, toolbarTarget)}
      {toolbar && !toolbarInPanel && !elsewhere && (
        <div className="mb-3 flex flex-wrap items-center justify-end gap-2">{toolbarControls}</div>
      )}

      <section className="panel overflow-hidden">
        {(title || headerActions) && (
          <header className="flex flex-wrap items-center justify-between gap-3 border-b border-border px-5 py-4">
            <div className="min-w-0">
              {title && <h2 className="text-[15px] font-bold">{title}</h2>}
              {subtitle && <p className="mt-0.5 text-xs text-muted-foreground">{subtitle}</p>}
            </div>
            {headerActions && (
              <div className="flex flex-wrap items-center gap-2">{headerActions}</div>
            )}
          </header>
        )}

        {toolbarInPanel
          ? (tabs || (toolbar && inPanel)) && (
              <div className="flex flex-wrap items-center gap-x-4 gap-y-2 border-b border-border px-4 py-2.5">
                <div className="min-w-0 flex-1">{tabs}</div>
                {toolbar && inPanel && (
                  <div className="ml-auto flex w-full items-center justify-end gap-2 sm:w-auto">
                    {toolbarControls}
                  </div>
                )}
              </div>
            )
          : tabs}

        {error && !hasData ? (
          <ErrorState error={error} onRetry={onRetry} />
        ) : (
          <>
            <div
              className={cn(
                'overflow-x-auto transition-opacity',
                isLoading && !firstLoad && 'opacity-60',
              )}
              aria-busy={isLoading}
            >
              <table className="data-table w-full text-[13px]" style={{ minWidth }}>
                <thead className="border-b border-border bg-surface-2 text-[11px] uppercase tracking-wider text-muted-foreground">
                  <tr>
                    {selection && (
                      <SelectAllCell ids={pageRows.map(rowKey)} selection={selection} />
                    )}
                    {serial && (
                      <th scope="col" className="w-16 px-4 py-3 text-left font-semibold">
                        Sr no
                      </th>
                    )}
                    {visible.map((c) => (
                      <th
                        key={c.key}
                        scope="col"
                        className={cn('px-4 py-3 text-left font-semibold', c.className)}
                      >
                        {c.header}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {firstLoad && (
                    <>
                      <SkeletonStatusRow columns={span} />
                      <SkeletonRows columns={span} rows={Math.min(size, 8)} />
                    </>
                  )}
                  {pageRows.map((row, i) => {
                    const details = expandedRow?.(row) ?? null
                    return (
                      <Fragment key={rowKey(row)}>
                        <tr
                          className={cn(
                            'border-b border-border/60 last:border-b-0 hover:bg-primary/[0.035]',
                            selection?.has(rowKey(row)) && 'bg-primary/[0.06]',
                          )}
                        >
                          {selection && (
                            <SelectRowCell
                              id={rowKey(row)}
                              label={`row ${start + i + 1}`}
                              selection={selection}
                            />
                          )}
                          {serial && (
                            <td className="px-4 py-3.5 tabular-nums text-muted-foreground">
                              {start + i + 1}
                            </td>
                          )}
                          {visible.map((c) => (
                            <td key={c.key} className={cn('px-4 py-3.5 align-middle', c.className)}>
                              {c.render(row, start + i)}
                            </td>
                          ))}
                        </tr>
                        {details !== null && (
                          <tr className="border-b border-border/60 bg-surface-2/40">
                            <td colSpan={span} className="px-4 py-4">
                              {details}
                            </td>
                          </tr>
                        )}
                      </Fragment>
                    )
                  })}
                </tbody>
              </table>
            </div>

            {!firstLoad && pageRows.length === 0 && (
              <EmptyState
                title={filtering ? 'No matching records' : emptyTitle}
                description={
                  filtering ? 'Try a different search or clear the filters.' : emptyDescription
                }
              />
            )}
          </>
        )}

        <footer className="grid grid-cols-1 items-center gap-3 border-t border-border bg-surface-2/50 px-5 py-3 text-[12.5px] text-muted-foreground sm:grid-cols-3">
          <div className="flex gap-2">
            <IconButton
              aria-label="Previous page"
              disabled={current <= 1}
              onClick={() => goTo(current - 1)}
            >
              <ChevronLeft className="size-4" aria-hidden="true" />
            </IconButton>
            <IconButton
              aria-label="Next page"
              disabled={current >= pages}
              onClick={() => goTo(current + 1)}
            >
              <ChevronRight className="size-4" aria-hidden="true" />
            </IconButton>
          </div>
          <p className="text-center font-medium text-foreground" aria-live="polite">
            Page {current} of {pages} · Total {count.toLocaleString('en-IN')}{' '}
            {count === 1 ? 'entry' : 'entries'}
          </p>
          <label className="flex items-center gap-2 sm:justify-end">
            Show
            <select
              value={size}
              onChange={(e) => setSize(Number(e.target.value))}
              className="h-9 rounded-lg border border-input bg-surface px-2 text-foreground"
            >
              {PAGE_SIZES.map((n) => (
                <option key={n} value={n}>
                  {n}
                </option>
              ))}
            </select>
            per page
          </label>
        </footer>
      </section>
    </div>
  )
}
