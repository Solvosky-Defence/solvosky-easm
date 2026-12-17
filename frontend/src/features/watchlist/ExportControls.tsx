import { Download } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import type { ListParams } from '../admin/api'
import { ExportMenu } from '../admin/history/ExportMenu'
import { WATCH_LIST_EXPORT_URL } from './api'
import type { WatchListExportView } from './api'

const VIEWS: { value: WatchListExportView; label: string }[] = [
  { value: 'identifiers', label: 'Identifiers in this tab' },
  { value: 'subdomains', label: 'All subdomains found' },
  { value: 'addresses', label: 'All IP addresses found' },
]

/**
 * "Export Report" button: CSV or PDF of the identifiers in the open tab (with its search and filters), or of every
 * subdomain or IP address found (search text only). Closes on an outside click or Esc.
 */
export function ExportControls({
  params,
  initialView = 'identifiers',
}: {
  params: ListParams
  initialView?: WatchListExportView
}) {
  const [open, setOpen] = useState(false)
  const [view, setView] = useState<WatchListExportView>(initialView)
  const ref = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (!open) return undefined
    const onClick = (e: MouseEvent) => {
      if (!ref.current?.contains(e.target as Node)) setOpen(false)
    }
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') setOpen(false)
    }
    document.addEventListener('mousedown', onClick)
    document.addEventListener('keydown', onKey)
    return () => {
      document.removeEventListener('mousedown', onClick)
      document.removeEventListener('keydown', onKey)
    }
  }, [open])

  const exportParams: ListParams =
    view === 'identifiers' ? { ...params, view } : { search: params.search, view }

  return (
    <div ref={ref} className="relative">
      <button
        type="button"
        aria-expanded={open}
        onClick={() => setOpen((o) => !o)}
        className="inline-flex h-10 items-center gap-2 rounded-lg border border-border bg-surface px-3.5 text-[13px] font-semibold shadow-xs hover:border-primary/40 hover:text-primary"
      >
        <Download className="size-4" aria-hidden="true" />
        Export Report
      </button>
      {open && (
        <div className="panel-in absolute right-0 z-30 mt-2 w-72 space-y-3 rounded-xl border border-border bg-popover p-3 text-popover-foreground shadow-2xl">
          <label className="block space-y-1 text-[12px] font-medium">
            What to export
            <select
              value={view}
              onChange={(e) => setView(e.target.value as WatchListExportView)}
              className="h-9 w-full rounded-lg border border-input bg-surface px-2 text-[13px]"
            >
              {VIEWS.map((v) => (
                <option key={v.value} value={v.value}>
                  {v.label}
                </option>
              ))}
            </select>
          </label>
          <ExportMenu url={WATCH_LIST_EXPORT_URL} params={exportParams} />
          <p className="text-[11px] text-muted-foreground">Up to 10,000 rows per file.</p>
        </div>
      )}
    </div>
  )
}
