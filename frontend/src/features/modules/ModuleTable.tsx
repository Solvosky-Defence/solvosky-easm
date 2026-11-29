import { Columns3, Search } from 'lucide-react'
import { useMemo, useState } from 'react'
import { Pagination } from '../../components/data-table/Pagination'
import { EmptyState } from '../../components/feedback/States'
import { DEFAULT_PAGE_SIZE } from '../../lib/table-params'
import { Cell } from './cells'
import type { FindingStatus, ModuleViewSpec, ResultRow } from './types'

/**
 * Results table used by every module page (Threat360 layout): title bar, search row with result count,
 * column picker, uppercase header row and fixed cell formatting per column kind.
 *
 * Phase F: search, sort and paging move to the API (server-side) – this component then receives one page.
 */
export function ModuleTable({
  spec,
  rows,
  onStatusChange,
  onOpen,
  readOnly,
  emptyTitle,
}: {
  spec: ModuleViewSpec['table']
  rows: ResultRow[]
  onStatusChange: (id: string, status: FindingStatus) => void
  onOpen: (row: ResultRow) => void
  readOnly: boolean
  emptyTitle: string
}) {
  const [query, setQuery] = useState('')
  const [hidden, setHidden] = useState<Set<string>>(() => new Set())
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState<number>(DEFAULT_PAGE_SIZE)

  const columns = spec.columns.filter((c) => !hidden.has(c.key))

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase()
    if (!q) return rows
    return rows.filter((row) =>
      Object.values(row).some((value) =>
        (Array.isArray(value) ? value.join(' ') : String(value)).toLowerCase().includes(q),
      ),
    )
  }, [rows, query])

  const pageRows = filtered.slice((page - 1) * pageSize, page * pageSize)

  return (
    <section className="panel flex flex-col overflow-hidden">
      <header className="grid grid-cols-[minmax(0,1fr)_auto] items-center gap-3 border-b border-border/70 px-4 py-3">
        <div className="min-w-0">
          <h3 className="truncate text-sm font-semibold">{spec.title}</h3>
          {spec.subtitle && (
            <p className="truncate text-xs text-muted-foreground">{spec.subtitle}</p>
          )}
        </div>
        <details className="relative">
          <summary className="flex h-8 cursor-pointer list-none items-center gap-1.5 rounded-lg border border-border bg-surface px-2.5 text-[12px] text-muted-foreground hover:bg-accent hover:text-foreground">
            <Columns3 className="size-3.5" aria-hidden="true" />
            Columns
          </summary>
          <div className="absolute right-0 z-20 mt-1 w-56 rounded-lg border border-border bg-popover p-1.5 shadow-xl">
            {spec.columns
              .filter((c) => c.optional)
              .map((c) => (
                <label
                  key={c.key}
                  className="flex items-center gap-2 rounded-md px-2 py-1.5 text-[12px] hover:bg-accent"
                >
                  <input
                    type="checkbox"
                    className="accent-primary"
                    checked={!hidden.has(c.key)}
                    onChange={() =>
                      setHidden((current) => {
                        const next = new Set(current)
                        if (next.has(c.key)) next.delete(c.key)
                        else next.add(c.key)
                        return next
                      })
                    }
                  />
                  {c.header}
                </label>
              ))}
            {!spec.columns.some((c) => c.optional) && (
              <p className="px-2 py-1.5 text-[12px] text-muted-foreground">
                All columns are required
              </p>
            )}
          </div>
        </details>
      </header>

      <div className="flex items-center justify-between gap-2 border-b border-border px-3 py-2">
        <label className="relative w-full max-w-xs">
          <span className="sr-only">{spec.searchPlaceholder}</span>
          <Search
            className="pointer-events-none absolute left-2.5 top-1/2 size-3.5 -translate-y-1/2 text-muted-foreground"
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
            placeholder={spec.searchPlaceholder}
            className="h-8 w-full rounded-lg border border-input bg-surface pl-8 pr-2 text-xs placeholder:text-muted-foreground"
          />
        </label>
        <span className="shrink-0 text-[11px] text-muted-foreground">
          Showing {filtered.length} results
        </span>
      </div>

      <div className="overflow-x-auto">
        <table className="w-full min-w-[900px] text-xs">
          <caption className="sr-only">{spec.title}</caption>
          <thead className="border-b border-border bg-surface-2 text-[10px] uppercase tracking-wider text-muted-foreground">
            <tr>
              {columns.map((c) => (
                <th key={c.key} scope="col" className="px-3 py-2 text-left font-medium">
                  {c.header}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {pageRows.map((row) => (
              <tr
                key={row.id}
                className="border-b border-border/50 transition-colors hover:bg-accent/50"
              >
                {columns.map((c) => (
                  <td key={c.key} className="px-3 py-2 align-middle">
                    <Cell
                      kind={c.kind}
                      value={row[c.key]}
                      row={row}
                      readOnly={readOnly}
                      onStatusChange={(status) => onStatusChange(row.id, status)}
                      onOpen={() => onOpen(row)}
                    />
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {filtered.length === 0 && (
        <EmptyState
          title={query ? 'No matching results' : emptyTitle}
          description={query ? 'Try a different search.' : undefined}
        />
      )}

      <Pagination
        page={page}
        pageSize={pageSize}
        totalCount={filtered.length}
        onPageChange={setPage}
        onPageSizeChange={(size) => {
          setPageSize(size)
          setPage(1)
        }}
      />
    </section>
  )
}
