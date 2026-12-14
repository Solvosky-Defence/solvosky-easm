import { MessageSquare, X } from 'lucide-react'
import { useEffect, useRef } from 'react'
import type { ReactNode } from 'react'
import { Cell } from './cells'
import { asText } from './text'
import type { ColumnSpec, FindingStatus, ResultRow } from './types'

/** Side panel with all fields of one result (opened from its Alert ID). */
export function FindingDrawer({
  row,
  columns,
  onClose,
  onStatusChange,
  onComments,
  onViewText,
  readOnly,
  children,
}: {
  row: ResultRow | null
  columns: ColumnSpec[]
  onClose: () => void
  onStatusChange: (id: string, status: FindingStatus) => void
  onComments: (row: ResultRow) => void
  onViewText?: (title: string, text: string) => void
  readOnly: boolean
  /** Extra content under the fields, e.g. the evidence loaded from the API. */
  children?: ReactNode
}) {
  const closeRef = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    if (!row) return undefined
    closeRef.current?.focus()
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') onClose()
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [row, onClose])

  if (!row) return null

  return (
    <div className="fixed inset-0 z-50 flex justify-end">
      <button
        type="button"
        aria-label="Close details"
        className="absolute inset-0 bg-black/60 backdrop-blur-[2px]"
        onClick={onClose}
      />
      <aside
        role="dialog"
        aria-modal="true"
        aria-labelledby="finding-drawer-title"
        className="relative flex h-full w-full max-w-md flex-col border-l border-border bg-surface shadow-2xl"
      >
        <header className="flex items-start justify-between gap-3 border-b border-border px-5 py-4">
          <div className="min-w-0">
            <p className="font-mono text-[11px] text-cyan">{row.id}</p>
            <h2 id="finding-drawer-title" className="truncate text-base font-bold">
              Result details
            </h2>
          </div>
          <button
            ref={closeRef}
            type="button"
            onClick={onClose}
            aria-label="Close"
            className="grid size-8 place-items-center rounded-md text-muted-foreground hover:bg-accent hover:text-foreground"
          >
            <X className="size-4" aria-hidden="true" />
          </button>
        </header>

        <div className="flex-1 overflow-y-auto">
          <dl className="divide-y divide-border/60 px-5">
            {columns
              .filter((c) => c.kind !== 'actions' && c.key !== 'id')
              .map((c) => (
                <div
                  key={c.key}
                  className="grid grid-cols-[9rem_minmax(0,1fr)] items-center gap-3 py-2.5 text-xs"
                >
                  <dt className="text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
                    {c.header}
                  </dt>
                  <dd className="min-w-0">
                    <Cell
                      kind={c.kind}
                      field={c.key}
                      header={c.header}
                      value={row[c.key]}
                      subText={
                        c.subKey && asText(row[c.subKey]) !== '—'
                          ? asText(row[c.subKey])
                          : undefined
                      }
                      row={row}
                      readOnly={readOnly}
                      actions={{
                        onStatusChange: (status) => onStatusChange(row.id, status),
                        onViewText,
                      }}
                    />
                  </dd>
                </div>
              ))}
          </dl>
          {children}
        </div>

        <footer className="border-t border-border px-5 py-4">
          <button
            type="button"
            onClick={() => onComments(row)}
            className="inline-flex h-9 items-center gap-2 rounded-lg border border-border px-3 text-xs font-semibold hover:border-primary/50 hover:text-primary"
          >
            <MessageSquare className="size-3.5" aria-hidden="true" />
            Comments & History
          </button>
        </footer>
      </aside>
    </div>
  )
}
