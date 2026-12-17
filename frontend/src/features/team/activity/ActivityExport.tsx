import { FileSpreadsheet, FileText } from 'lucide-react'
import { useState } from 'react'
import { apiClient } from '../../../lib/api/client'
import { apiMessage } from '../../admin/format'
import { RowButton } from '../../admin/ui'
import { ACTIVITY_EXPORT_URL, activityQuery } from './api'
import type { ActivityParams } from './api'

type Format = 'Csv' | 'Pdf'

/** Downloads the log with the current filters as CSV or PDF (the file name comes from the API). */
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

export function ActivityExport({ params }: { params: Omit<ActivityParams, 'page' | 'pageSize'> }) {
  const [busy, setBusy] = useState<Format | null>(null)
  const [error, setError] = useState<string | null>(null)

  async function run(format: Format) {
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
    <div className="flex items-center gap-1.5">
      <RowButton disabled={busy !== null} onClick={() => void run('Csv')} aria-label="Export CSV">
        <FileSpreadsheet className="size-3.5" aria-hidden="true" />
        {busy === 'Csv' ? 'Exporting…' : 'Export CSV'}
      </RowButton>
      <RowButton disabled={busy !== null} onClick={() => void run('Pdf')} aria-label="Export PDF">
        <FileText className="size-3.5" aria-hidden="true" />
        {busy === 'Pdf' ? 'Exporting…' : 'PDF'}
      </RowButton>
      {error && (
        <span role="alert" className="text-[12px] text-critical">
          {error}
        </span>
      )}
    </div>
  )
}
