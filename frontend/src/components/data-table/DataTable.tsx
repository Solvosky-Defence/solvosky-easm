import { ArrowDown, ArrowUp, ArrowUpDown, Columns3 } from 'lucide-react'
import { useState } from 'react'
import type { ReactNode } from 'react'
import { cn } from '../../lib/cn'
import { nextSort } from '../../lib/table-params'
import { EmptyState, ErrorState } from '../feedback/States'
import { SkeletonRows, SkeletonStatusRow } from '../ui/Skeleton'
import { Pagination } from './Pagination'

export interface Column<T> {
  /** Field name; for sortable columns it must match the API's sort allow-list. */
  key: string
  header: string
  sortable?: boolean
  /** Hidden until the user turns it on (columns menu). */
  hiddenByDefault?: boolean
  className?: string
  /** Renders a cell. Values are rendered as text (React escapes them) – never as HTML. */
  render: (row: T) => ReactNode
}

export interface DataTableProps<T> {
  columns: Column<T>[]
  rows: T[] | undefined
  rowKey: (row: T) => string
  isLoading: boolean
  error?: unknown
  onRetry?: () => void
  sort?: string
  onSortChange: (sort: string) => void
  page: number
  pageSize: number
  totalCount: number
  onPageChange: (page: number) => void
  onPageSizeChange: (pageSize: number) => void
  emptyTitle?: string
  caption?: string
  /** Panel title and subtitle shown above the table. */
  title?: string
  subtitle?: string
  /** Search box, filters or export buttons, shown on the right of the toolbar. */
  toolbar?: ReactNode
}

/**
 * Reusable list table (SRS FR-TBL-01..04, foundation 14). All paging and sorting happens on the server:
 * the table only shows one page and reports the user's choices back (store them in the URL with useTableParams).
 *
 * Cell helpers for the common looks: `cellId` (cyan mono IDs) and `cellMono` (IPs, ports, hashes).
 */
export function DataTable<T>({
  columns,
  rows,
  rowKey,
  isLoading,
  error,
  onRetry,
  sort,
  onSortChange,
  page,
  pageSize,
  totalCount,
  onPageChange,
  onPageSizeChange,
  emptyTitle = 'No records found',
  caption,
  title,
  subtitle,
  toolbar,
}: DataTableProps<T>) {
  const [hidden, setHidden] = useState<Set<string>>(
    () => new Set(columns.filter((c) => c.hiddenByDefault).map((c) => c.key)),
  )
  const visibleColumns = columns.filter((c) => !hidden.has(c.key))

  const toggleColumn = (key: string) => {
    setHidden((current) => {
      const next = new Set(current)
      if (next.has(key)) {
        next.delete(key)
      } else if (visibleColumns.length > 1) {
        next.add(key)
      }
      return next
    })
  }

  return (
    <section className="panel flex flex-col overflow-hidden">
      <div className="grid grid-cols-[minmax(0,1fr)_auto] items-center gap-3 border-b border-border/70 px-4 py-3">
        <div className="min-w-0">
          {title && <h3 className="truncate text-sm font-semibold">{title}</h3>}
          {subtitle && <p className="truncate text-xs text-muted-foreground">{subtitle}</p>}
        </div>
        <div className="flex items-center gap-2">
          {toolbar}
          <details className="relative">
            <summary className="flex h-8 cursor-pointer list-none items-center gap-1.5 rounded-lg border border-border bg-surface px-2.5 text-[13px] text-muted-foreground hover:bg-accent hover:text-foreground">
              <Columns3 className="size-3.5" aria-hidden="true" />
              Columns
            </summary>
            <div className="absolute right-0 z-20 mt-1 w-52 rounded-lg border border-border bg-popover p-1.5 text-popover-foreground shadow-xl">
              {columns.map((column) => (
                <label
                  key={column.key}
                  className="flex items-center gap-2 rounded-md px-2 py-1.5 text-[13px] hover:bg-accent"
                >
                  <input
                    type="checkbox"
                    className="accent-primary"
                    checked={!hidden.has(column.key)}
                    onChange={() => toggleColumn(column.key)}
                  />
                  {column.header}
                </label>
              ))}
            </div>
          </details>
        </div>
      </div>

      <div className="overflow-x-auto">
        <table className="w-full text-left text-[13px]">
          {caption && <caption className="sr-only">{caption}</caption>}
          <thead className="border-b border-border/70 bg-surface-2/60 text-[10px] uppercase tracking-[0.12em] text-muted-foreground">
            <tr>
              {visibleColumns.map((column) => (
                <SortableHeader
                  key={column.key}
                  column={column}
                  sort={sort}
                  onSortChange={onSortChange}
                />
              ))}
            </tr>
          </thead>
          <tbody className="divide-y divide-border/60" aria-busy={isLoading}>
            {isLoading && (
              <>
                <SkeletonStatusRow columns={visibleColumns.length} />
                <SkeletonRows
                  columns={visibleColumns.length}
                  rows={Math.min(pageSize, 8)}
                  cellClassName="px-4 py-3"
                />
              </>
            )}
            {!isLoading &&
              !error &&
              rows?.map((row) => (
                <tr key={rowKey(row)} className="transition-colors hover:bg-accent/40">
                  {visibleColumns.map((column) => (
                    <td key={column.key} className={cn('px-4 py-3 align-middle', column.className)}>
                      {column.render(row)}
                    </td>
                  ))}
                </tr>
              ))}
          </tbody>
        </table>
      </div>

      {!isLoading && error !== undefined && error !== null && (
        <ErrorState error={error} onRetry={onRetry} />
      )}
      {!isLoading && !error && (rows?.length ?? 0) === 0 && <EmptyState title={emptyTitle} />}

      <Pagination
        page={page}
        pageSize={pageSize}
        totalCount={totalCount}
        onPageChange={onPageChange}
        onPageSizeChange={onPageSizeChange}
      />
    </section>
  )
}

/** Class names for ID cells (cyan monospace). */
export const cellId = 'font-mono text-[12px] text-cyan'
/** Class names for technical values: IPs, ports, hashes, versions. */
export const cellMono = 'font-mono text-[12px]'

function SortableHeader<T>({
  column,
  sort,
  onSortChange,
}: {
  column: Column<T>
  sort?: string
  onSortChange: (sort: string) => void
}) {
  if (!column.sortable) {
    return (
      <th scope="col" className="px-4 py-2.5 font-semibold">
        {column.header}
      </th>
    )
  }

  const direction =
    sort === column.key ? 'ascending' : sort === `-${column.key}` ? 'descending' : 'none'
  const Icon =
    direction === 'ascending' ? ArrowUp : direction === 'descending' ? ArrowDown : ArrowUpDown

  return (
    <th scope="col" aria-sort={direction} className="px-4 py-2.5 font-semibold">
      <button
        type="button"
        className={cn(
          'inline-flex items-center gap-1 uppercase tracking-[0.12em] hover:text-foreground',
          direction !== 'none' && 'text-foreground',
        )}
        onClick={() => onSortChange(nextSort(sort, column.key))}
      >
        {column.header}
        <Icon className="size-3" aria-hidden="true" />
      </button>
    </th>
  )
}
