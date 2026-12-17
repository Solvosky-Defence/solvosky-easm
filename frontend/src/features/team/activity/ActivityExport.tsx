import { ChevronDown, Download, FileSpreadsheet, FileText } from 'lucide-react'
import { useState } from 'react'
import { apiClient } from '../../../lib/api/client'
import { apiMessage } from '../../admin/format'
import { ACTIVITY_EXPORT_URL, activityQuery } from './api'
import type { ActivityParams } from './api'
import { usePopover } from '../../../lib/use-popover'

type Format = 'Csv' | 'Pdf'

const FORMATS: { format: Format; label: string; hint: string; Icon: typeof FileText }[] = [
  { format: 'Csv', label: 'CSV', hint: 'Spreadsheet (Excel, Sheets)', Icon: FileSpreadsheet },
  { format: 'Pdf', label: 'PDF', hint: 'Report to share or print', Icon: FileText },
]

/** Downloads the log with the current filters (the file name comes from the API). */
async function download(params: Omit<ActivityParams, 'page' | 'pageSize'>, format: Format) {
  const query = activityQuery(params)
  query.set('format', format)
  const response = await apiClient.get<Blob>(ACTIVITY_EXPORT_URL, {
    params: query,
    responseType: 'blob',
    headers: { Accept: format === 'Csv' ? 'text/csv' : 'application/pdf' },
    timeout: 120_000,
  })
  const disposition = String(response.headers['content-disposition'] ?? '')
  const name = /filename="?([^";]+)"?/i.exec(disposition)?.[1] ?? `activity.${format.toLowerCase()}`
  const href = URL.createObjectURL(response.data)
  const link = document.createElement('a')
  link.href = href
  link.download = name
  document.body.append(link)
  link.click()
  link.remove()
  URL.revokeObjectURL(href)
}

/** One "Export" button with CSV and PDF inside; same filters as the table, up to 10,000 rows. */
export function ActivityExport({ params }: { params: Omit<ActivityParams, 'page' | 'pageSize'> }) {
  const { open, setOpen, ref } = usePopover()
  const [busy, setBusy] = useState<Format | null>(null)
  const [error, setError] = useState<string | null>(null)

  async function run(format: Format) {
    setOpen(false)
    setBusy(format)
    setError(null)
    try {
      await download(params, format)
    } catch (err) {
      setError(apiMessage(err))
    } finally {
      setBusy(null)
    }
  }

  return (
    <div ref={ref} className="relative">
      <button
        type="button"
        aria-haspopup="menu"
        aria-expanded={open}
        disabled={busy !== null}
        onClick={() => setOpen(!open)}
        className="inline-flex h-10 items-center gap-2 rounded-lg border border-border bg-surface px-3.5 text-[13px] font-semibold shadow-xs hover:border-primary/40 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:opacity-60"
      >
        <Download className="size-4" aria-hidden="true" />
        {busy ? `Exporting ${busy.toUpperCase()}…` : 'Export'}
        <ChevronDown className="size-3.5 text-muted-foreground" aria-hidden="true" />
      </button>
      {open && (
        <div
          role="menu"
          aria-label="Export format"
          className="absolute right-0 z-30 mt-1 w-60 rounded-xl border border-border bg-surface p-1 shadow-2xl"
        >
          {FORMATS.map(({ format, label, hint, Icon }) => (
            <button
              key={format}
              type="button"
              role="menuitem"
              onClick={() => void run(format)}
              className="flex w-full items-start gap-3 rounded-lg px-3 py-2 text-left hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
            >
              <Icon className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden="true" />
              <span>
                <span className="block text-[13px] font-semibold">Export {label}</span>
                <span className="block text-[11.5px] text-muted-foreground">{hint}</span>
              </span>
            </button>
          ))}
        </div>
      )}
      {error && (
        <p role="alert" className="absolute right-0 mt-1 w-64 text-right text-[12px] text-critical">
          {error}
        </p>
      )}
    </div>
  )
}
