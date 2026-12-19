import { ArrowDown, ArrowUp, ChevronLeft, ChevronRight, ChevronsUpDown, Search } from 'lucide-react'
import { Fragment, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { SelectAllCell, SelectRowCell } from '../../components/data-table/selection/SelectCells'
import type { RowSelection } from '../../components/data-table/selection/use-row-selection'
import { EmptyState } from '../../components/feedback/States'
import { SkeletonRows, SkeletonStatusRow } from '../../components/ui/Skeleton'
import { PAGE_SIZES } from '../../lib/table-params'
import { cn } from '../../lib/cn'
import { Cell } from './cells'
import { columnOptions, filterableColumns, hideableColumns, matchesColumns } from './table-filters'
import type { ColumnOption } from './table-filters'
import { ColumnsMenu, FiltersMenu } from './TableMenus'
import type { ColumnSpec, FindingStatus, ModuleViewSpec, ResultRow } from './types'

export const MODULE_PAGE_SIZE = 10

export type SortState = { key: string; dir: 'asc' | 'desc' } | null

/** Table controls in server mode: the page loads rows for this state from the API. */
export interface ModuleTableQuery {
  search: string
  /** Status label as shown ('Accept Risk' …); '' = all. */
  status: string
  /** Lower-case severity; '' = all. */
  severity: string
  /** Column filters: column key → value shown in that column ('' = all). */
  columns: Record<string, string>
  sort: SortState
  page: number
  pageSize: number
}

/** Server-side mode: rows are one page from the API, total is the API's count. */
export interface ServerTable {
  total: number
  onQueryChange: (query: ModuleTableQuery) => void
  /** Column keys the API can sort on; other headers are not clickable. */
  sortableKeys?: ReadonlySet<string>
  /** Values of each filterable column across all results (from the API), for the filter dropdowns. */
  filterOptions?: Record<string, ColumnOption[]>
}

/**
 * Results table used by every module page (Threat360 layout): title, search, visible-columns menu,
 * Status / Risk filters, sortable headers, coloured status select per row, Takedown and Comments
 * actions, and a "Page x of y · Total n entries" footer.
 *
 * Phase F: search, sort, filters and paging move to the API (server-side), using the same controls.
 */
export function ModuleTable({
  spec,
  rows,
  readOnly,
  emptyTitle,
  commentCounts = {},
  onStatusChange,
  onOpen,
  onComments,
  onTakedown,
  onReveal,
  onViewText,
  server,
  loading = false,
  renderExpanded,
  smoothExpand = false,
  selection,
  bulkActions,
}: {
  spec: ModuleViewSpec['table']
  rows: ResultRow[]
  readOnly: boolean
  emptyTitle: string
  commentCounts?: Record<string, number>
  onStatusChange: (id: string, status: FindingStatus) => void
  onOpen: (row: ResultRow) => void
  onComments: (row: ResultRow) => void
  onTakedown?: (row: ResultRow) => void
  onReveal?: (row: ResultRow, field: string) => void
  onViewText?: (title: string, text: string) => void
  /** Search, filters, sort and paging done by the API (live results). Without it: in the browser. */
  server?: ServerTable
  /** Rows are being loaded: placeholder rows on the first load, dimmed rows while a new page loads. */
  loading?: boolean
  /** Details shown under a row when it is clicked (Email Security DNS evidence). Without it rows don't expand. */
  renderExpanded?: (row: ResultRow) => ReactNode
  /** Row details unfold smoothly (height and fade), their rows appearing one after another. */
  smoothExpand?: boolean
  /** Tick boxes before every row (by finding ID) for bulk actions. */
  selection?: RowSelection
  /** Shown left of the search box while rows are ticked (e.g. "Bulk actions (3)"). */
  bulkActions?: ReactNode
}) {
  const [query, setQuery] = useState('')
  const [hidden, setHidden] = useState<Set<string>>(() => new Set())
  const [statusFilter, setStatusFilter] = useState('')
  const [severityFilter, setSeverityFilter] = useState('')
  const [columnFilter, setColumnFilter] = useState<Record<string, string>>({})
  const [sort, setSort] = useState<SortState>(null)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(MODULE_PAGE_SIZE)
  const [expandedId, setExpandedId] = useState<string | null>(null)

  const columns = spec.columns.filter((c) => !hidden.has(c.key))
  const hasStatus = spec.columns.some((c) => c.kind === 'status')
  const hasSeverity = spec.columns.some((c) => c.kind === 'severity')
  const severityHeader = spec.columns.find((c) => c.kind === 'severity')?.header ?? 'Severity'

  const onQueryChange = server?.onQueryChange
  useEffect(() => {
    onQueryChange?.({
      search: query,
      status: statusFilter,
      severity: severityFilter,
      columns: columnFilter,
      sort,
      page,
      pageSize,
    })
  }, [onQueryChange, query, statusFilter, severityFilter, columnFilter, sort, page, pageSize])

  const serverMode = server !== undefined
  const filtered = useMemo(() => {
    if (serverMode) return rows
    const q = query.trim().toLowerCase()
    const result = rows.filter(
      (row) =>
        (!statusFilter || row.status === statusFilter) &&
        (!severityFilter || row.severity === severityFilter) &&
        matchesColumns(row, columnFilter) &&
        (!q ||
          Object.values(row).some((value) =>
            (Array.isArray(value) ? value.join(' ') : String(value)).toLowerCase().includes(q),
          )),
    )
    if (!sort) return result
    const column = spec.columns.find((c) => c.key === sort.key)
    const factor = sort.dir === 'asc' ? 1 : -1
    return [...result].sort((a, b) => factor * compare(a, b, sort.key, column))
  }, [serverMode, rows, query, statusFilter, severityFilter, columnFilter, sort, spec.columns])

  const filterColumns = useMemo(() => filterableColumns(spec.columns), [spec.columns])
  const localOptions = useMemo(
    () =>
      serverMode
        ? undefined
        : columnOptions(
            rows,
            filterColumns.map((c) => c.key),
          ),
    [serverMode, rows, filterColumns],
  )
  const options = server?.filterOptions ?? localOptions

  const total = server ? server.total : filtered.length
  const pages = Math.max(1, Math.ceil(total / pageSize))
  const current = Math.min(page, pages)
  const start = (current - 1) * pageSize
  const pageRows = serverMode ? rows : filtered.slice(start, start + pageSize)
  const selectableIds = selection
    ? pageRows.map(selectId).filter((id): id is string => id !== undefined)
    : []
  const spanColumns = columns.length + (selection ? 1 : 0)
  const activeFilters =
    (statusFilter ? 1 : 0) +
    (severityFilter ? 1 : 0) +
    Object.values(columnFilter).filter(Boolean).length
  const filtering = query.trim() !== '' || activeFilters > 0

  function toggleSort(key: string) {
    setSort((s) =>
      s?.key !== key ? { key, dir: 'asc' } : s.dir === 'asc' ? { key, dir: 'desc' } : null,
    )
    setPage(1)
  }

  return (
    <section className="panel flex flex-col overflow-hidden">
      <header className="flex flex-wrap items-center justify-between gap-3 border-b border-border/70 px-5 py-4">
        <div className="min-w-0">
          <h3 className="truncate text-[15px] font-bold">{spec.title}</h3>
          {spec.subtitle && (
            <p className="truncate text-xs text-muted-foreground">{spec.subtitle}</p>
          )}
        </div>
        <div className="flex items-center gap-2">
          {bulkActions}
          <label className="relative w-72 max-w-full">
            <span className="sr-only">Search records</span>
            <Search
              className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
              aria-hidden="true"
            />
            <input
              type="search"
              value={query}
              maxLength={200}
              onChange={(event) => {
                setQuery(event.target.value)
                setPage(1)
              }}
              placeholder={spec.searchPlaceholder || 'Search records…'}
              className="h-10 w-full rounded-full border border-input bg-surface pl-10 pr-4 text-[13px] shadow-xs transition-[border-color,box-shadow] duration-150 placeholder:text-muted-foreground hover:border-primary/40 focus:border-primary focus:outline-none focus:ring-4 focus:ring-primary/10"
            />
          </label>

          <ColumnsMenu
            columns={hideableColumns(spec.columns)}
            hidden={hidden}
            onToggle={(key) =>
              setHidden((h) => {
                const next = new Set(h)
                if (next.has(key)) next.delete(key)
                else next.add(key)
                return next
              })
            }
            onShowAll={() => setHidden(new Set())}
          />

          <FiltersMenu
            showStatus={hasStatus}
            showSeverity={hasSeverity}
            severityHeader={severityHeader}
            status={statusFilter}
            severity={severityFilter}
            onStatus={(value) => {
              setStatusFilter(value)
              setPage(1)
            }}
            onSeverity={(value) => {
              setSeverityFilter(value)
              setPage(1)
            }}
            columns={filterColumns}
            options={options}
            selected={columnFilter}
            onColumn={(key, value) => {
              setColumnFilter((f) => ({ ...f, [key]: value }))
              setPage(1)
            }}
            onReset={() => {
              setStatusFilter('')
              setSeverityFilter('')
              setColumnFilter({})
              setPage(1)
            }}
            active={activeFilters}
          />
        </div>
      </header>

      <div className="overflow-x-auto">
        <table
          className={cn(
            'data-table w-full min-w-[960px] text-[13px] transition-opacity',
            loading && pageRows.length > 0 && 'opacity-60',
          )}
        >
          <caption className="sr-only">{spec.title}</caption>
          <thead className="border-b border-border bg-surface-2 text-[11px] uppercase tracking-wider text-muted-foreground">
            <tr>
              {selection && <SelectAllCell ids={selectableIds} selection={selection} />}
              {columns.map((c) => {
                const sortable =
                  c.kind !== 'actions' &&
                  c.sortable !== false &&
                  (!server?.sortableKeys || server.sortableKeys.has(c.key))
                const active = sort?.key === c.key
                return (
                  <th
                    key={c.key}
                    scope="col"
                    aria-sort={
                      active ? (sort.dir === 'asc' ? 'ascending' : 'descending') : undefined
                    }
                    className={cn(
                      'whitespace-nowrap px-4 py-3.5 text-left font-semibold',
                      c.kind === 'actions' && 'text-right',
                      (c.kind === 'verdict' || c.kind === 'privacy' || c.kind === 'ssl') &&
                        'text-center',
                    )}
                  >
                    {sortable ? (
                      <button
                        type="button"
                        onClick={() => toggleSort(c.key)}
                        className={cn(
                          'group/sort -mx-1.5 inline-flex items-center gap-1 rounded-md px-1.5 py-0.5 uppercase tracking-wider transition-colors duration-150 hover:bg-accent hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40',
                          active && 'text-primary',
                        )}
                      >
                        {c.header}
                        {active ? (
                          sort.dir === 'asc' ? (
                            <ArrowUp className="size-3" aria-hidden="true" />
                          ) : (
                            <ArrowDown className="size-3" aria-hidden="true" />
                          )
                        ) : (
                          <ChevronsUpDown
                            className="size-3 opacity-40 transition-opacity group-hover/sort:opacity-90"
                            aria-hidden="true"
                          />
                        )}
                      </button>
                    ) : (
                      c.header
                    )}
                  </th>
                )
              })}
            </tr>
          </thead>
          <tbody aria-busy={loading}>
            {loading && pageRows.length === 0 && (
              <>
                <SkeletonStatusRow columns={spanColumns} />
                <SkeletonRows
                  columns={spanColumns}
                  rows={Math.min(pageSize, 8)}
                  cellClassName="px-4 py-3.5"
                />
              </>
            )}
            {pageRows.map((row) => {
              const expanded = !!renderExpanded && expandedId === row.id
              const toggle = () => setExpandedId(expanded ? null : row.id)
              const rowSelectId = selectId(row)
              const ticked = !!selection && !!rowSelectId && selection.has(rowSelectId)
              return (
                <Fragment key={row.id}>
                  <tr
                    className={cn(
                      'border-b border-border/50 last:border-b-0 hover:bg-primary/[0.035]',
                      renderExpanded && 'cursor-pointer',
                      expanded && 'row-open bg-primary/[0.05]',
                      ticked && 'bg-primary/[0.06]',
                    )}
                    aria-expanded={renderExpanded ? expanded : undefined}
                    tabIndex={renderExpanded ? 0 : undefined}
                    onClick={
                      renderExpanded
                        ? (event) => {
                            // Buttons, links and selects in the row keep their own action.
                            if (
                              (event.target as HTMLElement).closest(
                                'button, a, select, input, textarea',
                              )
                            )
                              return
                            toggle()
                          }
                        : undefined
                    }
                    onKeyDown={
                      renderExpanded
                        ? (event) => {
                            if (event.target !== event.currentTarget) return
                            if (event.key === 'Enter' || event.key === ' ') {
                              event.preventDefault()
                              toggle()
                            }
                          }
                        : undefined
                    }
                  >
                    {selection && (
                      <SelectRowCell
                        id={rowSelectId}
                        label={`row ${row.id}`}
                        selection={selection}
                      />
                    )}
                    {columns.map((c) => (
                      <td
                        key={c.key}
                        className={cn(
                          'px-4 py-3.5 align-middle',
                          c.kind === 'actions' && 'text-right',
                          (c.kind === 'verdict' || c.kind === 'privacy' || c.kind === 'ssl') &&
                            'text-center',
                        )}
                      >
                        <Cell
                          kind={c.kind}
                          field={c.key}
                          header={c.header}
                          value={row[c.key]}
                          subText={c.subKey ? stringValue(row[c.subKey]) : undefined}
                          row={row}
                          readOnly={readOnly}
                          takedown={spec.takedown}
                          commentCount={commentCounts[row.id]}
                          actions={{
                            onStatusChange: (status) => onStatusChange(row.id, status),
                            onOpen: () => onOpen(row),
                            onComments: () => onComments(row),
                            onTakedown: onTakedown ? () => onTakedown(row) : undefined,
                            onReveal: onReveal ? (field) => onReveal(row, field) : undefined,
                            onViewText,
                            onExpand: renderExpanded ? toggle : undefined,
                            expanded,
                          }}
                        />
                      </td>
                    ))}
                  </tr>
                  {expanded && renderExpanded && (
                    <tr className="row-detail border-b border-border/50 bg-surface-2/40">
                      <td
                        colSpan={spanColumns}
                        className={smoothExpand ? 'px-5 py-0' : 'panel-in px-5 py-4'}
                      >
                        {smoothExpand ? (
                          <div className="details-expand">
                            <div className="details-expand-inner">
                              <div className="py-4">{renderExpanded(row)}</div>
                            </div>
                          </div>
                        ) : (
                          renderExpanded(row)
                        )}
                      </td>
                    </tr>
                  )}
                </Fragment>
              )
            })}
          </tbody>
        </table>
      </div>

      {total === 0 && !loading && (
        <EmptyState
          title={filtering ? 'No matching records' : emptyTitle}
          description={filtering ? 'Try a different search or reset the filters.' : undefined}
        />
      )}

      <footer className="grid grid-cols-1 items-center gap-3 border-t border-border bg-surface-2/50 px-5 py-3 text-[12.5px] text-muted-foreground sm:grid-cols-3">
        <div className="flex gap-2">
          <PageButton
            label="Previous page"
            disabled={current <= 1}
            onClick={() => setPage(current - 1)}
          >
            <ChevronLeft className="size-4" aria-hidden="true" />
          </PageButton>
          <PageButton
            label="Next page"
            disabled={current >= pages}
            onClick={() => setPage(current + 1)}
          >
            <ChevronRight className="size-4" aria-hidden="true" />
          </PageButton>
        </div>
        <p className="text-center font-medium text-foreground" aria-live="polite">
          Page {current} of {pages} · Total {total.toLocaleString('en-IN')}{' '}
          {total === 1 ? 'entry' : 'entries'}
        </p>
        <label className="flex items-center gap-2 sm:justify-end">
          Rows per page
          <select
            aria-label="Rows per page"
            value={pageSize}
            onChange={(e) => {
              setPageSize(Number(e.target.value))
              setPage(1)
            }}
            className="h-8 rounded-lg border border-input bg-surface px-2 text-foreground"
          >
            {PAGE_SIZES.map((n) => (
              <option key={n} value={n}>
                {n}
              </option>
            ))}
          </select>
        </label>
      </footer>
    </section>
  )
}

function PageButton({
  label,
  disabled,
  onClick,
  children,
}: {
  label: string
  disabled: boolean
  onClick: () => void
  children: ReactNode
}) {
  return (
    <button
      type="button"
      aria-label={label}
      disabled={disabled}
      onClick={onClick}
      className="grid size-8 place-items-center rounded-lg border border-border bg-surface text-muted-foreground shadow-xs transition duration-150 hover:-translate-y-px hover:border-primary/40 hover:bg-primary/5 hover:text-primary hover:shadow-md focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40 active:translate-y-0 disabled:pointer-events-none disabled:opacity-40"
    >
      {children}
    </button>
  )
}

/** ID used for bulk actions: the finding behind the row (rows without one cannot be ticked). */
function selectId(row: ResultRow): string | undefined {
  return row.findingId ? String(row.findingId) : undefined
}

function stringValue(value: unknown): string | undefined {
  if (value === undefined || value === null || value === '') return undefined
  return Array.isArray(value) ? value.join(', ') : String(value)
}

const severityRank: Record<string, number> = { critical: 0, high: 1, medium: 2, low: 3 }
const statusRank: Record<string, number> = {
  Open: 0,
  'Accept Risk': 1,
  'False Positive': 2,
  Fixed: 3,
}

/** Sort order per column kind: severity and status by meaning, numbers numerically, the rest as text. */
function compare(a: ResultRow, b: ResultRow, key: string, column?: ColumnSpec): number {
  if (column?.kind === 'severity')
    return (severityRank[a.severity] ?? 9) - (severityRank[b.severity] ?? 9)
  if (column?.kind === 'status') return (statusRank[a.status] ?? 9) - (statusRank[b.status] ?? 9)
  const left = stringValue(a[key]) ?? ''
  const right = stringValue(b[key]) ?? ''
  const ln = Number(left)
  const rn = Number(right)
  if (left !== '' && right !== '' && !Number.isNaN(ln) && !Number.isNaN(rn)) return ln - rn
  return left.localeCompare(right, 'en', { numeric: true, sensitivity: 'base' })
}
